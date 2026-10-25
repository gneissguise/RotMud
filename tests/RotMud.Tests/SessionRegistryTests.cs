using RotMud.Server.Net;

namespace RotMud.Tests;

public class SessionRegistryTests
{
    private static DescriptorData CreateSession(long id) =>
        new(id, new ConnectionChannel(), new OutboundBuffer(), "test");

    [Fact]
    public void AddThenGetReturnsTheSession()
    {
        SessionRegistry registry = new();
        using DescriptorData session = CreateSession(1);

        registry.Add(session);

        Assert.Equal(1, registry.Count);
        Assert.True(registry.TryGet(session.Channel, out DescriptorData found));
        Assert.Same(session, found);
    }

    [Fact]
    public void UnknownChannelIsNotFound()
    {
        SessionRegistry registry = new();
        using ConnectionChannel channel = new();

        Assert.False(registry.TryGet(channel, out _));
    }

    [Fact]
    public void RemoveReportsWhetherTheSessionExisted()
    {
        SessionRegistry registry = new();
        using DescriptorData session = CreateSession(1);
        registry.Add(session);

        Assert.True(registry.Remove(session.Channel, out DescriptorData? removed));
        Assert.Same(session, removed);
        Assert.False(registry.Remove(session.Channel, out _));
        Assert.Equal(0, registry.Count);
    }

    [Fact]
    public void ConnectionIdsAreMonotonic()
    {
        SessionRegistry registry = new();

        long first = registry.NextId();
        long second = registry.NextId();

        Assert.Equal(first + 1, second);
    }
}
