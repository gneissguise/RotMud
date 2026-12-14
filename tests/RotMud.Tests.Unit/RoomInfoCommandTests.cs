using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>exits</c> and <c>scan</c>, the two verbs that describe the rooms around a character.
/// </summary>
/// <remarks>
/// Both walk the six exit slots and both prefer the evil-aligned underground slot, so the fixtures
/// link the same small map for each case: two rooms north of the character, one east, and a
/// destination that is either lit or dark.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class RoomInfoCommandTests
{
    [Fact]
    public void Exits_ListsTheOpenDoors()
    {
        Fixture f = Setup();

        string text = f.Run("exits");

        Assert.Contains("Obvious exits:", text, StringComparison.Ordinal);
        Assert.Contains("North - The Far Room", text, StringComparison.Ordinal);
        Assert.Contains("East  - The Side Room", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Exits_SkipsAClosedDoor()
    {
        Fixture f = Setup();

        f.North.Flags = ExitFlags.IsDoor | ExitFlags.Closed;

        string text = f.Run("exits");

        Assert.DoesNotContain("North", text, StringComparison.Ordinal);
        Assert.Contains("East  - The Side Room", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Exits_WithNoOpenDoors_SaysNone()
    {
        Fixture f = Setup();

        f.North.Flags = ExitFlags.IsDoor | ExitFlags.Closed;
        f.East.Flags = ExitFlags.IsDoor | ExitFlags.Closed;

        Assert.Contains("None.", f.Run("exits"), StringComparison.Ordinal);
    }

    [Fact]
    public void Exits_Auto_PrintsTheBracketLineAndEndsIt()
    {
        Fixture f = Setup();

        string text = f.Run("exits auto");

        Assert.Equal("[Exits: north east]\n", text);
    }

    [Fact]
    public void Exits_AnImmortal_SeesTheRoomNumbers()
    {
        Fixture f = Setup(immortal: true);

        string text = f.Run("exits");

        Assert.Contains("Obvious exits from room 3001:", text, StringComparison.Ordinal);
        Assert.Contains("(room 3002)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Exits_IntoADarkRoom_SaysTooDark()
    {
        Fixture f = Setup();

        f.There.Flags = RoomFlags.Dark;

        Assert.Contains("Too dark to tell", f.Run("exits"), StringComparison.Ordinal);
    }

    [Fact]
    public void Exits_ACarriedLightDoesNotRevealADarkDestination()
    {
        Fixture f = Setup();

        f.There.Flags = RoomFlags.Dark;

        GameObject torch = new(new ObjectData
        {
            Vnum = 5602,
            Name = "torch",
            ShortDescription = "a torch",
            Description = "",
            ItemType = ItemTypes.Light,
            WearFlags = WearFlags.Take,
            Value = [0, 0, 50, 0, 0],
        });

        f.World.AddGameObject(torch);
        f.Actor.AddCarried(torch);

        Assert.True(f.Actor.Wear(torch, WearSlots.Light));
        Assert.Equal(1, f.Here.Light);
        Assert.Contains("Too dark to tell", f.Run("exits"), StringComparison.Ordinal);
    }

    [Fact]
    public void Exits_WhileBlind_Refuses()
    {
        Fixture f = Setup();

        f.Actor.AffectedBy |= AffectedBy.Blind;

        Assert.Contains("You can't see a thing!", f.Run("exits"), StringComparison.Ordinal);
    }

    [Fact]
    public void Exits_ThroughAPortalObject_NamesTheDirection()
    {
        Fixture f = Setup();

        f.North.Flags = ExitFlags.IsDoor | ExitFlags.Closed;

        f.Place(new ObjectData
        {
            Vnum = 5601,
            Name = "north",
            ShortDescription = "a shimmering gate",
            Description = "",
            ItemType = ItemTypes.Exit,
            Value = [3002, 0, 0, 0, 0],
        });

        Assert.Contains("North - The Far Room", f.Run("exits"), StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_WithNobodyAround_SaysOnlyTheHeader()
    {
        Fixture f = Setup();

        string text = f.Run("scan");

        Assert.Contains("Looking around you see:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("right here.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_SeesSomeoneInTheRoom()
    {
        Fixture f = Setup();
        CommandFixtures.CreatePlayer(f.World, "Watcher", f.Actor.InRoom!);

        Assert.Contains("Watcher, right here.", f.Run("scan"), StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_SeesSomeoneOneRoomAway()
    {
        Fixture f = Setup();
        CommandFixtures.CreatePlayer(f.World, "Watcher", f.There);

        Assert.Contains(
            "Something is moving nearby to the north.",
            f.Run("scan"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_North_ReachesThreeRooms()
    {
        Fixture f = Setup();

        CommandFixtures.CreatePlayer(f.World, "Near", f.There);
        CommandFixtures.CreatePlayer(f.World, "Middle", f.World.GetRoom(3003)!);
        CommandFixtures.CreatePlayer(f.World, "Watcher", f.World.GetRoom(3004)!);

        string text = f.Run("scan north");

        Assert.Contains("Something is moving nearby to the north.", text, StringComparison.Ordinal);
        Assert.Contains("Something is moving not far north.", text, StringComparison.Ordinal);
        Assert.Contains("Something is moving far to the north.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_WithFarSight_NamesPeopleAtADistance()
    {
        Fixture f = Setup();
        CommandFixtures.CreatePlayer(f.World, "Watcher", f.There);

        f.Actor.AffectedBy |= AffectedBy.FarSight;

        Assert.Contains(
            "Watcher, nearby to the north.",
            f.Run("scan"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_SkipsACharacterInvisibleToTheScanner()
    {
        Fixture f = Setup();

        Character hidden = CommandFixtures.CreatePlayer(f.World, "Hidden", f.There);

        hidden.InvisLevel = 100;

        Assert.DoesNotContain("Hidden", f.Run("scan"), StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_WhileBlind_Refuses()
    {
        Fixture f = Setup();

        f.Actor.AffectedBy |= AffectedBy.Blind;

        Assert.Contains(
            "Maybe it would help if you could see?",
            f.Run("scan"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_AWordThatIsNotADirection_AsksWhichWay()
    {
        Fixture f = Setup();

        Assert.Contains(
            "Which way do you want to scan?",
            f.Run("scan sideways"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Look_WithTheAutoExitFlag_EndsTheExitsLine()
    {
        Fixture f = Setup();

        f.Actor.Act = (ActFlags)((ulong)f.Actor.Act | (ulong)PlayerFlags.AutoExit);

        string text = f.Run("look");

        Assert.Contains("[Exits: north east]\n", text, StringComparison.Ordinal);
    }

    private static Fixture Setup(bool immortal = false)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Test Room"),
            CommandFixtures.CreateRoomData(3002, "The Far Room"),
            CommandFixtures.CreateRoomData(3003, "The Second Room"),
            CommandFixtures.CreateRoomData(3004, "The Third Room"),
            CommandFixtures.CreateRoomData(3005, "The Side Room"));

        Room here = world.GetRoom(3001)!;
        Room there = world.GetRoom(3002)!;
        Room second = world.GetRoom(3003)!;
        Room third = world.GetRoom(3004)!;
        Room side = world.GetRoom(3005)!;

        CommandFixtures.Link(here, Directions.North, there, "door", ExitFlags.None);
        CommandFixtures.Link(here, Directions.East, side, "door", ExitFlags.None);
        CommandFixtures.Link(there, Directions.North, second, "door", ExitFlags.None);
        CommandFixtures.Link(second, Directions.North, third, "door", ExitFlags.None);

        Character actor = CommandFixtures.CreatePlayer(
            world,
            "Actor",
            here,
            immortal ? Levels.Immortal : 20);

        return new Fixture(world, actor, here, there);
    }

    private sealed class Fixture(MudWorld world, Character actor, Room here, Room there)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Room Here { get; } = here;

        public Room There { get; } = there;

        public RecordingSink Sink { get; } = new();

        public Exit North => Here.Exits[Directions.North]!;

        public Exit East => Here.Exits[Directions.East]!;

        public GameObject Place(ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            Here.AddObject(item);

            return item;
        }

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
