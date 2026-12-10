using RotMud.Core.Serialization;

namespace RotMud.Server.Persistence;

/// <summary>
/// Writes queued character snapshots to SQLite, one at a time, off the pulse loop.
/// </summary>
/// <remarks>
/// <para>
/// A single writer is the natural fit for WAL: the database allows exactly one writer, so
/// queueing here turns contention into ordering instead of <c>SQLITE_BUSY</c> retries. The loop
/// keeps running whatever the disk is doing, which is the rule the server instructions state.
/// </para>
/// <para>
/// A failed write is logged and the loop carries on, and the next save or autosave picks the
/// character up again. Stopping the loop on a fault would silently end persistence for every
/// character, which is why it only ends when the queue is closed.
/// </para>
/// <para>
/// Stopping the worker does not discard what is queued. <c>ServerControl.Halt</c> snapshots every
/// attached player and then stops the host, so <see cref="StopAsync"/> closes the queue and then
/// awaits the loop, which cannot end before the queue is empty. That is why this is an
/// <see cref="IHostedService"/> rather than a <see cref="BackgroundService"/>: the base class
/// stops waiting as soon as either the loop or the shutdown timeout completes, and a durability
/// guarantee cannot rest on which of the two came first.
/// </para>
/// </remarks>
public sealed class CharacterSaveWorker : IHostedService
{
    private readonly CharacterSaver _saver;
    private readonly CharacterRepository _repository;
    private readonly ILogger<CharacterSaveWorker> _logger;
    private Task? _loop;

    /// <summary>Creates the worker.</summary>
    /// <param name="saver">Queue of pending snapshots.</param>
    /// <param name="repository">Repository that owns the write.</param>
    /// <param name="logger">Logger for write failures.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public CharacterSaveWorker(
        CharacterSaver saver,
        CharacterRepository repository,
        ILogger<CharacterSaveWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(logger);

        _saver = saver;
        _repository = repository;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The loop runs on the thread pool rather than on the start-up thread, so it cannot inherit
    /// an ambient synchronization context from whatever started the host.
    /// </remarks>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _loop ??= Task.Run(RunAsync, CancellationToken.None);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        // Closing the queue is what ends the loop, once it has written everything the halt
        // queued. Nothing new can arrive afterwards: the pulse loop is registered last and hosted
        // services stop in reverse order, so it is already down when this runs.
        _saver.Complete();

        if (_loop is null)
        {
            return;
        }

        try
        {
            await _loop.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The host gave up waiting. Throwing here aborts every later service and turns a
            // normal Ctrl+C into an unhandled exception, so the loss is reported and the process
            // is allowed to leave; anything unwritten stays in the closed queue.
            _logger.LogWarning(
                "Shutdown timed out with {Pending} character snapshots still queued.",
                _saver.PendingCount);
        }
    }

    private async Task RunAsync()
    {
        try
        {
            await foreach (CharacterSaveData save in _saver.ReadAllAsync().ConfigureAwait(false))
            {
                await WriteAsync(save).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The character save loop ended unexpectedly.");
        }
    }

    private async Task WriteAsync(CharacterSaveData save)
    {
        try
        {
            bool saved = await _repository.SaveAsync(save, CancellationToken.None).ConfigureAwait(false);

            if (saved)
            {
                _saver.MarkWritten();
            }
            else
            {
                _logger.LogDebug(
                    "Character {Name} has no stored row; the save was discarded.",
                    save.NameNormalized);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to save character {Name}; the snapshot was dropped.",
                save.NameNormalized);
        }
    }
}
