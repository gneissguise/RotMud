using Microsoft.Extensions.Hosting;
using RotMud.Server.Loop;

namespace RotMud.Server.Loop;

/// <summary>
/// Hosts <see cref="GameLoop.RunAsync"/> as the server's background pulse.
/// </summary>
public sealed class PulseLoopService : BackgroundService
{
    private readonly GameLoop _loop;

    /// <summary>Creates the hosted service.</summary>
    /// <param name="loop">Deterministic pulse loop to drive.</param>
    public PulseLoopService(GameLoop loop)
    {
        ArgumentNullException.ThrowIfNull(loop);

        _loop = loop;
    }

    /// <inheritdoc/>
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => _loop.RunAsync(stoppingToken);
}
