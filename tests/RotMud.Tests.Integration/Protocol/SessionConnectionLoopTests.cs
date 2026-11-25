using System.Net.WebSockets;
using System.Text;
using RotMud.Core.Domain;
using RotMud.Server.Net;

namespace RotMud.Tests.Integration;

/// <summary>
/// The connection loop over a scripted socket: frame assembly, the limits, the control frames,
/// both drain timeouts, and the close handshake.
/// </summary>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class SessionConnectionLoopTests
{
    [Fact]
    public async Task TwoFragmentsAreAssembledIntoOneLine()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(Encoding.UTF8.GetBytes("lo"), WebSocketMessageType.Text, endOfMessage: false);
        harness.Socket.Receive(Encoding.UTF8.GetBytes("ok\n"), WebSocketMessageType.Text);
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.True(harness.Channel.TryDequeueCommand(out string command));
        Assert.Equal("look", command);
        Assert.Equal(WebSocketCloseCode.Normal, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task ATerminatingLineInOneFrameIsQueued()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(Encoding.UTF8.GetBytes("say hello\n"));
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.True(harness.Channel.TryDequeueCommand(out string command));
        Assert.Equal("say hello", command);
    }

    [Fact]
    public async Task ANulByteClosesWithInvalidPayload()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(Encoding.UTF8.GetBytes("look\0\n"));

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.InvalidPayload, Assert.Single(harness.Socket.CloseCodes));
        Assert.False(harness.Channel.TryDequeueCommand(out _));
    }

    [Fact]
    public async Task InvalidUtf8ClosesWithInvalidPayload()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive([0xFF]);

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.InvalidPayload, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task TwoLinesInOneFrameQueueBothCommands()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(Encoding.UTF8.GetBytes("look\nsay hello\n"));
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.True(harness.Channel.TryDequeueCommand(out string first));
        Assert.Equal("look", first);
        Assert.True(harness.Channel.TryDequeueCommand(out string second));
        Assert.Equal("say hello", second);
    }

    [Fact]
    public async Task MoreLinesInOneFrameThanTheLimitClosesWithPolicyViolation()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(Encoding.UTF8.GetBytes(string.Join('\n', Enumerable.Repeat("a", WebConstants.MaxLinesPerFrame + 1))));

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.PolicyViolation, Assert.Single(harness.Socket.CloseCodes));

        // The lines under the ceiling were queued before the over-limit one arrived; that line is
        // refused rather than dispatched, which is what the ceiling is for.
        int queued = 0;

        while (harness.Channel.TryDequeueCommand(out _))
        {
            queued++;
        }

        Assert.Equal(WebConstants.MaxLinesPerFrame, queued);
    }

    [Fact]
    public async Task AFrameBeyondTheByteLimitClosesWithPolicyViolation()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(new byte[WebConstants.MaxFrameBytes], WebSocketMessageType.Text, endOfMessage: false);

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.PolicyViolation, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task ALineBeyondTheInputLimitSendsAnErrorAndKeepsTheConnection()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(Encoding.UTF8.GetBytes(new string('x', 300) + "\n"));
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.Contains(
            harness.Socket.Sent,
            frame => Encoding.UTF8.GetString(frame.Payload).Contains("line-too-long", StringComparison.Ordinal));
        Assert.False(harness.Channel.TryDequeueCommand(out _));
        Assert.Equal(WebSocketCloseCode.Normal, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task AnOversizedControlFrameClosesWithPolicyViolation()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(new byte[WebConstants.MaxControlBytes + 1], WebSocketMessageType.Binary);

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.PolicyViolation, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task AMalformedControlFrameSendsAnErrorAndContinues()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(Encoding.UTF8.GetBytes("{bad"), WebSocketMessageType.Binary);
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.Contains(
            harness.Socket.Sent,
            frame => Encoding.UTF8.GetString(frame.Payload).Contains("bad-control-frame", StringComparison.Ordinal));
        Assert.Equal(WebSocketCloseCode.Normal, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task AnUnknownProtocolVersionClosesWithProtocolViolation()
    {
        using SessionLoopHarness harness = new();
        harness.Socket.Receive(
            Encoding.UTF8.GetBytes("""{"type":"client.hello","protocol":99}"""),
            WebSocketMessageType.Binary);

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.ProtocolViolation, Assert.Single(harness.Socket.CloseCodes));
    }
}
