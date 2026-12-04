using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace RotMud.Server.Repl;

/// <summary>
/// Starts the loopback C# session with the host and stops it with the host.
/// </summary>
/// <remarks>
/// The listener is opt-in, so an instance that never sets <c>RotMud:Repl:Enabled</c> pays one
/// property read at startup and nothing else. A bind failure is logged rather than thrown, because
/// a taken port must not stop the game: the world keeps running and the operator reads why the
/// session never appeared.
/// </remarks>
public sealed class ReplService : IHostedService
{
    private readonly ReplServer _server;
    private readonly ReplOptions _options;
    private readonly ILogger<ReplService> _logger;

    /// <summary>Creates the hosted service.</summary>
    /// <param name="server">The listener to run.</param>
    /// <param name="options">Settings, whose <c>Enabled</c> decides whether it runs at all.</param>
    /// <param name="logger">Where a refusal to bind is reported.</param>
    public ReplService(ReplServer server, ReplOptions options, ILogger<ReplService> logger)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _server = server;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return Task.CompletedTask;
        }

        try
        {
            _server.Start();
        }
        catch (Exception failure) when (failure is System.Net.Sockets.SocketException or ObjectDisposedException)
        {
            _logger.LogError(
                failure,
                "The REPL could not bind 127.0.0.1:{Port}; the in-game session is unavailable.",
                _options.Port);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => _server.StopAsync();
}
