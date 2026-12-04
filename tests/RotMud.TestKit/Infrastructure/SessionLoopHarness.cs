using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Server.Diagnostics;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Persistence;

namespace RotMud.TestKit;

/// <summary>
/// One <see cref="SessionConnectionLoop"/> over a scripted socket, with the registry and the loop it
/// reports to, so a frame-level case can be written without a listener.
/// </summary>
/// <remarks>
/// The cases that use it are about one turn of the receive loop: hand it bytes, let the loop end, and
/// read what it queued and what it closed with. Two classes need that, so the harness is here rather
/// than twice in a suite, which is the same reason the other builders are here.
/// </remarks>
public sealed class SessionLoopHarness : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>Builds a loop whose close deadlines are the caller's, or the shipped ones.</summary>
    /// <param name="timeouts">Close and drain deadlines, or null for the production values.</param>
    /// <param name="telemetry">Meter and activity source, or null when the harness is not instrumented.</param>
    public SessionLoopHarness(SessionConnectionTimeouts? timeouts = null, RotMudTelemetry? telemetry = null)
    {
        Session = new DescriptorData(Registry.NextId(), Channel, Output, "test");
        Registry.Add(Session);
        Loop = new GameLoop(World, telemetry: telemetry);
        Loop.AddConnection(Channel);
        Connection = new SessionConnectionLoop(
            Socket,
            World,
            Sink,
            Session,
            Channel,
            TimeProvider.System,
            Registry,
            Loop,
            new CharacterSaver(TimeProvider.System, telemetry),
            NullLogger.Instance,
            timeouts,
            telemetry);
    }

    public MudWorld World { get; } = new();

    public SessionRegistry Registry { get; } = new();

    public ConnectionChannel Channel { get; } = new();

    public OutboundBuffer Output { get; } = new();

    public RecordingSink Sink { get; } = new();

    public DescriptorData Session { get; }

    public FakeClientSocket Socket { get; } = new();

    public GameLoop Loop { get; }

    public SessionConnectionLoop Connection { get; }

    /// <summary>Runs the loop until the scripted socket ends it, with a deadline on the wait.</summary>
    /// <returns>A task that completes when the loop has returned.</returns>
    public async Task RunAsync()
    {
        using CancellationTokenSource timeout = new(Timeout);
        await Connection.RunAsync(timeout.Token);
    }

    public void Dispose() => Session.Dispose();
}
