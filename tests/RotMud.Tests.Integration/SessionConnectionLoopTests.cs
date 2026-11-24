using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The connection loop over a scripted socket: frame assembly, the limits, the control frames,
/// both drain timeouts, and the close handshake.
/// </summary>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class SessionConnectionLoopTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task TwoFragmentsAreAssembledIntoOneLine()
    {
        using Harness harness = new();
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
        using Harness harness = new();
        harness.Socket.Receive(Encoding.UTF8.GetBytes("say hello\n"));
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.True(harness.Channel.TryDequeueCommand(out string command));
        Assert.Equal("say hello", command);
    }

    [Fact]
    public async Task ANulByteClosesWithInvalidPayload()
    {
        using Harness harness = new();
        harness.Socket.Receive(Encoding.UTF8.GetBytes("look\0\n"));

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.InvalidPayload, Assert.Single(harness.Socket.CloseCodes));
        Assert.False(harness.Channel.TryDequeueCommand(out _));
    }

    [Fact]
    public async Task InvalidUtf8ClosesWithInvalidPayload()
    {
        using Harness harness = new();
        harness.Socket.Receive([0xFF]);

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.InvalidPayload, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task TwoLinesInOneFrameQueueBothCommands()
    {
        using Harness harness = new();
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
        using Harness harness = new();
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
        using Harness harness = new();
        harness.Socket.Receive(new byte[WebConstants.MaxFrameBytes], WebSocketMessageType.Text, endOfMessage: false);

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.PolicyViolation, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task ALineBeyondTheInputLimitSendsAnErrorAndKeepsTheConnection()
    {
        using Harness harness = new();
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
        using Harness harness = new();
        harness.Socket.Receive(new byte[WebConstants.MaxControlBytes + 1], WebSocketMessageType.Binary);

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.PolicyViolation, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task AMalformedControlFrameSendsAnErrorAndContinues()
    {
        using Harness harness = new();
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
        using Harness harness = new();
        harness.Socket.Receive(
            Encoding.UTF8.GetBytes("""{"type":"client.hello","protocol":99}"""),
            WebSocketMessageType.Binary);

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.ProtocolViolation, Assert.Single(harness.Socket.CloseCodes));
    }

    [Fact]
    public async Task ACloseRequestFromThePulseLoopCarriesItsCode()
    {
        using Harness harness = new();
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

        using Harness harness = new(timeouts);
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

        using Harness harness = new(timeouts);
        harness.Socket.BlockClose = true;
        harness.Socket.ReceiveClose();

        await harness.RunAsync();

        Assert.Equal(WebSocketCloseCode.Normal, Assert.Single(harness.Socket.CloseCodes));
    }

    private sealed class Harness : IDisposable
    {
        public Harness(SessionConnectionTimeouts? timeouts = null)
        {
            Session = new DescriptorData(Registry.NextId(), Channel, Output, "test");
            Registry.Add(Session);
            Loop = new GameLoop(World);
            Loop.AddConnection(Channel);
            Connection = new SessionConnectionLoop(
                Socket,
                World,
                new RecordingSink(),
                Session,
                Channel,
                TimeProvider.System,
                Registry,
                Loop,
                new CharacterSaver(TimeProvider.System),
                NullLogger.Instance,
                timeouts);
        }

        public MudWorld World { get; } = new();

        public SessionRegistry Registry { get; } = new();

        public ConnectionChannel Channel { get; } = new();

        public OutboundBuffer Output { get; } = new();

        public DescriptorData Session { get; }

        public FakeClientSocket Socket { get; } = new();

        public GameLoop Loop { get; }

        public SessionConnectionLoop Connection { get; }

        public async Task RunAsync()
        {
            using CancellationTokenSource timeout = new(Timeout);
            await Connection.RunAsync(timeout.Token);
        }

        public void Dispose() => Session.Dispose();
    }
}
