namespace RotMud.Server.Logging;

/// <summary>
/// Writes log entries to the file sink without touching the disk on the calling thread.
/// </summary>
internal sealed class FileLogger : ILogger
{
    private readonly string _category;
    private readonly LogLevel _minimumLevel;
    private readonly FileLogWriter _writer;
    private readonly TimeProvider _clock;

    /// <summary>Creates the logger.</summary>
    /// <param name="category">Category the factory created it for.</param>
    /// <param name="minimumLevel">Floor for the sink.</param>
    /// <param name="writer">Writer that owns the file.</param>
    /// <param name="clock">Clock for the entry stamp, or null for the system clock.</param>
    public FileLogger(
        string category,
        LogLevel minimumLevel,
        FileLogWriter writer,
        TimeProvider? clock = null)
    {
        _category = category;
        _minimumLevel = minimumLevel;
        _writer = writer;
        _clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel) =>
        logLevel != LogLevel.None && logLevel >= _minimumLevel;

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        if (!IsEnabled(logLevel))
        {
            return;
        }

        _writer.Enqueue(new FileLogEntry(
            _clock.GetUtcNow(),
            logLevel,
            _category,
            formatter(state, exception),
            exception));
    }
}
