namespace RotMud.Server.Persistence;

/// <summary>
/// Performs queued character removals off the pulse loop, one at a time.
/// </summary>
/// <remarks>
/// A single writer matches <see cref="CharacterSaveWorker"/>, because the repository
/// serialises every write behind one semaphore anyway. A failed removal is logged and
/// the worker carries on: stopping would leave every later delete queued forever.
/// </remarks>
public sealed class CharacterDeleteWorker : BackgroundService
{
    private readonly CharacterDeleter _deleter;
    private readonly CharacterRepository _repository;
    private readonly ILogger<CharacterDeleteWorker> _logger;

    /// <summary>Creates the worker.</summary>
    /// <param name="deleter">Queue of pending removals.</param>
    /// <param name="repository">Repository that owns the statement.</param>
    /// <param name="logger">Logger for failures.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public CharacterDeleteWorker(
        CharacterDeleter deleter,
        CharacterRepository repository,
        ILogger<CharacterDeleteWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(deleter);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(logger);

        _deleter = deleter;
        _repository = repository;
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (string name in _deleter.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                await DeleteAsync(name, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown, not a failure.
        }
    }

    private async Task DeleteAsync(string nameNormalized, CancellationToken cancellationToken)
    {
        try
        {
            bool deleted = await _repository.DeleteAsync(nameNormalized, cancellationToken).ConfigureAwait(false);

            if (!deleted)
            {
                _logger.LogDebug(
                    "Character {Name} was not present when the removal ran.",
                    nameNormalized);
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
                "Failed to remove character {Name}; the request was dropped.",
                nameNormalized);
        }
    }
}
