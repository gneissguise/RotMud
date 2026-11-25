using System.Net.WebSockets;
using RotMud.Server.Net;

namespace RotMud.Tests.Integration;

/// <summary>
/// The end of a connection: who asks for the close, what code travels with it, and what happens when
/// the socket or the peer never answers.
/// </summary>
/// <remarks>
/// These cases are separated from the receive loop because they are about the handshake rather than
/// about a frame: two of them use deadlines measured in milliseconds and a socket that never drains
/// or never answers, which is a different subject from what a text frame does to the command queue.
/// </remarks>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class CloseHandshakeTests
{
    [Fact]
    public async Task ACloseRequestFromThePulseLoopCarriesItsCode()
    {
        using SessionLoopHarness harness = new();
        harness.Session.RequestClose(WebSocketCloseCode.SlowConsumer);
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.SlowConsumer, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task ASendThatNeverDrainsIsAbandonedAfterBothDeadlines()
    {
        SessionConnectionTimeouts timeouts = new()
        {
            SendDrain = TimeSpan.FromMilliseconds(20),
            CloseHandshake = TimeSpan.FromMilliseconds(20),
        };

        using SessionLoopHarness harness = new(timeouts);
        harness.Socket.BlockSend = true;
        harness.Session.Output.TryCommitText("stuck"u8);
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.Normal, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task ACloseHandshakeThatNeverAnswersIsAbandoned()
    {
        SessionConnectionTimeouts timeouts = new()
        {
            SendDrain = TimeSpan.FromMilliseconds(20),
            CloseHandshake = TimeSpan.FromMilliseconds(20),
        };

        using SessionLoopHarness harness = new(timeouts);
        harness.Socket.BlockClose = true;
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.Normal, Assert.Single(harness.Socket.CloseCodes));
    }
}
