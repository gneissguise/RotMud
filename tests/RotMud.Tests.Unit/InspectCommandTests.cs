using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>read</c> and <c>examine</c>.
/// </summary>
/// <remarks>
/// `read` is `look`, so its case asserts that the text a player reads is the text `look` prints.
/// `examine` is `look` plus a second pass for coin piles and containers, and the coin cases walk
/// all five sentences the source has for a pile.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class InspectCommandTests
{
    [Fact]
    public void Read_ASword_PrintsItsDescription()
    {
        Fixture f = Setup();

        f.Place(Item(5501, "sword", "A rune runs down the blade."));

        Assert.Contains("A rune runs down the blade.", f.Run("read sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Examine_WithNoArgument_AsksWhat()
    {
        Fixture f = Setup();

        Assert.Contains("Examine what?", f.Run("examine"), StringComparison.Ordinal);
    }

    [Fact]
    public void Examine_AContainer_ListsWhatIsInside()
    {
        Fixture f = Setup();
        GameObject sack = f.Place(Container(5502, "sack"));

        GameObject loaf = new(Item(5503, "loaf", "A coarse loaf of bread."));

        f.World.AddGameObject(loaf);
        sack.AddContent(loaf);

        string text = f.Run("examine sack");

        Assert.Contains("loaf", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Examine_AGoldPile_CountsIt()
    {
        Fixture f = Setup();

        f.Place(Money(5504, silver: 0, gold: 3));

        Assert.Contains(
            "There are 3 gold coins in the pile.",
            f.Run("examine coins"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Examine_ASingleGoldCoin_IsRemarkable()
    {
        Fixture f = Setup();

        f.Place(Money(5505, silver: 0, gold: 1));

        Assert.Contains("Wow. One gold coin.", f.Run("examine coins"), StringComparison.Ordinal);
    }

    [Fact]
    public void Examine_ASingleSilverCoin_IsRemarkable()
    {
        Fixture f = Setup();

        f.Place(Money(5506, silver: 1, gold: 0));

        Assert.Contains("Wow. One silver coin.", f.Run("examine coins"), StringComparison.Ordinal);
    }

    [Fact]
    public void Examine_ASilverPile_CountsIt()
    {
        Fixture f = Setup();

        f.Place(Money(5507, silver: 12, gold: 0));

        Assert.Contains(
            "There are 12 silver coins in the pile.",
            f.Run("examine coins"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Examine_AMixedPile_NamesBoth()
    {
        Fixture f = Setup();

        f.Place(Money(5508, silver: 7, gold: 2));

        Assert.Contains(
            "There are 2 gold and 7 silver coins in the pile.",
            f.Run("examine coins"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Examine_AnEmptyPile_IsOdd()
    {
        Fixture f = Setup();

        f.Place(Money(5509, silver: 0, gold: 0));

        Assert.Contains(
            "Odd...there's no coins in the pile.",
            f.Run("examine coins"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Examine_SomethingAbsent_SaysItCannotSeeIt()
    {
        Fixture f = Setup();

        Assert.Contains(
            "You do not see that here.",
            f.Run("examine sword"),
            StringComparison.Ordinal);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        return new Fixture(world, CommandFixtures.CreatePlayer(world, "Actor", room));
    }

    private static ObjectData Item(int vnum, string name, string description) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = description,
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take,
            Value = [0, 1, 6, 0, 0],
        };

    private static ObjectData Container(int vnum, string name) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "A rough sack.",
            ItemType = ItemTypes.Container,
            WearFlags = WearFlags.Take,
            Value = [100, 0, 0, 100, 100],
        };

    private static ObjectData Money(int vnum, int silver, int gold) =>
        new()
        {
            Vnum = vnum,
            Name = "coins gold silver",
            ShortDescription = "a pile of coins",
            Description = "A pile of coins.",
            ItemType = ItemTypes.Money,
            Value = [silver, gold, 0, 0, 0],
        };

    private sealed class Fixture(MudWorld world, Character actor)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public RecordingSink Sink { get; } = new();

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
