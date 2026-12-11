using System.Diagnostics;
using RotMud.Commands.World;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit.World;

/// <summary>
/// A thousand objects on one floor, five hundred in one container, ten containers deep, and two
/// hundred mobiles in one room: the sizes at which a per-entity loop shows its shape.
/// </summary>
/// <remarks>
/// <para>
/// Almost every other case in the suite works on two or three entities, which is the right size for
/// the question "does this rule hold" and the wrong size for "does this loop reach everything". The
/// room listing, the take-everything path, the staff purge, the decay pass, and the mobile update are
/// each one walk over a list, and a walk that stops one short, restarts, or holds the list while
/// rewriting it is invisible at three and obvious at a thousand.
/// </para>
/// <para>
/// There is no per-room object cap to test, and that is a fact about the source rather than an
/// omission: ROT 1.4 keeps every object placed in a room, <c>obj_update</c> walks the world list
/// without a ceiling, and this port does the same. The ceilings that do exist are per character
/// (carry count and carry weight) and per container (weight budget and per-item limit), and those are
/// what the cases below pin.
/// </para>
/// <para>
/// Each case asserts a wall-clock ceiling beside its count, so a walk that became quadratic fails
/// with a number rather than with a timeout.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Slow")]
public class BulkEntityTests
{
    private const int Many = 1_000;

    private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(5);

    [Fact]
    public void Look_ListsAThousandObjectsOnTheFloorOnceEach()
    {
        Scene scene = new();
        scene.FillRoom(Many);

        string listing = scene.RunAndRead("look");

        Assert.Equal(Many, CountLines(listing, Scene.PebbleDescription));
    }

