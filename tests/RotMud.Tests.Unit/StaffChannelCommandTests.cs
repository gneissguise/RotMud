using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers <c>wiznet</c> and the five echoes, which between them are the whole staff chat
/// surface.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class StaffChannelCommandTests
{
    [Fact]
    public void Wiznet_WithNoArgument_TogglesTheBitBothWays()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        string first = f.Run(staff, "wiznet");

        Assert.True((staff.Wiznet & WiznetFlags.On) != 0);
        Assert.Contains("Welcome to Wiznet!", first, StringComparison.Ordinal);

        string second = f.Run(staff, "wiznet");

        Assert.True((staff.Wiznet & WiznetFlags.On) == 0);
        Assert.Contains("Signing off of Wiznet.", second, StringComparison.Ordinal);
    }

    [Fact]
    public void Wiznet_OnAndOffWordsSetTheBit()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("Welcome to Wiznet!", f.Run(staff, "wiznet on"), StringComparison.Ordinal);
        Assert.True((staff.Wiznet & WiznetFlags.On) != 0);

        Assert.Contains("Signing off of Wiznet.", f.Run(staff, "wiznet off"), StringComparison.Ordinal);
        Assert.True((staff.Wiznet & WiznetFlags.On) == 0);
    }

    [Fact]
    public void Wiznet_AcceptsAPrefixOfTheWord()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        f.Run(staff, "wiznet o");

        Assert.True((staff.Wiznet & WiznetFlags.On) != 0);
    }

    [Fact]
    public void Wiznet_StatusListsTheBitsThatAreSet()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        staff.Wiznet = WiznetFlags.On | WiznetFlags.Secure;

        string output = f.Run(staff, "wiznet status");

        Assert.Contains("Wiznet status:", output, StringComparison.Ordinal);
        Assert.Contains("on secure", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Wiznet_StatusSaysOffWhenTheOnBitIsClear()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        string output = f.Run(staff, "wiznet status");

        Assert.Contains("off", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Wiznet_ShowListsOnlyTheOptionsTheTrustReaches()
    {
        Fixture f = new();
        Character angel = f.Staff("Angel", Levels.MaxLevel - 7);

        string output = f.Run(angel, "wiznet show");

        Assert.Contains("Wiznet options available to you are:", output, StringComparison.Ordinal);
        Assert.Contains("on prefix", output, StringComparison.Ordinal);
        Assert.DoesNotContain("secure", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Wiznet_TogglesWhicheverOptionIsNamed()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        string output = f.Run(staff, "wiznet penalties");

        Assert.True((staff.Wiznet & WiznetFlags.Penalties) != 0);
        Assert.Contains("You will now see penalties on wiznet.", output, StringComparison.Ordinal);

        output = f.Run(staff, "wiznet penalties");

        Assert.True((staff.Wiznet & WiznetFlags.Penalties) == 0);
        Assert.Contains("You will no longer see penalties on wiznet.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Wiznet_RefusesAnOptionAboveTheReadersTrust()
    {
        Fixture f = new();
        Character avatar = f.Staff("Avatar", Levels.Immortal);

        string output = f.Run(avatar, "wiznet secure");

        Assert.Contains("No such option.", output, StringComparison.Ordinal);
        Assert.True((avatar.Wiznet & WiznetFlags.Secure) == 0);
    }

    [Fact]
    public void Wiznet_RefusesAWordThatIsNotInTheTable()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("No such option.", f.Run(staff, "wiznet bananas"), StringComparison.Ordinal);
    }

    [Fact]
    public void GlobalEcho_ReachesEveryPlayerWithTheBracketOnlyForEquals()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker", 108);
        Character peer = f.Player("Peer", f.Room, 108);
        Character junior = f.Staff("Junior", 102);
        Character mobile = f.Mobile("guard", "the guard");

        f.Run(speaker, "gecho Server going down");

        Assert.Contains("global> Server going down", f.Sink.TextFor(peer), StringComparison.Ordinal);
        Assert.Contains("global> Server going down", f.Sink.TextFor(speaker), StringComparison.Ordinal);
        Assert.Contains("Server going down", f.Sink.TextFor(junior), StringComparison.Ordinal);
        Assert.DoesNotContain("global>", f.Sink.TextFor(junior), StringComparison.Ordinal);
        Assert.Equal("", f.Sink.TextFor(mobile));
    }

    [Fact]
    public void GlobalEcho_RefusesAnEmptyLine()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker");

        Assert.Contains("Global echo what?", f.Run(speaker, "gecho"), StringComparison.Ordinal);
    }

    [Fact]
    public void LocalEcho_ReachesOnlyTheSpeakersRoom()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker", 108);
        Character neighbour = f.Player("Neighbour", f.Room, 102);
        Character elsewhere = f.Player("Elsewhere", f.OtherRoom, 102);

        f.Run(speaker, "echo Look out");

        // The bracket marks the line only for a reader at or above the speaker's level.
        Assert.Contains("Look out", f.Sink.TextFor(neighbour), StringComparison.Ordinal);
        Assert.DoesNotContain("local>", f.Sink.TextFor(neighbour), StringComparison.Ordinal);
        Assert.Equal("", f.Sink.TextFor(elsewhere));
    }

    [Fact]
    public void LocalEcho_RefusesAnEmptyLine()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker");

        Assert.Contains("Local echo what?", f.Run(speaker, "echo"), StringComparison.Ordinal);
    }

    [Fact]
    public void ZoneEcho_ReachesTheWholeAreaAndNoFurther()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker", 108);
        Character inArea = f.Player("InArea", f.OtherRoom, 102);
        Character otherArea = f.Player("OtherArea", f.SeparateRoom, 102);

        f.Run(speaker, "zecho Zone line");

        Assert.Contains("Zone line", f.Sink.TextFor(inArea), StringComparison.Ordinal);
        Assert.DoesNotContain("zone>", f.Sink.TextFor(inArea), StringComparison.Ordinal);
        Assert.Equal("", f.Sink.TextFor(otherArea));
    }

    [Fact]
    public void ZoneEcho_RefusesAnEmptyLine()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker");

        Assert.Contains("Zone echo what?", f.Run(speaker, "zecho"), StringComparison.Ordinal);
    }

    [Fact]
    public void PersonalEcho_ReachesTheTargetAndTheSpeaker()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker", 108);
        Character target = f.Player("Target", f.Room, 1);

        f.Run(speaker, "pecho target Just you");

        // The speaker outranks the target, so only the speaker sees the bracket.
        Assert.Contains("Just you", f.Sink.TextFor(target), StringComparison.Ordinal);
        Assert.DoesNotContain("personal>", f.Sink.TextFor(target), StringComparison.Ordinal);
        Assert.Contains("personal> Just you", f.Sink.TextFor(speaker), StringComparison.Ordinal);
    }

    [Fact]
    public void PersonalEcho_RefusesAMissingTargetOrMessage()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker", 108);

        Assert.Contains("Personal echo what?", f.Run(speaker, "pecho"), StringComparison.Ordinal);
        Assert.Contains("Personal echo what?", f.Run(speaker, "pecho target"), StringComparison.Ordinal);
        Assert.Contains("Target not found.", f.Run(speaker, "pecho nobody hello"), StringComparison.Ordinal);
    }

    [Fact]
    public void WarnEcho_RepeatsTheFramedLineThreeTimes()
    {
        Fixture f = new();
        // wecho is implementor only at the table, so the speaker takes the default rank.
        Character speaker = f.Staff("Speaker");
        Character reader = f.Player("Reader", f.Room, 1);

        f.Run(speaker, "wecho Alarm");

        string text = f.Sink.TextFor(reader);
        Assert.Contains("{z{B***{x {RAlarm{x {z{B***{x", text, StringComparison.Ordinal);
        Assert.Equal(3, CountOccurrences(text, "Alarm"));
    }

    [Fact]
    public void WarnEcho_RefusesAnEmptyLine()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker");

        Assert.Contains("Warn echo what?", f.Run(speaker, "wecho"), StringComparison.Ordinal);
    }

    [Fact]
    public void WarnEcho_PacifiesTheWorldAfterTheWarning()
    {
        Fixture f = new();
        Character speaker = f.Staff("Speaker");
        Character first = f.Player("Novice", f.Room, 1);
        Character second = f.Player("Brawler", f.Room, 1);
        Character guard = f.Mobile("guard", "the guard");
        guard.Act |= ActFlags.Aggressive;
        first.StartFighting(second);
        second.StartFighting(first);

        f.Run(speaker, "wecho Alarm");

        // The source ends do_wecho with do_restore "all" and do_allpeace; the second of those
        // landed with 2.66 and is what stops a brawl breaking out under the warning.
        Assert.Null(first.Fighting);
        Assert.Null(second.Fighting);
        Assert.True((guard.Act & ActFlags.Aggressive) == 0);
    }

    private static int CountOccurrences(string text, string needle)
    {
        int count = 0;

        for (int index = text.IndexOf(needle, StringComparison.Ordinal);
            index >= 0;
            index = text.IndexOf(needle, index + needle.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private sealed class Fixture
    {
        private readonly MudWorld _world = new();

        public Fixture()
        {
            RoomData first = new()
            {
                Vnum = 3001,
                Name = "First",
                Description = "A room.",
                Resets = [new ResetData('O', 4001, 1, 0, 0)],
            };

            RoomData second = new()
            {
                Vnum = 3002,
                Name = "Second",
                Description = "Another room.",
                Resets = [new ResetData('M', 5001, 1, 3002, 0)],
            };

            Area area = new(new AreaHeader { FileName = "test.are", Name = "Test", MinVnum = 0, MaxVnum = 3999 })
            {
                Rooms = [first, second],
                Mobiles =
                [
                    new MobileData
                    {
                        Vnum = 5001,
                        PlayerName = "guard",
                        ShortDescription = "the guard",
                        LongDescription = "A guard stands here.",
                        Description = "He looks bored.",
                        NewFormat = true,
                        Level = 5,
                    },
                ],
                Objects =
                [
                    new ObjectData
                    {
                        Vnum = 4001,
                        Name = "sword",
                        ShortDescription = "a sword",
                        Description = "A sword lies here.",
                        ItemType = 5,
                        NewFormat = true,
                        Level = 3,
                    },
                ],
            };

            Area elsewhere = new(new AreaHeader
            {
                FileName = "elsewhere.are",
                Name = "Elsewhere",
                MinVnum = 4000,
                MaxVnum = 4999,
            })
            {
                Rooms = [new RoomData { Vnum = 4001, Name = "Far", Description = "Far away." }],
            };

            _world.AddArea(area);
            _world.AddArea(elsewhere);
            _world.AddObjectPrototype(area.Objects[0]);

            Room = _world.GetRoom(3001)!;
            OtherRoom = _world.GetRoom(3002)!;
            SeparateRoom = _world.GetRoom(4001)!;
        }

        public MudWorld World => _world;

        public RecordingSink Sink { get; } = new();

        public Room Room { get; }

        public Room OtherRoom { get; }

        public Room SeparateRoom { get; }

        public Character Staff(string name, int level = Levels.MaxLevel) =>
            CommandFixtures.CreatePlayer(_world, name, Room, level);

        public Character Player(string name, Room room, int level) =>
            CommandFixtures.CreatePlayer(_world, name, room, level);

        public Character Mobile(string name, string shortDescription) =>
            CommandFixtures.CreateMobile(_world, name, shortDescription, Room);

        public string Run(Character actor, string line)
        {
            CommandContext context = new(actor, _world, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);
            return Sink.TextFor(actor);
        }
    }
}
