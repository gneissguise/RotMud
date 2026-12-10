namespace RotMud.Server.Persistence;

/// <summary>
/// Performs queued character removals off the pulse loop, one at a time.
/// </summary>
/// <remarks>
/// <para>
/// A single writer matches <see cref="CharacterSaveWorker"/>, because the repository serialises
/// every write behind one semaphore anyway. A failed removal is logged and the loop carries on:
/// stopping would leave every later delete queued forever.
/// </para>
/// <para>
/// <see cref="StopAsync"/> closes the queue and awaits the loop, so a removal a halt has already
/// queued is still performed. The reasoning behind <see cref="IHostedService"/> over
/// <see cref="BackgroundService"/> is recorded on the save worker.
/// </para>
/// </remarks>
public sealed class CharacterDeleteWorker : IHostedService
{
    private readonly CharacterDeleter _deleter;
    private readonly CharacterRepository _repository;
    private readonly ILogger<CharacterDeleteWorker> _logger;
    private Task? _loop;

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
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _loop ??= Task.Run(RunAsync, CancellationToken.None);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _deleter.Complete();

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
            // would abort the rest of the shutdown over a removal that can simply be retried.
            _logger.LogWarning(
                "Shutdown timed out with {Pending} character removals still queued.",
                _deleter.PendingCount);
        }
    }

    private async Task RunAsync()
    {
        try
        {
            await foreach (string name in _deleter.ReadAllAsync().ConfigureAwait(false))
            {
                await DeleteAsync(name).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The character delete loop ended unexpectedly.");
        }
    }

    private async Task DeleteAsync(string nameNormalized)
    {
        try
        {
            bool deleted = await _repository.DeleteAsync(nameNormalized, CancellationToken.None)
                .ConfigureAwait(false);

            if (!deleted)
            {
                _logger.LogDebug(
                    "Character {Name} was not present when the removal ran.",
                    nameNormalized);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to remove character {Name}; the removal was dropped.",
                nameNormalized);
        }
    }
}
