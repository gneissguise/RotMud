using System.Diagnostics;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.TestKit;

namespace RotMud.Tests.Unit.Verbs;

/// <summary>
/// The direction matrix: the six slots, the word that reaches each of them, and the reserved six
/// behind them.
/// </summary>
/// <remarks>
/// <para>
/// <c>MovementCommandTests</c> walks north, which is enough for everything a move does once the
/// direction is decided: the announcements, the cost, the sectors, the doors. What it cannot see is
/// the table itself. A row wired to the wrong slot is invisible when every case walks the same
/// direction, and the exit array is twelve wide with six of those slots reserved for the
/// evil-aligned copy <c>move_char</c> prefers, which nothing else in the suite pins.
/// </para>
/// <para>
/// Each direction therefore gets a room whose only exit is the slot it should read, so a swapped
/// mapping fails rather than quietly arriving somewhere. The stampede is the other half of a matrix:
/// a hundred characters through one door in one pulse, asserting that every one arrives exactly once,
/// which is the question a room list answers when it is rewritten a hundred times.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Slow")]
public class MovementMatrixTests
{
    private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(5);

    private static readonly string[] DirectionWords = ["north", "east", "south", "west", "up", "down"];

    /// <summary>The six directions with the word a player types and the slot it should read.</summary>
    public static TheoryData<string, int> DirectionRows { get; } = new()
    {
        { "north", RotMud.Core.Domain.Directions.North },
        { "east", RotMud.Core.Domain.Directions.East },
        { "south", RotMud.Core.Domain.Directions.South },
        { "west", RotMud.Core.Domain.Directions.West },
        { "up", RotMud.Core.Domain.Directions.Up },
        { "down", RotMud.Core.Domain.Directions.Down },
    };

    /// <summary>The abbreviation of each direction, which the command table's prefix match resolves.</summary>
    public static TheoryData<string, int> Abbreviations { get; } = new()
    {
        { "n", 0 },
        { "e", 1 },
        { "s", 2 },
        { "w", 3 },
        { "u", 4 },
        { "d", 5 },
        { "nor", 0 },
        { "dow", 5 },
    };

    /// <summary>
    /// Walking each direction reads its own slot. The room has one exit, in that slot, so a row wired
    /// to a neighbouring slot has nowhere to go and fails here.
    /// </summary>
    /// <param name="word">Direction as typed.</param>
    /// <param name="slot">Slot the row should read.</param>
    [Theory]
    [MemberData(nameof(DirectionRows))]
    public void EachDirectionReadsItsOwnSlot(string word, int slot)
    {
        Scene scene = new();
        Room destination = scene.Room(3100 + slot);

        TestWorldBuilder.Link(scene.Origin, slot, destination);

        scene.Run(word);

        Assert.Same(destination, scene.Actor.InRoom);
    }

