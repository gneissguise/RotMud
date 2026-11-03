namespace RotMud.Server.Logging;

/// <summary>
/// Writes log entries to the file sink without touching the disk on the calling thread.
/// </summary>
internal sealed class FileLogger : ILogger
{
    private readonly string _category;
    private readonly LogLevel _minimumLevel;
    private readonly FileLogWriter _writer;

    /// <summary>Creates the logger.</summary>
    /// <param name="category">Category the factory created it for.</param>
    /// <param name="minimumLevel">Floor for the sink.</param>
    /// <param name="writer">Writer that owns the file.</param>
    public FileLogger(string category, LogLevel minimumLevel, FileLogWriter writer)
    {
        _category = category;
        _minimumLevel = minimumLevel;
        _writer = writer;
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
            DateTimeOffset.UtcNow,
            logLevel,
            _category,
            formatter(state, exception),
            exception));
    }
}
