using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.TestKit;

namespace RotMud.Tests.Unit.Verbs;

/// <summary>
/// The <c>count.name</c> form a player types when a list holds several things that answer to one
/// keyword: <c>get 3.elven</c> for the third piece in a pile of five.
/// </summary>
/// <remarks>
/// <para>
/// The form is the <c>number_argument</c> port from <c>interp.c:750</c>, and it is the one part of
/// target matching that is positional rather than by keyword. Six verbs share it through
/// <see cref="ObjectSearch"/>, and each of them walks a different list: the floor, the inventory, the
/// worn pieces only, or a container's contents. A count that works on the floor and not in the worn
/// list is the sort of thing only a case at the third match finds, because at two matches the two
/// pieces look interchangeable.
/// </para>
/// <para>
/// Every case here uses the same five pieces, so the third match is a piece in the middle rather than
/// the end: a search that returned the first match whatever the count would fail, and so would one
/// that counted the wrong list.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CountedMatchTests
{
    /// <summary>The keyword the five pieces all answer to, and what one is called.</summary>
    private const string Keyword = "elven";

    /// <summary>The pieces by their short descriptions, in the order the room list reads them.</summary>
    private static readonly string[] Pieces =
        ["an elven helm", "an elven shield", "an elven cuirass", "elven gauntlets", "an elven sword"];

    [Fact]
    public void Get_ThreeElvenTakesTheThirdPieceOnTheFloor()
    {
        Scene scene = new();
        List<GameObject> floor = scene.FillRoom();

        scene.Run("get 3.elven");

        // The room list is built at the head, so the fifth piece entered is the first read. The
        // third in that order is the cuirass as the player sees it.
        Assert.Same(scene.Actor, floor[2].CarriedBy);
        Assert.Equal(4, CountOnFloor(scene));
        Assert.Contains("You get " + Pieces[2] + ".", ColourText.Plain(scene.Output), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_TheLastElvenTakesTheFifthPiece()
    {
        Scene scene = new();
        List<GameObject> floor = scene.FillRoom();

        scene.Run("get 5.elven");

        Assert.Same(scene.Actor, floor[4].CarriedBy);
        Assert.Equal(4, CountOnFloor(scene));
    }

    /// <summary>
    /// Past the end there is nothing to take, and the refusal repeats what the player typed rather
    /// than the keyword alone, which is what tells them the count was the problem.
    /// </summary>
    [Fact]
    public void Get_SixElvenOutOfFiveRefusesAndSaysWhatWasAsked()
    {
        Scene scene = new();
        scene.FillRoom();

        scene.Run("get 6.elven");

        Assert.Equal(5, CountOnFloor(scene));
        Assert.Contains("I see no 6.elven here.", scene.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// A count of zero never matches. The C's <c>atoi</c> gives zero for an empty prefix, and the
    /// running count starts at one, so <c>0.elven</c> asks for an occurrence that cannot exist.
    /// </summary>
    [Fact]
    public void Get_ZeroElvenRefuses()
    {
        Scene scene = new();
        scene.FillRoom();

        scene.Run("get 0.elven");

        Assert.Equal(5, CountOnFloor(scene));
        Assert.Contains("I see no 0.elven here.", scene.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// A prefix that is not a number parses as zero, so it refuses rather than falling back to the
    /// first match: <c>x.elven</c> is not a request for the first elven piece.
    /// </summary>
    [Fact]
    public void Get_ANonNumberPrefixRefuses()
    {
        Scene scene = new();
        scene.FillRoom();

        scene.Run("get x.elven");

        Assert.Equal(5, CountOnFloor(scene));
        Assert.Contains("I see no x.elven here.", scene.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// Only the first period splits the argument, so everything after it is the name. A keyword list
    /// that itself holds a period is addressed with the number in front of it.
    /// </summary>
    [Fact]
    public void Get_OnlyTheFirstPeriodSplitsTheArgument()
    {
        Scene scene = new();
        GameObject dotted = scene.Spawn("horn brass", "a brass horn");
        scene.Spawn("horn iron", "an iron horn");
        dotted.MoveToRoom(scene.Room);

        // Two periods: the count is the leading digit and the name is "brass.horn", which matches
        // nothing, because a keyword list is space-delimited and this name holds a period.
        scene.Run("get 1.brass.horn");

        Assert.Contains("I see no 1.brass.horn here.", scene.Output, StringComparison.Ordinal);
        Assert.Equal(1, CountOnFloor(scene));
    }

    [Fact]
    public void Drop_ThreeElvenDropsTheThirdCarriedPiece()
    {
        Scene scene = new();
        List<GameObject> carried = scene.FillInventory();

        scene.Run("drop 3.elven");

        Assert.Same(scene.Room, carried[2].InRoom);
        Assert.Equal(2, scene.Actor.CarryNumber - 2);
    }

    /// <summary>
    /// <c>wear</c> numbers the pieces that are not already worn, because a worn piece cannot be worn
    /// again: with the first and second elven pieces on, <c>wear 1.elven</c> is the third piece of the
    /// whole set.
    /// </summary>
    [Fact]
    public void Wear_NumbersOnlyThePiecesNotAlreadyWorn()
    {
        Scene scene = new();
        List<GameObject> carried = scene.FillInventory();

        // Two of the five are on already, so the first piece `wear` can reach is the third.
        scene.Actor.SetWearLoc(carried[0], WearSlots.Head);
        scene.Actor.SetWearLoc(carried[1], WearSlots.About);

        scene.Run("wear 1.elven");

        Assert.Equal(WearSlots.Body, carried[2].WearLoc);
        Assert.Equal(WearSlots.None, carried[3].WearLoc);
        Assert.Equal(WearSlots.None, carried[4].WearLoc);
    }

    /// <summary>
    /// <c>remove</c> numbers the worn pieces only, so a set with two pieces on has a second one to
    /// remove even though the inventory holds five.
    /// </summary>
    [Fact]
    public void Remove_NumbersOnlyTheWornPieces()
    {
        Scene scene = new();
        List<GameObject> carried = scene.FillInventory();

        scene.Actor.SetWearLoc(carried[0], WearSlots.Head);
        scene.Actor.SetWearLoc(carried[2], WearSlots.Body);

        scene.Run("remove 2.elven");

        Assert.Equal(WearSlots.Head, carried[0].WearLoc);
        Assert.Equal(WearSlots.None, carried[2].WearLoc);
    }

    [Fact]
    public void Get_ThreeElvenFromAContainerTakesTheThirdPieceInside()
    {
        Scene scene = new();
        GameObject bag = scene.Bag();
        List<GameObject> inside = scene.FillContainer(bag);

        scene.Run("get 3.elven bag");

        Assert.Same(scene.Actor, inside[2].CarriedBy);
        Assert.Equal(4, CountInside(bag));
    }

    [Fact]
    public void Get_SixElvenFromAContainerRefusesInsideTheBag()
    {
        Scene scene = new();
        GameObject bag = scene.Bag();
        scene.FillContainer(bag);

        scene.Run("get 6.elven bag");

        Assert.Equal(5, CountInside(bag));
        Assert.Contains("I see nothing like that in the bag.", scene.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// The carry list and the floor are one sequence for <c>take</c>-style lookups and two for the
    /// verbs that name one list, which is the distinction the counted form inherits: three carried
    /// pieces and three on the floor means <c>3.elven</c> is the third of whichever list the verb
    /// reads.
    /// </summary>
    [Fact]
    public void TheCountIsPerListRatherThanAcrossThem()
    {
        Scene scene = new();
        List<GameObject> carried = scene.FillInventory();
        scene.FillRoom();

        scene.Run("drop 3.elven");

        Assert.Same(scene.Room, carried[2].InRoom);
        Assert.Equal(6, CountOnFloor(scene));
    }

    /// <summary>The same three pieces in the bag, addressed from the bag and from the floor.</summary>
    [Fact]
    public void ACountOfTwoNamesTheSecondPieceInWhicheverListTheVerbReads()
    {
        Scene scene = new();
        GameObject bag = scene.Bag();
        List<GameObject> inside = scene.FillContainer(bag);

        scene.Run("get 2.elven bag");

        Assert.Same(scene.Actor, inside[1].CarriedBy);
        Assert.Equal(4, CountInside(bag));
    }

    /// <summary>
    /// A very long digit run saturates rather than wrapping. The C leaves the overflow undefined;
    /// this port saturates, so a number past the end refuses like any other instead of turning into a
    /// negative that a caller might read as "no limit".
    /// </summary>
    [Fact]
    public void AHugeCountRefusesRatherThanWrapping()
    {
        Scene scene = new();
        scene.FillRoom();

        scene.Run("get 99999999999999999999.elven");

        Assert.Equal(5, CountOnFloor(scene));
        Assert.Contains("here.", scene.Output, StringComparison.Ordinal);
    }

    private static int CountOnFloor(Scene scene)
    {
        int count = 0;

        for (GameObject? item = scene.Room.Contents; item is not null; item = item.NextContent)
        {
            count++;
        }

        return count;
    }

    private static int CountInside(GameObject container)
    {
        int count = 0;

        for (GameObject? item = container.Contains; item is not null; item = item.NextContent)
        {
            count++;
        }

        return count;
    }

    /// <summary>
    /// A room, a player in it, and five pieces that all answer to one keyword, in the order the room
    /// list reads them.
    /// </summary>
    private sealed class Scene
    {
        public Scene()
        {
            List<ObjectData> prototypes = [];

            for (int index = 0; index < Pieces.Length; index++)
            {
                prototypes.Add(Prototype(3100 + index, Keyword + " piece" + index, Pieces[index]));
            }

            prototypes.Add(Prototype(3199, "bag leather", "a leather bag", ItemTypes.Container));

            World = new MudWorld();
            World.AddArea(new Area(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 1000,
                MaxVnum = 3999,
            })
            {
                Rooms = [CommandFixtures.CreateRoomData(3001)],
                Objects = [.. prototypes],
            });

            Room = World.GetRoom(3001)!;
            Actor = CommandFixtures.CreatePlayer(World, "Tester", Room);

            Actor.Race = RaceTable.Lookup("human")!.Index;
            Actor.Class = 3;
            Actor.PermStats = [13, 13, 13, 13, 13];
        }

        public MudWorld World { get; }

        public Room Room { get; }

        public Character Actor { get; }

        public RecordingSink Sink { get; } = new();

        public string Output => Sink.TextFor(Actor);

        public void Run(string line)
        {
            Sink.Reset();
            new Interpreter().Execute(new CommandContext(Actor, World, Sink, new ScriptedRandom(0)), line);
        }

        /// <summary>Places the five pieces on the floor, in the order the room list reads them.</summary>
        /// <returns>The pieces in that reading order.</returns>
        public List<GameObject> FillRoom()
        {
            List<GameObject> floor = [];

            for (int index = Pieces.Length - 1; index >= 0; index--)
            {
                GameObject piece = Spawn(Prototype(3100 + index, Keyword + " piece" + index, Pieces[index]));

                piece.MoveToRoom(Room);
                floor.Insert(0, piece);
            }

            return floor;
        }

        /// <summary>Puts the five pieces in the inventory, in the order the carry list reads them.</summary>
        /// <returns>The pieces in that reading order.</returns>
        public List<GameObject> FillInventory()
        {
            List<GameObject> carried = [];

            for (int index = Pieces.Length - 1; index >= 0; index--)
            {
                GameObject piece = Spawn(Prototype(3100 + index, Keyword + " piece" + index, Pieces[index]));

                Actor.AddCarried(piece);
                carried.Insert(0, piece);
            }

            return carried;
        }

        public GameObject Bag()
        {
            GameObject bag = Spawn(World.GetObjectPrototype(3199)!);

            bag.MoveToRoom(Room);

            return bag;
        }

        /// <summary>Puts the five pieces inside a container, in the order its contents list reads them.</summary>
        /// <param name="bag">Container to fill.</param>
        /// <returns>The pieces in that reading order.</returns>
        public List<GameObject> FillContainer(GameObject bag)
        {
            List<GameObject> inside = [];

            for (int index = Pieces.Length - 1; index >= 0; index--)
            {
                GameObject piece = Spawn(Prototype(3100 + index, Keyword + " piece" + index, Pieces[index]));

                bag.AddContent(piece);
                inside.Insert(0, piece);
            }

            return inside;
        }

        public GameObject Spawn(string name, string shortDescription) =>
            Spawn(Prototype(3200, name, shortDescription));

        public GameObject Spawn(ObjectData prototype)
        {
            GameObject item = GameObject.FromPrototype(prototype);

            World.AddGameObject(item);

            return item;
        }

        private static ObjectData Prototype(
            int vnum,
            string name,
            string shortDescription,
            int itemType = ItemTypes.Clothing) => new()
            {
                Vnum = vnum,
                Name = name,
                ShortDescription = shortDescription,
                Description = "Something is here.",
                ItemType = itemType,
                WearFlags = WearFlags.Take | WearFlags.WearBody,
                Weight = 1,
                Level = 1,
                Value = new int[ObjectData.ValueCount],
            };
    }
}
