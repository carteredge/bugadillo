using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Logging;

public sealed class UnhandledExceptionLogger(ILogger<UnhandledExceptionLogger> logger) : IDisposable
{
    private bool registered;

    public void Register()
    {
        if (registered)
        {
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        registered = true;
    }

    public void Dispose()
    {
        if (!registered)
        {
            return;
        }

        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        registered = false;
    }

    public void LogUnhandled(Exception? exception, string source) =>
        logger.LogCritical(exception, "Unhandled exception from {Source}.", source);

    public void OnUnhandledException(object? sender, UnhandledExceptionEventArgs eventArgs) =>
        LogUnhandled(eventArgs.ExceptionObject as Exception, "the application domain");

    public void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs eventArgs)
    {
        logger.LogError(eventArgs.Exception, "Unobserved exception from a background task.");
        eventArgs.SetObserved();
    }
}