    /// <summary>
    /// A direction with no exit in its own slot is refused even when every other slot is full, which
    /// is what makes the case above a statement about the mapping rather than about the room.
    /// </summary>
    /// <param name="word">Direction as typed.</param>
    /// <param name="slot">Slot that holds no exit.</param>
    [Theory]
    [MemberData(nameof(DirectionRows))]
    public void ADirectionWithNoExitInItsSlotIsRefused(string word, int slot)
    {
        Scene scene = new();

        foreach (int other in Enumerable.Range(0, 6).Where(candidate => candidate != slot))
        {
            TestWorldBuilder.Link(scene.Origin, other, scene.Room(3200 + other));
        }

        scene.Run(word);

        Assert.Same(scene.Origin, scene.Actor.InRoom);
        Assert.Contains("Alas, you cannot go that way.", scene.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// The abbreviation a player actually types resolves to the same slot, through the command
    /// table's prefix match rather than through anything the movement code does.
    /// </summary>
    /// <param name="typed">Abbreviation.</param>
    /// <param name="slot">Slot it must read.</param>
    [Theory]
    [MemberData(nameof(Abbreviations))]
    public void AnAbbreviationReadsTheSameSlot(string typed, int slot)
    {
        Scene scene = new();
        Room destination = scene.Room(3100 + slot);

        TestWorldBuilder.Link(scene.Origin, slot, destination);

        scene.Run(typed);

        Assert.Same(destination, scene.Actor.InRoom);
    }

    /// <summary>
    /// The reserved half of the twelve-slot array repeats the six names, which is what lets the
    /// underground copy of an exit be named by the direction a player typed.
    /// </summary>
    [Fact]
    public void TheReservedSlotsRepeatTheSixDirectionNames()
    {
        for (int door = 0; door < 6; door++)
        {
            Assert.Equal(Directions.Name(door), Directions.Name(door + 6));
            Assert.Equal(Directions.Reverse(door), Directions.Reverse(door + 6));
            Assert.Equal(DirectionWords[door], Directions.Name(door));
        }

        Assert.Equal(Directions.South, Directions.Reverse(Directions.North));
        Assert.Equal(Directions.Up, Directions.Reverse(Directions.Down));
        Assert.Equal(-1, Directions.Reverse(12));
    }

    /// <summary>
    /// An evil character takes the underground copy when the room has one, which is
    /// <c>move_char</c>'s <c>alignment &lt; 0 &amp;&amp; door &lt; 6</c> branch. The two slots lead to
    /// different rooms, so the case cannot pass by accident.
    /// </summary>
    [Fact]
    public void AnEvilCharacterTakesTheUndergroundExitWhenThereIsOne()
    {
        Scene scene = new();
        Room surface = scene.Room(3300);
        Room underground = scene.Room(3301);

        TestWorldBuilder.Link(scene.Origin, Directions.East, surface);
        TestWorldBuilder.Link(scene.Origin, Directions.East + 6, underground);

        scene.Actor.Alignment = -100;
        scene.Run("east");

        Assert.Same(underground, scene.Actor.InRoom);
    }

    [Fact]
    public void AGoodCharacterIgnoresTheUndergroundExit()
    {
        Scene scene = new();
        Room surface = scene.Room(3300);
        Room underground = scene.Room(3301);

        TestWorldBuilder.Link(scene.Origin, Directions.East, surface);
        TestWorldBuilder.Link(scene.Origin, Directions.East + 6, underground);

        scene.Actor.Alignment = 100;
        scene.Run("east");

        Assert.Same(surface, scene.Actor.InRoom);
    }

    /// <summary>
    /// With only the underground copy present, an evil character walks it and a good one is refused,
    /// which is the same branch read from the other side.
    /// </summary>
    [Fact]
    public void TheUndergroundExitAloneIsWalkableOnlyForTheEvil()
    {
        Scene scene = new();
        Room underground = scene.Room(3301);

        TestWorldBuilder.Link(scene.Origin, Directions.East + 6, underground);

        scene.Run("east");
        Assert.Same(scene.Origin, scene.Actor.InRoom);

        scene.Actor.Alignment = -100;
        scene.Run("east");
        Assert.Same(underground, scene.Actor.InRoom);
    }

    /// <summary>
    /// Every direction row is gated at standing, so a resting character is refused before the exit is
    /// read and the refusal is the interpreter's own position line.
    /// </summary>
    [Fact]
    public void ARestingCharacterCannotWalkAnyDirection()
    {
        Scene scene = new();
        Room destination = scene.Room(3100);

        TestWorldBuilder.Link(scene.Origin, Directions.North, destination);

        scene.Actor.Position = Positions.Resting;
        scene.Run("north");

        Assert.Same(scene.Origin, scene.Actor.InRoom);
        Assert.Contains("Nah... You feel too relaxed...", scene.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// Water a character can swim in needs nothing, and only the no-swim sector asks for a boat. The
    /// distinction is the source's two sector constants, so a case that only covered the refusal
    /// would leave the walkable sector untested.
    /// </summary>
    [Fact]
    public void WaterThatCanBeSwumNeedsNothingAndWaterThatCannotNeedsABoat()
    {
        Scene scene = new();
        Room lake = scene.Room(3400);
        Room river = scene.Room(3401);

        TestWorldBuilder.Link(scene.Origin, Directions.North, lake);
        TestWorldBuilder.Link(scene.Origin, Directions.South, river);

        scene.Run("north");

        Assert.Same(lake, scene.Actor.InRoom);

        // Back to the origin, then into the river, which is the sector that asks for a boat.
        TestWorldBuilder.Link(lake, Directions.South, scene.Origin);
        scene.Run("south");
        scene.Run("south");

        Assert.Same(scene.Origin, scene.Actor.InRoom);
        Assert.Contains("You need a boat to go there.", scene.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// A hundred characters through one door in one pulse: every one arrives, none is duplicated,
    /// and the room they left holds nobody.
    /// </summary>
    /// <remarks>
    /// A move unlinks from one list and links into another, so a hundred in a row is the exercise a
    /// room list's surgery gets. The count walks the list rather than reading a length, because a
    /// duplicate is exactly what a broken unlink leaves behind.
    /// </remarks>
    [Fact]
    public void AHundredCharactersWalkThroughOneDoorOnce()
    {
        Scene scene = new();
        Room destination = scene.Room(3100);

        TestWorldBuilder.Link(scene.Origin, Directions.South, destination);

        List<Character> crowd = [];

        for (int index = 0; index < 100; index++)
        {
            crowd.Add(index == 0
                ? scene.Actor
                : CommandFixtures.CreatePlayer(scene.World, "Walker" + index, scene.Origin));
        }

        Stopwatch elapsed = Stopwatch.StartNew();

        foreach (Character walker in crowd)
        {
            scene.RunAs(walker, "south");
        }

        elapsed.Stop();

        Assert.Null(scene.Origin.People);
        Assert.Equal(100, CountPeople(destination));

        HashSet<Character> seen = [];

        for (Character? person = destination.People; person is not null; person = person.NextInRoom)
        {
            Assert.True(seen.Add(person), $"{person.Name} is in the room twice.");
            Assert.Same(destination, person.InRoom);
        }

        Assert.Equal(100, seen.Count);
        Assert.True(elapsed.Elapsed < Ceiling, $"A hundred moves through one door took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// The <c>exits</c> listing names all six directions it has, in slot order, which is the other
    /// reader of the same array.
    /// </summary>
    [Fact]
    public void Exits_NamesEveryDirectionInSlotOrder()
    {
        Scene scene = new();

        for (int door = 0; door < 6; door++)
        {
            TestWorldBuilder.Link(scene.Origin, door, scene.Room(3500 + door));
        }

        scene.Run("exits");

        string listing = scene.Output;
        int previous = -1;

        foreach (string name in new[] { "North", "East", "South", "West", "Up", "Down" })
        {
            int at = listing.IndexOf(name, StringComparison.Ordinal);

            Assert.True(at > previous, $"The exits listing has '{name}' missing or out of order: {listing}");
            previous = at;
        }
    }

    /// <summary>
    /// The prompt's <c>%e</c> token reads the same six slots as <c>exits</c>, so a matrix room shows
    /// every direction once in brackets.
    /// </summary>
    [Fact]
    public void ThePromptExitTokenNamesTheSameSixSlots()
    {
        Scene scene = new();

        for (int door = 0; door < 6; door++)
        {
            TestWorldBuilder.Link(scene.Origin, door, scene.Room(3500 + door));
        }

        scene.Run("exits auto");

        Assert.Contains("[Exits: north east south west up down]", scene.Output, StringComparison.Ordinal);
    }

    private static int CountPeople(Room room)
    {
        int count = 0;

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            count++;
        }

        return count;
    }

    /// <summary>
    /// A world holding the origin and one room per slot the cases reach through, so a case only has
    /// to wire the exit it is about.
    /// </summary>
    private sealed class Scene
    {
        private static readonly int[] Catalogue =
        [
            3100, 3101, 3102, 3103, 3104, 3105,
            3200, 3201, 3202, 3203, 3204, 3205,
            3300, 3301,
            3400, 3401,
            3500, 3501, 3502, 3503, 3504, 3505,
        ];

        public Scene()
        {
            List<RoomData> rooms = [CommandFixtures.CreateRoomData(3001)];

            foreach (int vnum in Catalogue)
            {
                // The two river rooms are the only ones with a sector that gates a move.
                int sector = vnum switch
                {
                    3400 => Sectors.WaterSwim,
                    3401 => Sectors.WaterNoSwim,
                    _ => Sectors.Inside,
                };

                rooms.Add(CommandFixtures.CreateRoomData(vnum, "Room " + vnum, "A room.\n\r", sector));
            }

            World = CommandFixtures.CreateWorld([.. rooms]);
            Origin = World.GetRoom(3001)!;
            Actor = CommandFixtures.CreatePlayer(World, "Tester", Origin);

            Actor.Race = RaceTable.Lookup("human")!.Index;
            Actor.Class = 3;
            Actor.PermStats = [13, 13, 13, 13, 13];
            Actor.Vitals.Move = 1_000;
        }

        public MudWorld World { get; }

        public Room Origin { get; }

        public Character Actor { get; }

        public RecordingSink Sink { get; } = new();

        public string Output => ColourText.Plain(Sink.TextFor(Actor));

        public void Run(string line) => RunAs(Actor, line);

        public void RunAs(Character actor, string line)
        {
            CommandContext context = new(actor, World, Sink, new ScriptedRandom(0));

            new Interpreter().Execute(context, line);
        }

        public Room Room(int vnum) => World.GetRoom(vnum)!;
    }
}
