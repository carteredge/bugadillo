using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Bugadillo.Core.Logging;
using Serilog.Events;

namespace Bugadillo.Core.Tests.Logging;

public sealed class FileLoggingTests : IDisposable
{
    private readonly string logDirectory = Path.Combine(Path.GetTempPath(), "Bugadillo.Core.Tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(logDirectory))
        {
            Directory.Delete(logDirectory, recursive: true);
        }
    }

    private string WriteLogEntry(LoggingSettings settings, Action<ILogger> write)
    {
        using (var services = new ServiceCollection()
            .AddLogging(builder => builder.AddFileLogging(settings, logDirectory))
            .BuildServiceProvider())
        {
            write(services.GetRequiredService<ILoggerFactory>().CreateLogger("Test"));
        }

        return Directory.Exists(logDirectory)
            ? string.Concat(Directory.GetFiles(logDirectory).Select(File.ReadAllText))
            : string.Empty;
    }

    private static Exception ThrownException()
    {
        try
        {
            throw new InvalidOperationException("Something failed.");
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }
    }

    [Theory]
    [InlineData(LogLevel.Trace, LogEventLevel.Verbose)]
    [InlineData(LogLevel.Debug, LogEventLevel.Debug)]
    [InlineData(LogLevel.Information, LogEventLevel.Information)]
    [InlineData(LogLevel.Warning, LogEventLevel.Warning)]
    [InlineData(LogLevel.Error, LogEventLevel.Error)]
    [InlineData(LogLevel.Critical, LogEventLevel.Fatal)]
    public void ToSerilogLevel_MapsEachLevel(LogLevel level, LogEventLevel expected)
    {
        Assert.Equal(expected, FileLogging.ToSerilogLevel(level));
    }

    [Fact]
    public void AddFileLogging_Disabled_WritesNothing()
    {
        var output = WriteLogEntry(new LoggingSettings { Enabled = false }, logger => logger.LogCritical("Not written."));

        Assert.Empty(output);
    }

    [Fact]
    public void AddFileLogging_MinimumLevelNone_WritesNothing()
    {
        var settings = new LoggingSettings { Enabled = true, MinimumLevel = LogLevel.None };

        var output = WriteLogEntry(settings, logger => logger.LogCritical("Not written."));

        Assert.Empty(output);
    }

    [Fact]
    public void AddFileLogging_Enabled_WritesEntriesAtOrAboveMinimumLevel()
    {
        var settings = new LoggingSettings { Enabled = true, MinimumLevel = LogLevel.Warning };

        var output = WriteLogEntry(settings, logger =>
        {
            logger.LogInformation("Below minimum.");
            logger.LogWarning("At minimum.");
        });

        Assert.DoesNotContain("Below minimum.", output);
        Assert.Contains("[WRN] Test: At minimum.", output);
    }

    [Fact]
    public void AddFileLogging_WithoutExceptionDetail_WritesSummaryOnly()
    {
        var settings = new LoggingSettings { Enabled = true, IncludeExceptionDetail = false };

        var output = WriteLogEntry(settings, logger => logger.LogError(ThrownException(), "Failed."));

        Assert.Contains("System.InvalidOperationException: Something failed.", output);
        Assert.DoesNotContain(nameof(ThrownException), output);
    }

    [Fact]
    public void AddFileLogging_WithExceptionDetail_WritesStackTrace()
    {
        var settings = new LoggingSettings { Enabled = true, IncludeExceptionDetail = true };

        var output = WriteLogEntry(settings, logger => logger.LogError(ThrownException(), "Failed."));

        Assert.Contains("System.InvalidOperationException: Something failed.", output);
        Assert.Contains(nameof(ThrownException), output);
    }

    [Fact]
    public void AddFileLogging_EntryWithoutException_HasNoSummaryText()
    {
        var settings = new LoggingSettings { Enabled = true };

        var output = WriteLogEntry(settings, logger => logger.LogWarning("Plain."));

        Assert.EndsWith("Plain." + Environment.NewLine, output);
    }
}
