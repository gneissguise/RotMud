using RotMud.Core.Serialization;

namespace RotMud.Server.Persistence;

/// <summary>
/// Writes queued character snapshots to SQLite, one at a time, off the pulse
/// loop.
/// </summary>
/// <remarks>
/// <para>
/// A single writer is the natural fit for WAL: the database allows exactly one
/// writer, so queueing here turns contention into ordering instead of
/// <c>SQLITE_BUSY</c> retries. The loop keeps running whatever the disk is doing,
/// which is the rule the server instructions state.
/// </para>
/// <para>
/// A failed write is logged and the worker carries on. Losing one snapshot is
/// recoverable at the next save or autosave; stopping the worker would silently
/// end persistence for every character.
/// </para>
/// </remarks>
public sealed class CharacterSaveWorker : BackgroundService
{
    private readonly CharacterSaver _saver;
    private readonly CharacterRepository _repository;
    private readonly ILogger<CharacterSaveWorker> _logger;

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
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (CharacterSaveData save in _saver.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                await WriteAsync(save, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown, not a failure.
        }
    }

    private async Task WriteAsync(CharacterSaveData save, CancellationToken cancellationToken)
    {
        try
        {
            bool saved = await _repository.SaveAsync(save, cancellationToken).ConfigureAwait(false);

            if (!saved)
            {
                _logger.LogDebug(
                    "Character {Name} has no stored row; the save was discarded.",
                    save.NameNormalized);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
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
