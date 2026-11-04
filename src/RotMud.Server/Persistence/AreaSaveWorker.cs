using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace RotMud.Server.Persistence;

/// <summary>
/// Writes queued area documents to SQLite, off the pulse loop.
/// </summary>
/// <remarks>
/// <para>
/// One writer, like the character saver: every save replaces a row, so serialising them keeps a
/// whole-area write from interleaving with another. A failed write is logged and the loop
/// carries on, because the next save of that area carries the whole state again.
/// </para>
/// <para>
/// Stopping drains the queue before the loop ends. A builder who types <c>asave</c> and then
/// halts the server expects the area they just saved to survive the restart, and the queue is
/// only ever a handful of rows deep.
/// </para>
/// </remarks>
public sealed class AreaSaveWorker : BackgroundService
{
    private readonly AreaSaver _saver;
    private readonly AreaStore _store;
    private readonly ILogger<AreaSaveWorker> _logger;

    /// <summary>Creates the worker.</summary>
    /// <param name="saver">Queue of pending writes.</param>
    /// <param name="store">Store the rows are written through.</param>
    /// <param name="logger">Logger for write failures.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public AreaSaveWorker(AreaSaver saver, AreaStore store, ILogger<AreaSaveWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(logger);

        _saver = saver;
        _store = store;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            AreaWork? work;

            try
            {
                work = await _saver.ReadAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (work is null)
            {
                continue;
            }

            Apply(work);
        }

        // The last pulse before the stop can have queued a save, and the builder who typed it
        // is entitled to it. The queue is bounded and tiny, so this is a short loop.
        while (_saver.TryRead(out AreaWork? pending) && pending is not null)
        {
            Apply(pending);
        }
    }

    private void Apply(AreaWork work)
    {
        try
        {
            AreaSaver.Apply(work, _store);
        }
        catch (Exception error)
        {
            _logger.LogError(error, "Writing an area document failed; the next save will retry.");
        }
    }
}
