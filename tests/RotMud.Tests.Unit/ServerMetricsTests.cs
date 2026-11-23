using RotMud.Core.Domain;
using RotMud.Server.Loop;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

/// <summary>
/// The counts the loop publishes for readers that are not the loop, which is what the health
/// endpoint reads instead of walking the live collections.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ServerMetricsTests
{
    [Fact]
    public void PublishCopiesTheLiveCounts()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);

        SessionRegistry sessions = new();
        using DescriptorData session = new(1, new ConnectionChannel(), new OutboundBuffer(), "test");
        sessions.Add(session);

        ServerMetrics metrics = new();
        metrics.Publish(world, sessions);

        Assert.Equal(world.Areas.Count, metrics.Areas);
        Assert.Equal(world.Rooms.Count, metrics.Rooms);
        Assert.Equal(world.Characters.Count, metrics.Characters);
        Assert.Equal(1, metrics.Connections);
    }

    [Fact]
    public void PublishRejectsNullArguments()
    {
        ServerMetrics metrics = new();

        Assert.Throws<ArgumentNullException>(() => metrics.Publish(null!, new SessionRegistry()));
        Assert.Throws<ArgumentNullException>(() => metrics.Publish(new MudWorld(), null!));
    }
}
