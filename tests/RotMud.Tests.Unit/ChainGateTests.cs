using RotMud.Commands.Interp;
using RotMud.Commands.World;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Resets;
using RotMud.IO.Area;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>randomize_entrances</c> (<c>db.c:4073</c>) and the <c>enter_exit</c> walk behind it: the
/// gate that stands in for a missing exit, the drifting chain, and the clan hall pair.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ChainGateTests
{
    [Fact]
    public void Randomize_TheBootPassHangsTheChainOverAReachableRoom()
    {
        (MudWorld world, Room anchor, _) = ChainWorld();

        Entrances.Randomize(world, 0, new ScriptedRandom(0));

        Assert.Equal(3101, world.ChainRoom);
        Assert.Equal(3101, Assert.Single(Items(anchor)).Value[0]);
        Assert.Equal(Entrances.ChainVnum, Assert.Single(Items(world.GetRoom(3101)!)).Vnum);
    }

    [Fact]
    public void Randomize_TheChainGivesUpOnALowRoll()
    {
        (MudWorld world, Room anchor, _) = ChainWorld();

        Entrances.Randomize(world, 0, new ScriptedRandom(0));

        GameObject gate = Assert.Single(Items(anchor));

        // Half the time the tick asks and is told no, which is the source's 500 in 1000.
        Entrances.Randomize(world, Entrances.ChainRoomVnum, new ScriptedRandom(0), new RecordingSink());

        Assert.Equal(3101, world.ChainRoom);
        Assert.Same(gate, Assert.Single(Items(anchor)));
    }

    [Fact]
    public void Randomize_TheChainDriftsOnAHighRoll()
    {
        (MudWorld world, Room anchor, _) = ChainWorld();

        Entrances.Randomize(world, 0, new ScriptedRandom(0));

        Room start = world.GetRoom(3101)!;
        Room next = world.GetRoom(3102)!;
        Character witness = CommandFixtures.CreatePlayer(world, "Witness", start);
        Character greeter = CommandFixtures.CreatePlayer(world, "Greeter", next);
        RecordingSink sink = new();

        Entrances.Randomize(world, Entrances.ChainRoomVnum, new ScriptedRandom(500), sink);

        Assert.Equal(3102, world.ChainRoom);
        Assert.Equal(3102, Assert.Single(Items(anchor)).Value[0]);
        Assert.DoesNotContain(Items(start), item => item.Vnum == Entrances.ChainVnum);
        Assert.Equal(Entrances.ChainVnum, Assert.Single(Items(next)).Vnum);

        // Each room hears only its own half of the drift.
        Assert.Contains("The chain drifts off to the north.", sink.TextFor(witness));
        Assert.Contains("A chain drifts in from the south.", sink.TextFor(greeter));
        Assert.DoesNotContain("drifts in", sink.TextFor(witness));
    }

    [Fact]
    public void Randomize_AClanGateNeverLandsInALawRoom()
    {
        MudWorld world = GatedWorld(
            CommandFixtures.CreateRoomData(3002, "The Court", "A court.\n\r", Sectors.City, RoomFlags.Law),
            CommandFixtures.CreateRoomData(3001, "The Hall", "A hall.\n\r", Sectors.City));

        Room hall = world.GetRoom(3001)!;
        Room court = world.GetRoom(3002)!;

        // The only candidate besides the hall is a law room, so the draw has nowhere to land.
        Entrances.RandomizeClans(world, [3001], new ScriptedRandom(0));

        Assert.Null(hall.Contents);
        Assert.Null(court.Contents);
    }

    [Fact]
    public void Randomize_AClanGateIsReciprocal()
    {
        MudWorld world = GatedWorld(
            CommandFixtures.CreateRoomData(3002, "The Court", "A court.\n\r", Sectors.City, RoomFlags.Law),
            CommandFixtures.CreateRoomData(3001, "The Hall", "A hall.\n\r", Sectors.City),
            CommandFixtures.CreateRoomData(3003, "The Yard", "A yard.\n\r", Sectors.City));

        Room hall = world.GetRoom(3001)!;
        Room yard = world.GetRoom(3003)!;

        // Door one (east) on the hall, and room index two (the yard) as the far side.
        Entrances.RandomizeClans(world, [3001], new QueueRandom(1, 2));

        GameObject outbound = Assert.Single(Items(hall));
        GameObject inbound = Assert.Single(Items(yard));

        Assert.Equal("exit east", outbound.Keywords);
        Assert.Equal("east", outbound.ShortDescription);
        Assert.Equal(3003, outbound.Value[0]);
        Assert.Equal("exit west", inbound.Keywords);
        Assert.Equal(3001, inbound.Value[0]);
    }

    [Fact]
    public void Randomize_AShuffledHallDropsItsOldPairFirst()
    {
        // A safe hall cannot be its own landing, which keeps the draw on the yard.
        MudWorld world = GatedWorld(
            CommandFixtures.CreateRoomData(3001, "The Hall", "A hall.\n\r", Sectors.City, RoomFlags.Safe),
            CommandFixtures.CreateRoomData(3003, "The Yard", "A yard.\n\r", Sectors.City));

        Room hall = world.GetRoom(3001)!;
        Room yard = world.GetRoom(3003)!;

        PlaceGate(world, hall, Directions.North, yard.Vnum, "exit north");
        PlaceGate(world, yard, Directions.South, hall.Vnum, "exit south");

        // Door zero (north) each time, and the yard as the landing.
        Entrances.RandomizeClans(world, [3001], new QueueRandom(0, 1));
        Entrances.RandomizeClans(world, [3001], new QueueRandom(0, 1));

        Assert.Equal("exit north", Assert.Single(Items(hall)).Keywords);
        Assert.Equal(3003, Assert.Single(Items(hall)).Value[0]);
        Assert.Equal("exit south", Assert.Single(Items(yard)).Keywords);
    }

    [Fact]
    public void Exits_ListsAGateWhereTheRoomHasNoExit()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "Here", "Here.\n\r", Sectors.City),
            CommandFixtures.CreateRoomData(3002, "There", "There.\n\r", Sectors.City));

        Room from = world.GetRoom(3001)!;
        Character walker = CommandFixtures.CreatePlayer(world, "Walker", from);

        GateFor(world, from, Directions.North, 3002);

        Assert.Contains("North - There", CommandFixtures.Run(world, walker, "exits"));
    }

    [Fact]
    public void Move_WalksThroughAGateWhereTheRoomHasNoExit()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "Here", "Here.\n\r", Sectors.City),
            CommandFixtures.CreateRoomData(3002, "There", "There.\n\r", Sectors.City));

        Room from = world.GetRoom(3001)!;
        Room to = world.GetRoom(3002)!;
        Character walker = CommandFixtures.CreatePlayer(world, "Walker", from);
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", from);
        Character greeter = CommandFixtures.CreatePlayer(world, "Greeter", to);

        walker.Vitals.Move = 100;
        GateFor(world, from, Directions.North, to.Vnum);

        RecordingSink sink = new();

        new Interpreter().Execute(new CommandContext(walker, world, sink, new ScriptedRandom(0)), "north");

        Assert.Same(to, walker.InRoom);

        // The departure is "$n leaves $p.", and $p asks can_see_obj, which says no to an exit
        // object to everybody, so the room reads "something" where the gate's name would go.
        // That is what the source prints; a gate costs one round of lag.
        Assert.Contains("Walker leaves something.", sink.TextFor(watcher));
        Assert.Contains("Walker has arrived.", sink.TextFor(greeter));
        Assert.Equal(1, walker.Wait);
    }

    [Fact]
    public void Move_RefusesAnObjectThatIsNotAGate()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "Here", "Here.\n\r", Sectors.City),
            CommandFixtures.CreateRoomData(3002, "There", "There.\n\r", Sectors.City));

        Room from = world.GetRoom(3001)!;
        Character walker = CommandFixtures.CreatePlayer(world, "Walker", from);

        walker.Vitals.Move = 100;

        // A plain object named for the direction answers the search but is not an exit gate.
        Place(world, from, new ObjectData
        {
            Vnum = 4000,
            Name = "north",
            ShortDescription = "a signpost",
            Description = "",
            ItemType = ItemTypes.Furniture,
            Level = 1,
            Value = [0, 0, 0, 0],
        });

        RecordingSink sink = new();

        new Interpreter().Execute(new CommandContext(walker, world, sink, new ScriptedRandom(0)), "north");

        Assert.Same(from, walker.InRoom);
        Assert.Contains("Alas, you cannot go that way.", sink.TextFor(walker));
    }

    [Fact]
    public void Look_DescribesTheChainInWhicheverRoomItHangsOver()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "Here", "Here.\n\r", Sectors.City));

        Character walker = CommandFixtures.CreatePlayer(world, "Walker", world.GetRoom(3001)!);

        world.ChainRoom = 3001;

        Assert.Contains(
            "A huge black iron chain as thick as a tree trunk",
            CommandFixtures.Run(world, walker, "look"));

        world.ChainRoom = 3101;

        Assert.DoesNotContain(
            "A huge black iron chain as thick as a tree trunk",
            CommandFixtures.Run(world, walker, "look"));
    }

    [Fact]
    public void Corpus_TheChainRoomAndBothGatePrototypesExist()
    {
        MudWorld world = CorpusWorld();

        Assert.NotNull(world.GetRoom(Entrances.ChainRoomVnum));
        Assert.NotNull(world.GetRoom(Entrances.ChainStartVnum));

        ObjectData gate = Assert.IsType<ObjectData>(world.GetObjectPrototype(Entrances.GateVnum));

        Assert.Equal(ItemTypes.Exit, gate.ItemType);
        Assert.NotNull(world.GetObjectPrototype(Entrances.ChainVnum));

        Entrances.Randomize(world, 0, new Random(1));

        Room anchor = world.GetRoom(Entrances.ChainRoomVnum)!;
        GameObject portal = Assert.Single(Items(anchor), item => item.Vnum == Entrances.GateVnum);

        // The chain only ever hangs over a castle room, and the gate points at wherever it is.
        Assert.Equal(world.ChainRoom, portal.Value[0]);
        Assert.InRange(world.ChainRoom, 3100, 3273);
        Assert.Equal(Entrances.ChainVnum, Assert.Single(Items(world.GetRoom(world.ChainRoom)!)).Vnum);
    }

    /// <summary>
    /// A world with the chain room, one castle room below it, and one ledge behind it.
    /// </summary>
    /// <returns>The world, the anchor, and the room the chain starts over.</returns>
    private static (MudWorld World, Room Anchor, Room Castle) ChainWorld()
    {
        MudWorld world = GatedWorld(
            CommandFixtures.CreateRoomData(3101, "A Narrow Ledge", "A ledge.\n\r", Sectors.City),
            CommandFixtures.CreateRoomData(3102, "A Wider Ledge", "A ledge.\n\r", Sectors.City),
            CommandFixtures.CreateRoomData(Entrances.ChainStartVnum, "Road Crossing", "A cross.\n\r", Sectors.City),
            CommandFixtures.CreateRoomData(Entrances.ChainRoomVnum, "On the Huge Chain", "A chain.\n\r", Sectors.City));

        Room castle = world.GetRoom(Entrances.ChainStartVnum)!;

        CommandFixtures.Link(castle, Directions.North, world.GetRoom(3101)!);
        CommandFixtures.Link(world.GetRoom(3101)!, Directions.North, world.GetRoom(3102)!);

        return (world, world.GetRoom(Entrances.ChainRoomVnum)!, castle);
    }

    private static MudWorld GatedWorld(params RoomData[] rooms)
    {
        MudWorld world = new();
        Area area = new(new AreaHeader
        {
            FileName = "gates.are",
            Name = "Gates",
            MinVnum = 3000,
            MaxVnum = 7999,
        })
        {
            Rooms = [.. rooms],
            Objects =
            [
                new ObjectData
                {
                    Vnum = Entrances.GateVnum,
                    Name = "exit",
                    ShortDescription = "exit",
                    Description = "",
                    ItemType = ItemTypes.Exit,
                    Level = 1,
                    Value = [0, 0, 0, 0],
                },
                new ObjectData
                {
                    Vnum = Entrances.ChainVnum,
                    Name = "exit chain up",
                    ShortDescription = "the chain",
                    Description = "The chain disappears in the clouds.\n\r",
                    ItemType = ItemTypes.Exit,
                    Level = 1,
                    Value = [0, 0, 0, 0],
                },
            ],
        };

        world.AddArea(area);
        return world;
    }

    private static void GateFor(MudWorld world, Room room, int door, int destination) =>
        PlaceGate(world, room, door, destination, "exit " + Directions.Name(door));

    private static GameObject PlaceGate(MudWorld world, Room room, int door, int destination, string keywords) =>
        Place(world, room, new ObjectData
        {
            Vnum = Entrances.GateVnum,
            Name = keywords,
            ShortDescription = Directions.Name(door),
            Description = "",
            ItemType = ItemTypes.Exit,
            Level = 1,
            Value = [destination, 0, 0, 0],
        });

    private static GameObject Place(MudWorld world, Room room, ObjectData prototype)
    {
        GameObject item = new(prototype);

        world.AddGameObject(item);
        item.MoveToRoom(room);

        return item;
    }

    /// <summary>Walks a room's object list, which is a linked list rather than a collection.</summary>
    /// <param name="room">Room to read.</param>
    /// <returns>The occupants, newest first.</returns>
    private static IEnumerable<GameObject> Items(Room room)
    {
        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            yield return item;
        }
    }

    private static MudWorld CorpusWorld()
    {
        MudWorld world = WorldAssembler.Assemble(AreaCorpusLoader.LoadDirectory(CorpusAreaDirectory()));
        Random random = new(1);

        foreach (Area area in world.Areas)
        {
            AreaReset.ResetArea(world, area, random);
        }

        return world;
    }

    private static string CorpusAreaDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "rot14-src", "area");

            if (File.Exists(Path.Combine(candidate, "area.lst")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("rot14-src/area/area.lst was not found.");
    }

    /// <summary>A generator that answers each draw from a queue, then repeats the last value.</summary>
    private sealed class QueueRandom(params int[] values) : Random, RotMud.Core.Dice.INumberSource, RotMud.Core.Dice.IPercentSource, RotMud.Core.Dice.IScriptedRandom
    {
        private readonly Queue<int> _values = new(values);
        private int _last;

        public int NumberMm() => Take();

        public int Percent() => 1 + (Take() % 100);

        public int Range(int from, int to) => to <= from ? from : from + (Take() % (to - from + 1));

        public int Bits(int width) => Take() & ((1 << width) - 1);

        public override int Next(int maxValue) => maxValue <= 0 ? 0 : Take() % maxValue;

        public override int Next(int minValue, int maxValue) =>
            maxValue <= minValue ? minValue : minValue + (Take() % (maxValue - minValue));

        private int Take()
        {
            if (_values.Count > 0)
            {
                _last = _values.Dequeue();
                return _last;
            }

            return 0;
        }
    }
}
