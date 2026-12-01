using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace Bugadillo.Core.Logging;

public static class FileLogging
{
    public const string FileNamePattern = "bugadillo-.log";

    private const string MessageTemplate = "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}";

    public static ILoggingBuilder AddFileLogging(this ILoggingBuilder builder, LoggingSettings settings, string logDirectory)
    {
        if (settings.Enabled && settings.MinimumLevel != LogLevel.None)
        {
            builder.AddSerilog(CreateLogger(settings, logDirectory), dispose: true);
        }

        return builder;
    }

    public static Serilog.ILogger CreateLogger(LoggingSettings settings, string logDirectory) =>
        new LoggerConfiguration()
            .MinimumLevel.Is(ToSerilogLevel(settings.MinimumLevel))
            .Enrich.With(new ExceptionSummaryEnricher())
            .WriteTo.File(
                Path.Combine(logDirectory, FileNamePattern),
                outputTemplate: OutputTemplate(settings.IncludeExceptionDetail),
                fileSizeLimitBytes: settings.MaxFileSizeBytes,
                rollOnFileSizeLimit: true,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: settings.RetainedFileCount,
                shared: true)
            .CreateLogger();

    public static string OutputTemplate(bool includeExceptionDetail) =>
        MessageTemplate + (includeExceptionDetail ? "{Exception}" : $"{{{ExceptionSummaryEnricher.PropertyName}:l}}");

    public static LogEventLevel ToSerilogLevel(LogLevel level) => level switch
    {
        LogLevel.Trace => LogEventLevel.Verbose,
        LogLevel.Debug => LogEventLevel.Debug,
        LogLevel.Information => LogEventLevel.Information,
        LogLevel.Warning => LogEventLevel.Warning,
        LogLevel.Error => LogEventLevel.Error,
        _ => LogEventLevel.Fatal,
    };
}
