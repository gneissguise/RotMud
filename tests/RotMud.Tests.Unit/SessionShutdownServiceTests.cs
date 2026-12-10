using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

/// <summary>
/// The callback that closes live sockets when the host starts stopping.
/// </summary>
/// <remarks>
/// Without it, Kestrel's graceful stop waits on the upgraded WebSocket request until the shutdown
/// timeout expires, and the persistence workers after it are handed a token that is already
/// cancelled. See <see cref="SessionShutdownService"/>.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SessionShutdownServiceTests
{
    private static DescriptorData CreateSession(long id) =>
        new(id, new ConnectionChannel(), new OutboundBuffer(), "test");

    [Fact]
    public async Task ApplicationStoppingClosesEveryLiveSession()
    {
        SessionRegistry registry = new();
        using DescriptorData first = CreateSession(1);
        using DescriptorData second = CreateSession(2);
        registry.Add(first);
        registry.Add(second);

        TestLifetime lifetime = new();
        SessionShutdownService service = new(
            registry,
            lifetime,
            NullLogger<SessionShutdownService>.Instance);

        await service.StartAsync(CancellationToken.None);

        lifetime.StopApplication();

        Assert.True(first.IsClosed);
        Assert.True(second.IsClosed);
        Assert.Equal(WebSocketCloseCode.GoingAway, first.RequestedCloseCode);
        Assert.Equal(WebSocketCloseCode.GoingAway, second.RequestedCloseCode);

        await service.StopAsync(CancellationToken.None);
    }

    private sealed class TestLifetime : IHostApplicationLifetime, IDisposable
    {
        private readonly CancellationTokenSource _stopping = new();
        private readonly CancellationTokenSource _stopped = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => _stopping.Token;

        public CancellationToken ApplicationStopped => _stopped.Token;

        public void StopApplication()
        {
            _stopping.Cancel();
            _stopped.Cancel();
        }

        public void Dispose()
        {
            _stopping.Dispose();
            _stopped.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
