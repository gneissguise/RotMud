using RotMud.Core.Domain;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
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
    public void UnbindingASnooperClearsEveryVictimsBackPointer()
    {
        SessionRegistry registry = new();
        using DescriptorData reader = CreateSession(1);
        using DescriptorData victim = CreateSession(2);
        Character watched = new(7, "watched");

        victim.Character = watched;
        registry.BindCharacter(victim);
        victim.SnoopBy = reader;

        registry.UnbindCharacter(reader);

        // The victim holds the pointer, so leaving it would keep the departing descriptor and its
        // character alive for the life of the process.
        Assert.Null(victim.SnoopBy);
    }

    [Fact]
    public void ConnectionIdsAreMonotonic()
    {
        SessionRegistry registry = new();

        long first = registry.NextId();
        long second = registry.NextId();

        Assert.Equal(first + 1, second);
    }

    /// <summary>
    /// A rebind moves the index entry and leaves the snoops alone, which is what a puppeteer changing
    /// bodies needs: <c>do_switch</c> rewrites the descriptor's character and original and never
    /// touches <c>snoop_by</c>.
    /// </summary>
    [Fact]
    public void RebindCharacterKeepsTheSnoopsTheSessionHolds()
    {
        SessionRegistry registry = new();
        using DescriptorData reader = CreateSession(1);
        using DescriptorData victim = CreateSession(2);
        Character staff = new(7, "staff");
        Character body = new(8, "a goblin");

        reader.Character = staff;
        registry.BindCharacter(reader);
        victim.Character = new Character(9, "target");
        registry.BindCharacter(victim);
        victim.SnoopBy = reader;

        reader.Character = body;
        registry.RebindCharacter(reader, staff);

        Assert.Same(reader, victim.SnoopBy);
        Assert.False(registry.TryGetByCharacter(staff.Id, out _));
        Assert.True(registry.TryGetByCharacter(body.Id, out DescriptorData found));
        Assert.Same(reader, found);
        Assert.Throws<ArgumentNullException>(() => registry.RebindCharacter(null!, staff));
        Assert.Throws<ArgumentNullException>(() => registry.RebindCharacter(reader, null!));
    }

    /// <summary>
    /// The rebind drops only the entry it owns. A character who already reconnected belongs to the
    /// newer descriptor, and taking that entry would leave the character with no session at all.
    /// </summary>
    [Fact]
    public void RebindCharacterLeavesAnEntryItDoesNotOwn()
    {
        SessionRegistry registry = new();
        using DescriptorData stale = CreateSession(1);
        using DescriptorData current = CreateSession(2);
        Character staff = new(7, "staff");
        Character body = new(8, "a goblin");

        current.Character = staff;
        registry.BindCharacter(current);

        stale.Character = body;
        registry.RebindCharacter(stale, staff);

        Assert.True(registry.TryGetByCharacter(staff.Id, out DescriptorData found));
        Assert.Same(current, found);
        Assert.True(registry.TryGetByCharacter(body.Id, out _));
    }

    [Fact]
    public void CloseAllRequestsEveryOpenSessionAndReportsTheCount()
    {
        SessionRegistry registry = new();
        using DescriptorData first = CreateSession(1);
        using DescriptorData second = CreateSession(2);
        registry.Add(first);
        registry.Add(second);

        int closing = registry.CloseAll(WebSocketCloseCode.GoingAway);

        Assert.Equal(2, closing);
        Assert.True(first.IsClosed);
        Assert.True(second.IsClosed);
        Assert.Equal(WebSocketCloseCode.GoingAway, first.RequestedCloseCode);
        Assert.Equal(WebSocketCloseCode.GoingAway, second.RequestedCloseCode);
    }

    [Fact]
    public void CloseAllLeavesAnAlreadyClosingSessionAlone()
    {
        SessionRegistry registry = new();
        using DescriptorData session = CreateSession(1);
        registry.Add(session);

        session.RequestClose(WebSocketCloseCode.Idle);

        Assert.Equal(0, registry.CloseAll(WebSocketCloseCode.GoingAway));

        // The first close wins, which is what tells a player dropped for idling apart from one
        // dropped because the server is leaving.
        Assert.Equal(WebSocketCloseCode.Idle, session.RequestedCloseCode);
    }
}
