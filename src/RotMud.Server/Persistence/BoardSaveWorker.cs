using RotMud.Server.Persistence;

namespace RotMud.Server.Persistence;

/// <summary>
/// Applies queued note board writes and report lines off the pulse loop.
/// </summary>
/// <remarks>
/// One writer, like the character saver: board writes are whole-file rewrites, so
/// serialising them keeps a post and a removal from interleaving. A failed write is
/// logged and the worker carries on, because the next board write carries the whole
/// state anyway.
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
                return;
            }

            if (work is null)
            {
                continue;
            }

            try
            {
                _saver.Apply(work);
            }
            catch (IOException error)
            {
                _logger.LogError(error, "Writing the note boards failed; the next post will retry.");
            }
            catch (UnauthorizedAccessException error)
            {
                _logger.LogError(error, "The note board directory refused a write.");
            }
        }
    }
}
