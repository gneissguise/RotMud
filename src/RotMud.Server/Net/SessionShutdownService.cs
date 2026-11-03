namespace RotMud.Server.Net;

/// <summary>
/// Asks every live connection to close when the host begins shutting down.
/// </summary>
/// <remarks>
/// <para>
/// An upgraded WebSocket is an in-flight Kestrel request for as long as the connection lives, and
/// a graceful stop waits for in-flight requests. Nothing closed these sockets, so Ctrl+C sat in
/// that wait until the shutdown timeout expired: Kestrel then aborted the connection, and the
/// persistence workers, which stop after Kestrel, were handed a token that was already cancelled.
/// Their drain threw <see cref="OperationCanceledException"/> out of <c>StopAsync</c>, and the
/// host reported an unhandled <see cref="AggregateException"/> and exited through
/// <c>SIGABRT</c>.
/// </para>
/// <para>
/// The callback runs on <see cref="IHostApplicationLifetime.ApplicationStopping"/>, which is
/// cancelled before the first hosted service stops, so the sockets begin closing before Kestrel
/// starts waiting. Code 1001 (<c>Server going away</c>) is the one the protocol document tells
/// the client to offer reconnect for.
/// </para>
/// </remarks>
public sealed class SessionShutdownService : IHostedService
{
    private readonly SessionRegistry _registry;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<SessionShutdownService> _logger;
    private CancellationTokenRegistration _registration;

    /// <summary>Creates the service.</summary>
    /// <param name="registry">Registry of live sessions.</param>
    /// <param name="lifetime">Application lifetime the callback is registered on.</param>
    /// <param name="logger">Logger for the closing count.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public SessionShutdownService(
        SessionRegistry registry,
        IHostApplicationLifetime lifetime,
        ILogger<SessionShutdownService> logger)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(lifetime);
        ArgumentNullException.ThrowIfNull(logger);

        _registry = registry;
        _lifetime = lifetime;
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _registration = _lifetime.ApplicationStopping.Register(
            static state => ((SessionShutdownService)state!).CloseLiveSessions(),
            this);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        // Host.StopAsync cancels ApplicationStopping before it stops any hosted service, so the
        // callback has already run by the time this is reached.
        _registration.Dispose();

        return Task.CompletedTask;
    }

    private void CloseLiveSessions()
    {
        int closing = _registry.CloseAll(WebSocketCloseCode.GoingAway);

        if (closing > 0)
        {
            _logger.LogInformation("Closing {Count} live connection(s) for shutdown.", closing);
        }
    }
}
