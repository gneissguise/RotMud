using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>disconnect</c>: the connection-number form, the character form, and the two traps the
/// source keeps in it.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class DisconnectCommandTests
{
    private sealed class FakeDirectory : IConnectionDirectory
    {
        public HashSet<Character> Sessions { get; } = [];

        public List<long> Disconnected { get; } = [];

        public bool AllowDisconnect { get; set; } = true;

        public bool HasSession(Character character) => Sessions.Contains(character);

        public bool Disconnect(long sessionId)
        {
            Disconnected.Add(sessionId);
            return AllowDisconnect;
        }

        public IReadOnlyList<SessionInfo> Snapshot() => [];

        public SnoopResult Snoop(Character watcher, Character target) => SnoopResult.Started;

        public void ClearSnoops(Character watcher)
        {
        }

        public bool SwitchInto(Character staff, Character mobile) => false;

        public bool ReturnToBody(Character body) => false;
    }

    private static (MudWorld World, Room Room) OneRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(new RoomData
        {
            Vnum = 3001,
            Name = "A room",
            Description = "It is plain.",
        });

        return (world, world.Rooms[0]);
    }

    private static RecordingSink Run(
        MudWorld world,
        Character ch,
        IConnectionDirectory directory,
        string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink, connections: directory), line);
        return sink;
    }

    [Fact]
    public void NoArgumentAsksWhoShouldGo()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);

        Assert.Contains(
            "Disconnect whom?",
            Run(world, staff, new FakeDirectory(), "disconnect").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownNameIsNotHere()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);

        Assert.Contains(
            "They aren't here.",
            Run(world, staff, new FakeDirectory(), "disconnect Nobody").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ACharacterWithNoSessionGetsTheDescriptorLine()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        CommandFixtures.CreatePlayer(world, "Absent", room, level: 5);

        Assert.Contains(
            "Absent doesn't have a descriptor.",
            Run(world, staff, new FakeDirectory(), "disconnect Absent").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AnOrdinaryDisconnectSavesAndClosesTheTarget()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        Character victim = CommandFixtures.CreatePlayer(world, "Cheater", room, level: 5);
        FakeDirectory directory = new();
        directory.Sessions.Add(victim);

        RecordingSink sink = Run(world, staff, directory, "disconnect Cheater");

        Assert.Contains("Ok.", sink.TextFor(staff), StringComparison.Ordinal);
        Assert.Contains(victim, sink.SavedCharacters);
        Assert.Contains(victim, sink.ClosedSessions);
        Assert.DoesNotContain(staff, sink.ClosedSessions);
    }

    [Fact]
    public void ANumberClosesTheConnectionForTheHighestTrust()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        FakeDirectory directory = new();

        RecordingSink sink = Run(world, staff, directory, "disconnect 7");

        Assert.Contains("Ok.", sink.TextFor(staff), StringComparison.Ordinal);
        Assert.Equal([7L], directory.Disconnected);
    }

    [Fact]
    public void ANumberIsRefusedInSilenceBelowTheHighestTrust()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 109);
        FakeDirectory directory = new();

        string text = Run(world, staff, directory, "disconnect 7").Text;

        Assert.DoesNotContain("Ok.", text, StringComparison.Ordinal);
        Assert.Empty(directory.Disconnected);
    }

    [Fact]
    public void AKeyedTargetTurnsTheCommandBackOnTheSpeaker()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 109);
        Character victim = CommandFixtures.CreatePlayer(world, "Owner", room, level: 5);
        victim.Act |= (ActFlags)(ulong)PlayerFlags.Key;

        FakeDirectory directory = new();
        directory.Sessions.Add(victim);

        RecordingSink sink = Run(world, staff, directory, "disconnect Owner");

        Assert.Contains(staff, sink.ClosedSessions);
        Assert.DoesNotContain(victim, sink.ClosedSessions);
        Assert.DoesNotContain("Ok.", sink.TextFor(staff), StringComparison.Ordinal);
    }

    [Fact]
    public void AMaxLevelVictimIsHiddenFromALowerSpeaker()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 109);
        Character peer = CommandFixtures.CreatePlayer(world, "Owner", room, level: 110);

        FakeDirectory directory = new();
        directory.Sessions.Add(peer);

        RecordingSink sink = Run(world, staff, directory, "disconnect Owner");

        Assert.Contains("They aren't here.", sink.TextFor(staff), StringComparison.Ordinal);
        Assert.Empty(sink.ClosedSessions);
    }
}
