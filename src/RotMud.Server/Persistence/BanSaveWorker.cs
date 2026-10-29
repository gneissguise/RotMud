using RotMud.Core.Domain;

namespace RotMud.Server.Persistence;

/// <summary>
/// Writes queued ban snapshots to disk off the pulse loop.
/// </summary>
/// <remarks>
/// The queue is bounded and holds whole snapshots rather than edits, so a burst of changes
/// collapses to the newest state. A failed write is logged and the worker carries on: the
/// snapshot in memory is still the truth, and the next change rewrites the file.
/// </remarks>
public sealed class BanSaveWorker : BackgroundService
{
    private readonly BanStore _store;
    private readonly ILogger<BanSaveWorker> _logger;

    /// <summary>Creates the worker.</summary>
    /// <param name="store">Store that owns the file.</param>
    /// <param name="logger">Logger for write failures.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public BanSaveWorker(BanStore store, ILogger<BanSaveWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(logger);

        _store = store;
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (BanList list in _store.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                Write(list);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown, not a failure.
        }
    }

    private void Write(BanList list)
    {
        try
        {
            _store.Save(list);
        }
        catch (IOException error)
        {
            _logger.LogError(error, "Writing the ban file failed; the next change will retry.");
        }
        catch (UnauthorizedAccessException error)
        {
            _logger.LogError(error, "The ban file was refused by the file system.");
        }
    }
}
