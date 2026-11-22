using Microsoft.Extensions.Logging;

namespace RotMud.TestKit;

/// <summary>An <see cref="ILogger"/> that keeps every entry, so a test can assert on the log.</summary>
public sealed class CapturingLogger : ILogger
{
    /// <summary>Every entry, in order.</summary>
    public List<LogEntry> Entries { get; } = [];

    /// <summary>All messages, one per line.</summary>
    public string Text => string.Join(Environment.NewLine, Entries.Select(entry => entry.Message));

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
    }

    /// <summary>One captured entry.</summary>
    /// <param name="Level">Severity.</param>
    /// <param name="Message">Formatted message.</param>
    /// <param name="Exception">Exception, or null.</param>
    public readonly record struct LogEntry(LogLevel Level, string Message, Exception? Exception);
}