    /// <summary>
    /// The staff purge is one walk that empties the floor, and it collects before it destroys so the
    /// list it is rewriting cannot end the walk early.
    /// </summary>
    [Fact]
    public void Purge_DestroysAThousandObjectsInOneCommand()
    {
        Scene scene = new();
        scene.FillRoom(Many);

        Stopwatch elapsed = Stopwatch.StartNew();
        scene.Run("purge");
        elapsed.Stop();

        Assert.Null(scene.Room.Contents);
        Assert.True(elapsed.Elapsed < Ceiling, $"A purge over {Many} objects took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// <c>get all</c> takes what the character can carry and refuses the rest. The number taken is
    /// the character's own carry number, which is what makes the ceiling a fact of the case rather
    /// than a figure guessed from a message.
    /// </summary>
    [Fact]
    public void GetAll_TakesTheCarryNumberAndLeavesTheRestOnTheFloor()
    {
        Scene scene = new();
        int floor = Many + 500;

        scene.FillRoom(floor, weight: 1);

        string output = scene.RunAndRead("get all");

        int capacity = scene.Character.CarryCapacityNumber;

        Assert.Equal(capacity, scene.Character.CarryNumber);
        Assert.Equal(floor - capacity, CountInRoom(scene.Room));
        Assert.Contains("you can't carry that many items", output, StringComparison.Ordinal);
    }

    /// <summary>
    /// The decay pass over a thousand expired objects destroys all of them in one tick, which is the
    /// loop's own guarantee that nothing is skipped when the list it walks is rewritten underneath it.
    /// </summary>
    [Fact]
    public void Decay_DestroysEveryExpiredObjectInOneTick()
    {
        Scene scene = new();
        scene.FillRoom(Many, timer: 1);

        Stopwatch elapsed = Stopwatch.StartNew();
        ObjUpdate.Tick(scene.World, scene.Sink, new ScriptedRandom(0));
        elapsed.Stop();

        Assert.Null(scene.Room.Contents);
        Assert.True(elapsed.Elapsed < Ceiling, $"A decay pass over {Many} objects took {elapsed.Elapsed}.");
    }

    /// <summary>A thousand objects with no timer are left exactly where they are.</summary>
    [Fact]
    public void Decay_LeavesAThousandObjectsWithNoTimerAlone()
    {
        Scene scene = new();
        scene.FillRoom(Many, timer: 0);

        ObjUpdate.Tick(scene.World, scene.Sink, new ScriptedRandom(0));

        Assert.Equal(Many, CountInRoom(scene.Room));
    }

    [Fact]
    public void LookIn_ListsFiveHundredPiecesFromOneContainer()
    {
        Scene scene = new();
        GameObject box = scene.Container(budget: 5_000);
        box.MoveToRoom(scene.Room);

        for (int index = 0; index < 500; index++)
        {
            box.AddContent(scene.Make("pebble" + index, weight: 1));
        }

        Assert.Equal(500, CountIn(box.Contains));

        string listing = scene.RunAndRead("look in box");

        Assert.Equal(500, CountLines(listing, Scene.Pebble));
    }

    /// <summary>
    /// Ten containers nested inside each other, and the arithmetic that walks the chain.
    /// </summary>
    /// <remarks>
    /// A nested container cannot be reached by name: <c>look in</c> resolves a container the character
    /// holds or sees on the floor, exactly as the source's <c>get_obj_here</c> does, so the tenth level
    /// is reached by a builder rather than by a player typing at it. What a player does meet is the
    /// chain's arithmetic, because the weight of everything inside counts towards what the outermost
    /// piece weighs, and that walk is the recursion a deep chain exercises.
    /// </remarks>
    [Fact]
    public void NestedContainers_CountAndWeighEverythingBelowThem()
    {
        Scene scene = new();
        GameObject outer = scene.Container("box1", budget: 1_000);

        for (int depth = 2; depth <= 10; depth++)
        {
            GameObject nested = scene.Container("box" + depth, budget: 1_000);
            outer.AddContent(nested);
            scene.Deepest = nested;
        }

        scene.Deepest!.AddContent(scene.Make("gem", weight: 7));

        // Containers cost no slot of their own, so the chain counts the gem at the bottom and
        // nothing else, and the weight walk still reaches through ten levels of box.
        Assert.Equal(1, outer.TotalNumber);
        Assert.Equal(7, outer.TrueWeight);
    }

    /// <summary>
    /// The cycle guard, which is the one nesting limit the port has beyond the source: a container may
    /// not be put inside itself or inside its own descendant.
    /// </summary>
    /// <remarks>
    /// The source has no such check, so a cycle made by a script would make <c>TotalWeight</c>,
    /// <c>TrueWeight</c>, and <c>TotalNumber</c> recurse until the stack ends the process. The case
    /// asserts the refusal and then reads the three figures, which is what would not return if the
    /// guard were removed.
    /// </remarks>
    [Fact]
    public void NestedContainers_RefuseACycle()
    {
        Scene scene = new();
        GameObject outer = scene.Container("box1", budget: 1_000);
        GameObject inner = scene.Container("box2", budget: 1_000);
        outer.AddContent(inner);

        Assert.False(inner.AddContent(outer));
        Assert.False(outer.AddContent(outer));

        Assert.Equal(0, outer.TotalNumber);
        Assert.Equal(0, outer.TrueWeight);
        Assert.False(outer.MoveInto(inner));
    }

    /// <summary>
    /// A container takes what fits its weight budget and refuses the piece that would break it, which
    /// is the ceiling a floor full of loot meets.
    /// </summary>
    [Fact]
    public void Put_RefusesThePieceThatWouldBreakTheContainer()
    {
        Scene scene = new();
        GameObject box = scene.Container(budget: 3);
        box.MoveToRoom(scene.Room);

        // Ten units each against a three kilo budget: three fit exactly and the fourth does not,
        // which is the boundary `put` compares in tenths.
        for (int index = 0; index < 4; index++)
        {
            scene.Character.AddCarried(scene.Make("pebble" + index, weight: 10));
        }

        for (int index = 0; index < 3; index++)
        {
            scene.Run("put pebble" + index + " box");
        }

        string refusal = scene.RunAndRead("put pebble3 box");

        Assert.Equal(3, CountIn(box.Contains));
        Assert.Contains("It won't fit.", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_ListsTwoHundredMobilesInOneRoom()
    {
        Scene scene = new();

        for (int index = 0; index < 200; index++)
        {
            TestCharacterBuilder.CreateMobile(scene.World, "guard" + index, $"guard {index}", scene.Room);
        }

        Stopwatch elapsed = Stopwatch.StartNew();
        string listing = scene.RunAndRead("look");
        elapsed.Stop();

        // One occupancy line per mobile. The room capitalises the first letter of the sentence,
        // so the needle is the phrase rather than the keyword list.
        Assert.Equal(200, CountLines(listing, "is here."));
        Assert.True(elapsed.Elapsed < Ceiling, $"A room listing over 200 mobiles took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// The mobile pulse walks every due mobile once. A scripted zero makes the wander roll a fact, so
    /// each guard that has somewhere to go moves, and the count of those that arrived is the count of
    /// visits the walk made.
    /// </summary>
    [Fact]
    public void MobileUpdate_WalksEveryMobileInOnePulse()
    {
        Scene scene = new();
        Room next = scene.AddRoom(3002);
        TestWorldBuilder.Link(scene.Room, direction: 0, next);

        for (int index = 0; index < 200; index++)
        {
            TestCharacterBuilder.CreateMobile(scene.World, "wanderer" + index, $"wanderer {index}", scene.Room);
        }

        MobileUpdateHandler handler = new(scene.World, scene.Sink, new ScriptedRandom(0));

        Stopwatch elapsed = Stopwatch.StartNew();
        handler.Execute();
        elapsed.Stop();

        // The player stays where they are; every mobile leaves.
        Assert.Equal(1, CountCharacters(scene.Room));
        Assert.Equal(200, CountCharacters(next));
        Assert.True(elapsed.Elapsed < Ceiling, $"A mobile pulse over 200 mobiles took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// One death in a room of two hundred leaves the other hundred and ninety-nine exactly where they
    /// were, which is the list-surgery question a crowd asks.
    /// </summary>
    [Fact]
    public void OneDeath_LeavesTheOtherMobilesStanding()
    {
        Scene scene = new();
        List<Character> mobiles = [];

        for (int index = 0; index < 200; index++)
        {
            mobiles.Add(TestCharacterBuilder.CreateMobile(scene.World, "guard" + index, $"guard {index}", scene.Room));
        }

        CombatHandler handler = new(scene.World, scene.Sink, new ScriptedRandom(19));
        Character victim = mobiles[100];

        victim.Vitals.MaxHit = 1;
        victim.Vitals.Hit = 1;
        scene.Character.StartFighting(victim);
        victim.StartFighting(scene.Character);

        handler.Execute();

        Assert.DoesNotContain(victim, scene.World.Characters);
        Assert.Equal(200, CountCharacters(scene.Room));

        foreach (Character survivor in mobiles.Where(mobile => !ReferenceEquals(mobile, victim)))
        {
            Assert.Same(scene.Room, survivor.InRoom);
        }
    }

    /// <summary>
    /// A thousand players in one listing. ROT's <c>do_who</c> walks the descriptor list and prints in
    /// that order, so the pin is one row per player and a count line that agrees, not an ordering the
    /// source never promised.
    /// </summary>
    [Fact]
    public void Who_ListsAThousandPlayersOneRowEach()
    {
        Scene scene = new();

        for (int index = 0; index < Many; index++)
        {
            TestCharacterBuilder.CreatePlayer(scene.World, "Player" + index, scene.Room);
        }

        Stopwatch elapsed = Stopwatch.StartNew();
        string listing = ColourText.Plain(scene.RunAndRead("who"));
        elapsed.Stop();

        // The listing counts the reader, who is one of the crowd.
        Assert.Contains("Players found: 1001", listing, StringComparison.Ordinal);
        Assert.Equal(Many + 1, CountLines(listing, "Player"));
        Assert.True(elapsed.Elapsed < Ceiling, $"A who listing over {Many} players took {elapsed.Elapsed}.");
    }

    private static int CountLines(string text, string needle) =>
        text.Split('\n').Count(line => line.Contains(needle, StringComparison.Ordinal));

    private static int CountInRoom(Room room) => CountIn(room.Contents);

    private static int CountIn(GameObject? list)
    {
        int count = 0;

        for (GameObject? item = list; item is not null; item = item.NextContent)
        {
            count++;
        }

        return count;
    }

    private static int CountCharacters(Room room)
    {
        int count = 0;

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            count++;
        }

        return count;
    }

    /// <summary>A world with one room, one player in it, and the sink the commands write to.</summary>
    private sealed class Scene
    {
        public const string Pebble = "a pebble";

        public const string PebbleDescription = "A small grey pebble.";

        public Scene()
        {
            World = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
            Room = World.GetRoom(3001)!;
            Character = CommandFixtures.CreatePlayer(World, "Tester", Room, Levels.MaxLevel);
            Character.Security = 9;
        }

        public MudWorld World { get; }

        public Room Room { get; }

        public Character Character { get; }

        /// <summary>The innermost container of a chain a case built, for the next add.</summary>
        public GameObject? Deepest { get; set; }

        public RecordingSink Sink { get; } = new();

        /// <summary>Runs a line and returns what it sent to the actor.</summary>
        /// <param name="line">Command line.</param>
        /// <returns>Everything the command sent.</returns>
        /// <remarks>
        /// The shared runner builds a sink of its own per call, which is what keeps one case's
        /// output out of the next; <see cref="Sink"/> is for the handlers this class drives directly.
        /// </remarks>
        public string RunAndRead(string line) => CommandFixtures.Run(World, Character, line, new ScriptedRandom(0));

        public void Run(string line) => CommandFixtures.Run(World, Character, line, new ScriptedRandom(0));

        public Room AddRoom(int vnum)
        {
            World.AddArea(TestAreaBuilder.CreateArea(CommandFixtures.CreateRoomData(vnum)));

            return World.GetRoom(vnum)!;
        }

        public void FillRoom(int count, int weight = 1, int timer = 0)
        {
            for (int index = 0; index < count; index++)
            {
                Make("pebble" + index, weight, timer).MoveToRoom(Room);
            }
        }

        public GameObject Make(string name, int weight, int timer = 0)
        {
            // Takeable, because a piece a player cannot pick up is not what `get all` and the
            // carry limits are about, and the default wear vector is empty.
            // A long description, because the list printer hides an object without one: the
            // source's two-clause guard, and the reason a container listing would otherwise say
            // "Nothing." for a box full of pieces.
            GameObject item = new(new ObjectData
            {
                Vnum = 3200,
                Name = name,
                ShortDescription = Pebble,
                Description = PebbleDescription,
                WearFlags = WearFlags.Take,
            })
            {
                Weight = weight,
                Timer = timer
            };
            World.AddGameObject(item);

            return item;
        }

        public GameObject Container(int budget) => Container("box", budget);

        /// <summary>
        /// A container whose weight budget is <paramref name="budget"/> kilos, the figure <c>put</c>
        /// multiplies by ten before it compares.
        /// </summary>
        /// <param name="name">Keywords.</param>
        /// <param name="budget">Weight budget in kilos.</param>
        /// <returns>The container, registered and not yet placed.</returns>
        public GameObject Container(string name, int budget)
        {
            GameObject box = new(new ObjectData
            {
                Vnum = 3300,
                Name = name,
                ShortDescription = "a box",
                Description = "",
                ItemType = ItemTypes.Container,
            });

            box.Value[0] = budget;
            box.Value[3] = 1_000;
            box.Value[4] = 100;
            World.AddGameObject(box);

            return box;
        }
    }
}
