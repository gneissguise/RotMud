using RotMud.Core.Domain;

namespace RotMud.Server.Persistence;

/// <summary>
/// Writes queued ban snapshots to disk off the pulse loop.
/// </summary>
/// <remarks>
/// <para>
/// The queue is bounded and holds whole snapshots rather than edits, so a burst of changes
/// collapses to the newest state. A failed write is logged and the worker carries on: the
/// snapshot in memory is still the truth, and the next change rewrites the file.
/// </para>
/// <para>
/// <see cref="StopAsync"/> closes the queue and then awaits the loop, so a ban added just before
/// a halt is still written. That is why this is an <see cref="IHostedService"/> rather than a
/// <see cref="BackgroundService"/>: the base class stops waiting as soon as either the loop or
/// the shutdown token completes, which makes a drain unreliable. The character workers switched
/// for the same reason.
/// </para>
/// </remarks>
public sealed class BanSaveWorker : IHostedService
{
    private readonly BanStore _store;
    private readonly ILogger<BanSaveWorker> _logger;
    private Task? _loop;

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
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _loop ??= Task.Run(RunAsync, CancellationToken.None);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _store.Complete();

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
            // The host gave up waiting. Reporting the loss keeps the exit clean; throwing here
            // would abort the rest of the shutdown over a snapshot the next change rewrites.
            _logger.LogWarning("Shutdown timed out before the ban list queue drained.");
        }
    }

    private async Task RunAsync()
    {
        try
        {
            await foreach (BanList list in _store.ReadAllAsync().ConfigureAwait(false))
            {
                Write(list);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The ban save loop ended unexpectedly.");
        }
    }

    private void Write(BanList list)
    {
        try
        {
            _store.Save(list);
        }
        catch (Exception error)
        {
            // Any failure is recoverable: the snapshot in memory is still the truth, and the
            // next change rewrites the whole table.
            _logger.LogError(error, "Storing the ban list failed; the next change will retry.");
        }
    }
}
