using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RotMud.Server.Configuration;

namespace RotMud.Server.Scripting;

/// <summary>
/// Starts the admin REPL listener when <c>RotMud__Repl__Enabled=true</c> and a token is set.
/// </summary>
/// <remarks>
/// Enabling the listener without a token is refused rather than defaulted: an unauthenticated
/// evaluator over the live world would be a remote code execution surface.
/// </remarks>
public sealed class ReplHostedService : IHostedService
{
    private readonly ReplListener _listener;
    private readonly ServerOptions _options;
    private readonly ILogger<ReplHostedService> _logger;

    /// <summary>Binds the listener and the options that gate it.</summary>
    /// <param name="listener">Listener over the live world.</param>
    /// <param name="options">Host options carrying the <c>Repl</c> section.</param>
    /// <param name="logger">Reports whether the listener started.</param>
    public ReplHostedService(
        ReplListener listener,
        ServerOptions options,
        ILogger<ReplHostedService> logger)
    {
        ArgumentNullException.ThrowIfNull(listener);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _listener = listener;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.Repl.Enabled)
        {
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(_options.Repl.Token))
        {
            _logger.LogError(
                "RotMud:Repl:Enabled is true but RotMud:Repl:Token is empty; the admin REPL did not start.");
            return Task.CompletedTask;
        }

        _listener.Start();
        _logger.LogInformation(
            "The admin REPL is listening on 127.0.0.1:{Port} for immortal submissions.",
            _listener.Port);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => _listener.StopAsync();
}
