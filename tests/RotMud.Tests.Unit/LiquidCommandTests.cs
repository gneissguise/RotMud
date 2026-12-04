using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>fill</c> and <c>pour</c>, the two verbs that move liquid between containers.
/// </summary>
/// <remarks>
/// A drink container's four values drive every case: <c>value[0]</c> capacity,
/// <c>value[1]</c> amount, <c>value[2]</c> liquid, and <c>value[3]</c> the poison flag. A
/// fountain carries only the liquid, so filling from one tops the container right up.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LiquidCommandTests
{
    [Fact]
    public void Fill_FromAFountain_TopsTheContainerUp()
    {
        Fixture f = Setup();
        GameObject flask = f.Carry(Drink(5301, "flask", capacity: 10, amount: 0, liquid: 0));
        f.Place(Fountain(5302, liquid: 3));

        string text = f.Run("fill flask");

        Assert.Equal(10, flask.Value[1]);
        Assert.Equal(3, flask.Value[2]);
        Assert.Contains("You fill a flask with ale from a fountain.", text, StringComparison.Ordinal);
        Assert.Contains(
            "Actor fills a flask with ale from a fountain.",
            f.Sink.TextFor(f.Bystander),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Fill_FromABloodFountain_TakesOneSwallowAndEmptiesIt()
    {
        Fixture f = Setup();
        GameObject flask = f.Carry(Drink(5303, "flask", capacity: 10, amount: 0, liquid: 0));
        GameObject fountain = f.Place(Fountain(5304, liquid: Liquids.Blood));

        string text = f.Run("fill flask");

        Assert.Equal(1, flask.Value[1]);
        Assert.Equal(Liquids.Blood, flask.Value[2]);
        Assert.Contains("You get some blood from a fountain.", text, StringComparison.Ordinal);
        Assert.DoesNotContain(fountain, f.World.GameObjects);
    }

    [Fact]
    public void Fill_WithNoArgument_AsksWhat()
    {
        Fixture f = Setup();

        Assert.Contains("Fill what?", f.Run("fill"), StringComparison.Ordinal);
    }

    [Fact]
    public void Fill_SomethingNotCarried_SaysSo()
    {
        Fixture f = Setup();
        f.Place(Fountain(5305, liquid: 0));

        Assert.Contains("You do not have that item.", f.Run("fill flask"), StringComparison.Ordinal);
    }

    [Fact]
    public void Fill_WithoutAFountain_SaysThereIsNone()
    {
        Fixture f = Setup();
        f.Carry(Drink(5306, "flask", capacity: 10, amount: 0, liquid: 0));

        Assert.Contains("There is no fountain here!", f.Run("fill flask"), StringComparison.Ordinal);
    }

    [Fact]
    public void Fill_SomethingThatIsNotADrink_Refuses()
    {
        Fixture f = Setup();
        f.Carry(new ObjectData
        {
            Vnum = 5307,
            Name = "sword",
            ShortDescription = "a sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take,
            Value = [0, 0, 0, 0, 0],
        });
        f.Place(Fountain(5308, liquid: 0));

        Assert.Contains("You can't fill that.", f.Run("fill sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Fill_AContainerHoldingAnotherLiquid_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Drink(5309, "flask", capacity: 10, amount: 5, liquid: 1));
        f.Place(Fountain(5310, liquid: 0));

        Assert.Contains(
            "There is already another liquid in it.",
            f.Run("fill flask"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Fill_AFullContainer_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Drink(5311, "flask", capacity: 10, amount: 10, liquid: 0));
        f.Place(Fountain(5312, liquid: 0));

        Assert.Contains("Your container is full.", f.Run("fill flask"), StringComparison.Ordinal);
    }

    [Fact]
    public void Pour_Out_EmptiesAndClearsThePoison()
    {
        Fixture f = Setup();
        GameObject flask = f.Carry(Drink(5313, "flask", capacity: 10, amount: 6, liquid: 1, poisoned: true));

        string text = f.Run("pour flask out");

        Assert.Equal(0, flask.Value[1]);
        Assert.Equal(0, flask.Value[3]);
        Assert.Contains("You invert a flask, spilling beer all over the ground.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Pour_Out_WhenEmpty_SaysSo()
    {
        Fixture f = Setup();
        f.Carry(Drink(5314, "flask", capacity: 10, amount: 0, liquid: 0));

        Assert.Contains("It's already empty.", f.Run("pour flask out"), StringComparison.Ordinal);
    }

    [Fact]
    public void Pour_IntoAnotherContainer_MovesAsMuchAsFits()
    {
        Fixture f = Setup();
        GameObject source = f.Carry(Drink(5315, "flask", capacity: 10, amount: 8, liquid: 1));
        GameObject target = f.Carry(Drink(5316, "mug", capacity: 5, amount: 3, liquid: 1));

        string text = f.Run("pour flask mug");

        // The mug already held three of its five, so only two of the eight move.
        Assert.Equal(5, target.Value[1]);
        Assert.Equal(6, source.Value[1]);
        Assert.Contains("You pour beer from a flask into a mug.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Pour_IntoAContainerHoldingAnotherLiquid_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Drink(5317, "flask", capacity: 10, amount: 8, liquid: 1));
        f.Carry(Drink(5318, "mug", capacity: 5, amount: 1, liquid: 2));

        Assert.Contains("They don't hold the same liquid.", f.Run("pour flask mug"), StringComparison.Ordinal);
    }

    [Fact]
    public void Pour_AnEmptyContainer_SaysThereIsNothingInIt()
    {
        Fixture f = Setup();
        f.Carry(Drink(5319, "flask", capacity: 10, amount: 0, liquid: 1));
        f.Carry(Drink(5320, "mug", capacity: 5, amount: 0, liquid: 0));

        Assert.Contains(
            "There's nothing in a flask to pour.",
            f.Run("pour flask mug"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Pour_IntoAFullContainer_SaysSo()
    {
        Fixture f = Setup();
        f.Carry(Drink(5321, "flask", capacity: 10, amount: 8, liquid: 1));
        f.Carry(Drink(5322, "mug", capacity: 5, amount: 5, liquid: 1));

        Assert.Contains(
            "A mug is already filled to the top.",
            f.Run("pour flask mug"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Pour_FromSomethingThatIsNotADrink_Refuses()
    {
        Fixture f = Setup();
        f.Carry(new ObjectData
        {
            Vnum = 5323,
            Name = "sword",
            ShortDescription = "a sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take,
            Value = [0, 0, 0, 0, 0],
        });

        Assert.Contains(
            "That's not a drink container.",
            f.Run("pour sword out"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Pour_IntoAnEmptyContainerOfTheSakeLiquid_Works()
    {
        Fixture f = Setup();
        GameObject source = f.Carry(Drink(5324, "flask", capacity: 10, amount: 8, liquid: 1));
        GameObject target = f.Carry(Drink(5325, "mug", capacity: 20, amount: 0, liquid: 0));

        f.Run("pour flask mug");

        Assert.Equal(8, target.Value[1]);
        Assert.Equal(0, source.Value[1]);
        Assert.Equal(1, target.Value[2]);
    }

    [Fact]
    public void Pour_IntoACharacterHoldingAContainer_ReachesTheirHand()
    {
        Fixture f = Setup();
        f.Carry(Drink(5326, "flask", capacity: 10, amount: 8, liquid: 1));

        GameObject mug = new(Drink(5327, "mug", capacity: 20, amount: 0, liquid: 0));

        f.World.AddGameObject(mug);
        f.Bystander.AddCarried(mug);
        f.Bystander.SetWearLoc(mug, WearSlots.Hold);

        string text = f.Run("pour flask bystander");

        Assert.Equal(8, mug.Value[1]);
        Assert.Contains("You pour some beer for Bystander.", text, StringComparison.Ordinal);
        Assert.Contains("Actor pours you some beer.", f.Sink.TextFor(f.Bystander), StringComparison.Ordinal);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", room);
        Character bystander = CommandFixtures.CreatePlayer(world, "Bystander", room);

        return new Fixture(world, actor, bystander);
    }

    private static ObjectData Drink(
        int vnum,
        string name,
        int capacity,
        int amount,
        int liquid,
        bool poisoned = false) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.DrinkContainer,
            WearFlags = WearFlags.Take,
            Weight = 1,
            Value = [capacity, amount, liquid, poisoned ? 1 : 0, 0],
        };

    private static ObjectData Fountain(int vnum, int liquid) =>
        new()
        {
            Vnum = vnum,
            Name = "fountain",
            ShortDescription = "a fountain",
            Description = "",
            ItemType = ItemTypes.Fountain,
            Value = [0, 0, liquid, 0, 0],
        };

    private sealed class Fixture(MudWorld world, Character actor, Character bystander)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Character Bystander { get; } = bystander;

        public RecordingSink Sink { get; } = new();

        public GameObject Carry(ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            Actor.AddCarried(item);

            return item;
        }

        public GameObject Place(ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            Actor.InRoom!.AddObject(item);

            return item;
        }

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink);
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
