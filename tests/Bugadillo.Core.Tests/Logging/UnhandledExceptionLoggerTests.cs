using Microsoft.Extensions.Logging;
using Bugadillo.Core.Logging;

namespace Bugadillo.Core.Tests.Logging;

public sealed class UnhandledExceptionLoggerTests
{
    private readonly RecordingLogger<UnhandledExceptionLogger> logger = new();

    [Fact]
    public void LogUnhandled_LogsCriticalWithSource()
    {
        var exception = new InvalidOperationException("Broken.");
        using var exceptionLogger = new UnhandledExceptionLogger(logger);

        exceptionLogger.LogUnhandled(exception, "a test");

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Critical, entry.Level);
        Assert.Contains("a test", entry.Message);
        Assert.Same(exception, entry.Exception);
    }

    [Fact]
    public void OnUnhandledException_LogsCriticalWithException()
    {
        var exception = new InvalidOperationException("Broken.");
        using var exceptionLogger = new UnhandledExceptionLogger(logger);

        exceptionLogger.OnUnhandledException(null, new UnhandledExceptionEventArgs(exception, isTerminating: true));

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Critical, entry.Level);
        Assert.Same(exception, entry.Exception);
    }

    [Fact]
    public void OnUnhandledException_NonExceptionObject_StillLogs()
    {
        using var exceptionLogger = new UnhandledExceptionLogger(logger);

        exceptionLogger.OnUnhandledException(null, new UnhandledExceptionEventArgs("not an exception", isTerminating: false));

        var entry = Assert.Single(logger.Entries);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public void OnUnobservedTaskException_LogsErrorAndMarksObserved()
    {
        var eventArgs = new UnobservedTaskExceptionEventArgs(new AggregateException(new InvalidOperationException("Broken.")));
        using var exceptionLogger = new UnhandledExceptionLogger(logger);

        exceptionLogger.OnUnobservedTaskException(null, eventArgs);

        Assert.Equal(LogLevel.Error, Assert.Single(logger.Entries).Level);
        Assert.True(eventArgs.Observed);
    }

    [Fact]
    public void RegisterAndDispose_CanBeRepeatedSafely()
    {
        var exceptionLogger = new UnhandledExceptionLogger(logger);

        exceptionLogger.Register();
        exceptionLogger.Register();
        exceptionLogger.Dispose();
        exceptionLogger.Dispose();

        Assert.Empty(logger.Entries);
    }
}
