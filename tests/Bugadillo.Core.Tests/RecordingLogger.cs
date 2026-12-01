using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Tests;

public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

public sealed class RecordingLogger<TCategory> : ILogger<TCategory>
{
    public List<LogEntry> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
}
