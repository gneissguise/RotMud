using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace RotMud.Server.Persistence;

/// <summary>
/// Applies queued note board writes, report rows, and roster rewrites off the pulse loop.
/// </summary>
/// <remarks>
/// One writer, like the character saver: board writes replace the whole table, so serialising
/// them keeps a post and a removal from interleaving. A failed write is logged and the worker
/// carries on, because the next board write carries the whole state anyway. Stopping drains what
/// is queued, so a post typed just before a halt still lands.
/// </remarks>
public sealed class BoardSaveWorker : BackgroundService
{
    private readonly BoardSaver _saver;
    private readonly ILogger<BoardSaveWorker> _logger;

    /// <summary>Creates the worker.</summary>
    /// <param name="saver">Queue of pending work.</param>
    /// <param name="logger">Logger for write failures.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public BoardSaveWorker(BoardSaver saver, ILogger<BoardSaveWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(logger);

        _saver = saver;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            BoardWork? work;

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

        // The last pulse before the stop can have queued a post, and the player who typed it is
        // entitled to it. The queue is bounded and small, so this is a short loop.
        while (_saver.TryRead(out BoardWork? pending) && pending is not null)
        {
            Apply(pending);
        }
    }

    private void Apply(BoardWork work)
    {
        try
        {
            _saver.Apply(work);
        }
        catch (Exception error)
        {
            _logger.LogError(error, "Writing the note boards failed; the next post will retry.");
        }
    }
}
