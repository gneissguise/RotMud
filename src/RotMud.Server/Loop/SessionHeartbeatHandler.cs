using RotMud.Core.Domain;
using RotMud.Server.Net;

namespace RotMud.Server.Loop;

/// <summary>
/// Sends <c>server.ping</c> and closes connections that have gone quiet, per
/// <c>docs/protocol/websocket.md</c> section 8.
/// </summary>
/// <remarks>
/// <para>
/// Runs on the <see cref="PulsePhase.Violence"/> phase, which is every 12 pulses
/// (3 s), so a 30 s ping is every tenth execution and a 90 s idle deadline is
/// noticed within 3 s of passing. Any inbound frame refreshes
/// <see cref="DescriptorData.LastClientActivity"/>, so a <c>client.pong</c> counts
/// without any special case.
/// </para>
/// <para>
/// The ping here is the application-level control message, not the WebSocket
/// protocol ping. Kestrel sends protocol pings on
/// <see cref="WebConstants.PingInterval"/> as well, which keeps NAT mappings warm
/// and detects dead peers below the application.
/// </para>
/// </remarks>
public sealed class SessionHeartbeatHandler : IPulseHandler
{
    /// <summary>Violence phases between pings: 10 * 12 pulses is 30 s at 4 pulses per second.</summary>
    private const int PhasesPerPing = 10;

    private readonly SessionRegistry _sessions;
    private readonly PromptWriter _writer;
    private readonly TimeProvider _clock;
    private int _phaseCount;

    /// <summary>Creates the handler.</summary>
    /// <param name="sessions">Session index to sweep.</param>
    /// <param name="writer">Output writer for the ping frame.</param>
    /// <param name="clock">Clock used for the idle deadline.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public SessionHeartbeatHandler(SessionRegistry sessions, PromptWriter writer, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(clock);

        _sessions = sessions;
        _writer = writer;
        _clock = clock;
    }

    /// <inheritdoc />
    public PulsePhase Phase => PulsePhase.Violence;

    /// <inheritdoc />
    public void Execute()
    {
        DateTimeOffset now = _clock.GetUtcNow();
        bool sendPing = ++_phaseCount % PhasesPerPing == 0;
        long nonce = now.ToUnixTimeSeconds();

        foreach (DescriptorData session in _sessions.Snapshot())
        {
            if (now - session.LastClientActivity >= WebConstants.IdleTimeout)
            {
                session.RequestClose(WebSocketCloseCode.Idle);
                continue;
            }

            if (sendPing)
            {
                _writer.WriteControl(
                    session,
                    staging => ControlMessageWriter.WritePing(staging, nonce));
            }
        }
    }
}
