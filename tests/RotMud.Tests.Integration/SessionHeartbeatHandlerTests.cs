using System.Text;
using RotMud.Core.Domain;
using RotMud.Server.Loop;
using RotMud.Server.Net;

namespace RotMud.Tests.Integration;

[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class SessionHeartbeatHandlerTests
{

    private sealed class Harness
    {
        private readonly SessionRegistry _sessions = new();

        public Harness()
        {
            Clock = new FakeTimeProvider(new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
            Writer = new PromptWriter();
            Session = new DescriptorData(1, new ConnectionChannel(), new OutboundBuffer(), "test");
            Session.MarkActivity(Clock.GetUtcNow());
            _sessions.Add(Session);
            Handler = new SessionHeartbeatHandler(_sessions, Writer, Clock);
        }

        public FakeTimeProvider Clock { get; }

        public PromptWriter Writer { get; }

        public DescriptorData Session { get; }

        public SessionHeartbeatHandler Handler { get; }

        public List<string> Drain()
        {
            List<string> frames = [];

            while (Session.Output.TryRead(out OutboundChunk chunk))
            {
                frames.Add(Encoding.UTF8.GetString(chunk.Memory.Span));
                Session.Output.Release(chunk);
            }

            return frames;
        }
    }

    [Fact]
    public void ThePingLeavesThePulsesTextStaged()
    {
        Harness harness = new();
        harness.Writer.WriteText(harness.Session, "You see a plain room.");

        for (int step = 0; step < 10; step++)
        {
            harness.Clock.SetUtcNow(harness.Clock.GetUtcNow().AddSeconds(3));
            harness.Session.MarkActivity(harness.Clock.GetUtcNow());
            harness.Handler.Execute();
        }

        // The ping is the only frame: the staged game text stays in the buffer so the pulse's text
        // and its prompt go out together instead of either side of the control message.
        List<string> frames = harness.Drain();
        Assert.Single(frames);
        Assert.Contains("server.ping", frames[0], StringComparison.Ordinal);
        Assert.True(harness.Session.Staging.WrittenCount > 0);
    }

    [Fact]
    public void ActiveSessionStaysOpen()
    {
        Harness harness = new();

        harness.Clock.SetUtcNow(harness.Clock.GetUtcNow().AddSeconds(30));
        harness.Session.MarkActivity(harness.Clock.GetUtcNow());
        harness.Handler.Execute();

        Assert.False(harness.Session.IsClosed);
    }

    [Fact]
    public void IdleSessionIsClosedWithTheIdleCode()
    {
        Harness harness = new();

        harness.Clock.SetUtcNow(harness.Clock.GetUtcNow().AddSeconds(91));
        harness.Handler.Execute();

        Assert.True(harness.Session.IsClosed);
        Assert.Equal(WebSocketCloseCode.Idle, harness.Session.RequestedCloseCode);
    }

    [Fact]
    public void SessionExactlyAtTheDeadlineIsClosed()
    {
        Harness harness = new();

        harness.Clock.SetUtcNow(harness.Clock.GetUtcNow().Add(WebConstants.IdleTimeout));
        harness.Handler.Execute();

        Assert.True(harness.Session.IsClosed);
    }

    [Fact]
    public void SessionJustInsideTheDeadlineStaysOpen()
    {
        Harness harness = new();

        harness.Clock.SetUtcNow(harness.Clock.GetUtcNow().Add(WebConstants.IdleTimeout).AddSeconds(-1));
        harness.Handler.Execute();

        Assert.False(harness.Session.IsClosed);
    }

    [Fact]
    public void PingIsSentEveryTenthViolencePhase()
    {
        Harness harness = new();

        for (int phase = 0; phase < 9; phase++)
        {
            harness.Handler.Execute();
        }

        Assert.DoesNotContain(harness.Drain(), frame => frame.Contains("server.ping", StringComparison.Ordinal));

        harness.Handler.Execute();

        Assert.Contains(harness.Drain(), frame => frame.Contains("server.ping", StringComparison.Ordinal));
    }

    [Fact]
    public void PingCarriesTheClockAsItsNonce()
    {
        Harness harness = new();

        for (int phase = 0; phase < 10; phase++)
        {
            harness.Handler.Execute();
        }

        string frame = Assert.Single(harness.Drain());
        Assert.Contains($"\"nonce\":{harness.Clock.GetUtcNow().ToUnixTimeSeconds()}", frame, StringComparison.Ordinal);
    }

    [Fact]
    public void ClosedSessionIsIgnored()
    {
        Harness harness = new();
        harness.Session.RequestClose(WebSocketCloseCode.GoingAway);

        harness.Clock.SetUtcNow(harness.Clock.GetUtcNow().AddSeconds(120));
        harness.Handler.Execute();

        Assert.Equal(WebSocketCloseCode.GoingAway, harness.Session.RequestedCloseCode);
    }

    [Fact]
    public void PulseLoopDrivesTheHandler()
    {
        Harness harness = new();
        GameLoop loop = new(new MudWorld(), handlers: [harness.Handler]);
        loop.AddConnection(harness.Session.Channel);

        harness.Clock.SetUtcNow(harness.Clock.GetUtcNow().AddSeconds(120));

        for (int pulse = 0; pulse < PulseConstants.PulseViolence; pulse++)
        {
            loop.Step();
        }

        Assert.True(harness.Session.IsClosed);
        Assert.Equal(WebSocketCloseCode.Idle, harness.Session.RequestedCloseCode);
    }

    [Fact]
    public void SnapshotReturnsRegisteredSessions()
    {
        SessionRegistry registry = new();
        DescriptorData first = new(1, new ConnectionChannel(), new OutboundBuffer(), "one");
        DescriptorData second = new(2, new ConnectionChannel(), new OutboundBuffer(), "two");

        registry.Add(first);
        registry.Add(second);

        Assert.Equal(2, registry.Snapshot().Count);
    }

    [Fact]
    public void IdleCodeIsTheDocumentedValue()
    {
        Assert.Equal(4000, WebSocketCloseCode.Idle);
        Assert.Equal(30, WebConstants.PingInterval.TotalSeconds);
        Assert.Equal(90, WebConstants.IdleTimeout.TotalSeconds);
    }
}
