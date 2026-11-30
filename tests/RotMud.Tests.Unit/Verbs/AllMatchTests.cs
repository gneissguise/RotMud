using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.TestKit;

namespace RotMud.Tests.Unit.Verbs;

/// <summary>
/// The <c>all.keyword</c> form: <c>get all.pizza</c> out of a floor holding a sword, a dagger, an axe
/// and three pizzas takes the three pizzas and nothing else.
/// </summary>
/// <remarks>
/// <para>
/// This is the sibling of the <c>count.name</c> form and it is a different question: the count picks
/// one match by position, and <c>all.</c> picks every match by keyword. The source decides it in one
/// line, <c>(arg1[3] == '\0' || is_name(&amp;arg1[4], obj-&gt;name)) &amp;&amp; can_see_obj(ch, obj)</c>
/// (<c>act_obj.c:306</c>), inside the same loop that names the refusal when nothing matched, so the
/// keyword, the visibility test, and the two refusal wordings all belong to this one form.
/// </para>
/// <para>
/// The list is mixed on purpose. A case that fills a room with three pizzas proves the loop ran; a
/// case that fills it with three pizzas and three weapons proves the loop *selected*, which is what
/// <c>all.pizza</c> is for.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AllMatchTests
{
    [Fact]
    public void GetAllPizza_TakesThePizzasAndLeavesTheWeapons()
    {
        Scene scene = new();
        scene.FillRoom("sword long", "dagger", "axe", "pizza", "pizza", "pizza");

        scene.Run("get all.pizza");

        Assert.Equal(3, CountCarried(scene.Actor, "pizza"));
        Assert.Equal(3, CountOnFloor(scene));
        Assert.Equal(3, CountLines(scene.Output, "You get "));
    }

    /// <summary>
    /// Nothing matched names the keyword rather than the whole argument, which is the source's
    /// <c>act("I see no $T here.", ..., &amp;arg1[4])</c>: the player asked for pizzas, so the reply is
    /// about pizzas.
    /// </summary>
    [Fact]
    public void GetAllBread_WithNoBreadHere_RefusesByName()
    {
        Scene scene = new();
        scene.FillRoom("sword long", "pizza", "pizza");

        scene.Run("get all.bread");

        Assert.Equal(3, CountOnFloor(scene));
        Assert.Contains("I see no bread here.", scene.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// Plain <c>all</c> keeps its own wording, which is the other half of the branch: no keyword was
    /// named, so the reply cannot name one.
    /// </summary>
    [Fact]
    public void GetAllWithNothingHere_SaysNothingRatherThanNamingAKeyword()
    {
        Scene scene = new();

        scene.Run("get all");

        Assert.Contains("I see nothing here.", scene.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void GetAllPizza_FromAContainer_TakesOnlyThePizzasInside()
    {
        Scene scene = new();
        GameObject bag = scene.Bag();
        scene.FillContainer(bag, "sword long", "pizza", "dagger", "pizza", "pizza");

        scene.Run("get all.pizza bag");

        Assert.Equal(3, CountCarried(scene.Actor, "pizza"));
        Assert.Equal(2, CountInside(bag));
        Assert.Contains("You get a pizza from a leather bag.", scene.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void GetAllPizza_WithTheFromKeywordReadsTheSameWay()
    {
        Scene scene = new();
        GameObject bag = scene.Bag();
        scene.FillContainer(bag, "pizza", "sword long");

        scene.Run("get all.pizza from bag");

        Assert.Equal(1, CountCarried(scene.Actor, "pizza"));
        Assert.Equal(1, CountInside(bag));
    }

    [Fact]
    public void GetAllPizza_FromAContainerWithNoneInside_RefusesInsideTheBag()
    {
        Scene scene = new();
        GameObject bag = scene.Bag();
        scene.FillContainer(bag, "sword long");

        scene.Run("get all.pizza bag");

        Assert.Contains("I see nothing like that in the bag.", scene.Output, StringComparison.Ordinal);
        Assert.Equal(1, CountInside(bag));
    }

    /// <summary>
    /// The form is case-insensitive, which is the source's <c>str_prefix</c>: the prefix test folds
    /// case on both sides.
    /// </summary>
    [Fact]
    public void TheAllPrefixAndTheKeywordAreBothCaseInsensitive()
    {
        Scene scene = new();
        scene.FillRoom("pizza", "pizza");

        scene.Run("get ALL.Pizza");

        Assert.Equal(2, CountCarried(scene.Actor, "pizza"));
    }

    /// <summary>
    /// A keyword is matched by prefix, which is <c>is_name</c>: <c>all.pizza</c> takes a piece whose
    /// keyword list says <c>pizzas</c>, because a keyword that starts with what was typed matches. The
    /// case records the rule because it reads like a bug the first time a player meets it.
    /// </summary>
    [Fact]
    public void AKeywordMatchesByPrefixSoAllPizzaTakesAPieceCalledPizzas()
    {
        Scene scene = new();
        scene.FillRoom("pizzas", "pizza");

        scene.Run("get all.pizza");

        Assert.Equal(2, CountCarried(scene.Actor, "pizza"));
        Assert.Equal(0, CountOnFloor(scene));
    }

    /// <summary>
    /// A visible pizza is taken and an invisible one is not, because the source's condition has two
    /// halves and the second is <c>can_see_obj</c>.
    /// </summary>
    [Fact]
    public void AnInvisiblePizzaIsNotSweptUpByAll()
    {
        Scene scene = new();
        scene.FillRoom("pizza", "pizza");
        scene.Spawn("pizza", "a pizza", ExtraFlags.Invis).MoveToRoom(scene.Room);

        scene.Run("get all.pizza");

        Assert.Equal(2, CountCarried(scene.Actor, "pizza"));
        Assert.Equal(1, CountOnFloor(scene));
    }

    /// <summary>
    /// The sweep keeps going after a refusal, so a carry limit costs the pieces that do not fit and
    /// no more: a character with room for one pizza takes one and is told about the rest.
    /// </summary>
    [Fact]
    public void TheSweepKeepsGoingAfterACarryRefusal()
    {
        Scene scene = new();

        // A thousand kilos each against a level one character's thirteen hundred, so the first
        // fits, the second does not, and the sweep has to carry on to say so about it.
        scene.FillRoom(weight: 1_000, names: ["pizza", "pizza", "pizza"]);

        scene.Run("get all.pizza");

        Assert.Equal(1, CountCarried(scene.Actor, "pizza"));
        Assert.Equal(2, CountOnFloor(scene));
        Assert.Contains("you can't carry that much weight", scene.Output, StringComparison.Ordinal);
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

    private static int CountCarried(Character character, string keyword)
    {
        int count = 0;

        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Keywords.Contains(keyword, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    private static int CountLines(string text, string needle) =>
        text.Split('\n').Count(line => line.Contains(needle, StringComparison.Ordinal));

    /// <summary>A room, a player in it, and the objects a case puts on the floor or in a bag.</summary>
    private sealed class Scene
    {
        private const int BagVnum = 3199;

        private int _nextVnum = 3200;

        public Scene()
        {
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
                Objects = [BagPrototype()],
            });

            Room = World.GetRoom(3001)!;
            Actor = CommandFixtures.CreatePlayer(World, "Tester", Room);
        }

        public MudWorld World { get; }

        public Room Room { get; }

        public Character Actor { get; }

        public RecordingSink Sink { get; } = new();

        public string Output => ColourText.Plain(Sink.TextFor(Actor));

        public void Run(string line)
        {
            Sink.Reset();
            new Interpreter().Execute(new CommandContext(Actor, World, Sink, new ScriptedRandom(0)), line);
        }

        /// <summary>Places one piece per name, in the order given.</summary>
        /// <param name="names">Keyword lists, one object each.</param>
        public void FillRoom(params string[] names) => FillRoom(weight: 1, names);

        /// <summary>Places one piece per name at a weight, in the order given.</summary>
        /// <param name="weight">Weight of each piece.</param>
        /// <param name="names">Keyword lists, one object each.</param>
        public void FillRoom(int weight, params string[] names)
        {
            foreach (string name in names)
            {
                // Added in order, and a room list is built at the head, so the case reads back to
                // front; nothing here depends on the order, only on which pieces match.
                Spawn(name, "a " + FirstWord(name), extra: ExtraFlags.None, weight: weight).MoveToRoom(Room);
            }
        }

        public void FillContainer(GameObject container, params string[] names)
        {
            foreach (string name in names)
            {
                container.AddContent(Spawn(name, "a " + FirstWord(name), extra: ExtraFlags.None, weight: 1));
            }
        }

        public GameObject Bag()
        {
            GameObject bag = Spawn(World.GetObjectPrototype(BagVnum)!);

            bag.MoveToRoom(Room);

            return bag;
        }

        public GameObject Spawn(string name, string shortDescription, ExtraFlags extra = ExtraFlags.None, int weight = 1) =>
            Spawn(Prototype(_nextVnum++, name, shortDescription, extra, weight));

        public GameObject Spawn(ObjectData prototype)
        {
            GameObject item = GameObject.FromPrototype(prototype);

            World.AddGameObject(item);

            return item;
        }

        private static string FirstWord(string names) => names.Split(' ')[0];

        private static ObjectData Prototype(int vnum, string name, string shortDescription, ExtraFlags extra, int weight) => new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = "Something is here.",
            ItemType = ItemTypes.Food,
            WearFlags = WearFlags.Take,
            ExtraFlags = extra,
            Weight = weight,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        };

        private static ObjectData BagPrototype() => new()
        {
            Vnum = BagVnum,
            Name = "bag leather",
            ShortDescription = "a leather bag",
            Description = "A worn leather bag.",
            ItemType = ItemTypes.Container,
            WearFlags = WearFlags.Take,
            Weight = 1,
            Level = 1,
            Value = [1_000, 0, 0, 1_000, 100],
        };
    }
}
