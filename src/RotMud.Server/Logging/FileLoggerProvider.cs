namespace RotMud.Server.Logging;

/// <summary>
/// The file half of the logging pipeline, beside the console provider the framework adds.
/// </summary>
/// <remarks>
/// The level is enforced here as well as through the provider-specific filter rule in
/// <c>Program.cs</c>, so a provider that is constructed without that rule still honours
/// <see cref="FileLogOptions.Level"/>.
/// </remarks>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly FileLogOptions _options;
    private readonly FileLogWriter _writer;
    private readonly TimeProvider _clock;

    /// <summary>Creates the provider and starts its writer.</summary>
    /// <param name="options">Sink settings.</param>
    /// <param name="path">Absolute path of the log file.</param>
    /// <param name="clock">Clock for entry stamps, or null for the system clock.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public FileLoggerProvider(FileLogOptions options, string path, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(path);

        _options = options;
        _writer = new FileLogWriter(path, options.QueueCapacity);
        _clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName) =>
        new FileLogger(categoryName, _options.Level, _writer, _clock);

    /// <inheritdoc/>
    public void Dispose() => _writer.Dispose();
}
