using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>put</c>, the <c>do_put</c> port.
/// </summary>
/// <remarks>
/// The interesting part is the refusal order, so most cases are one refusal each: the container
/// checks first, then the pouch rules, then the quest flag, the weight discount, and the two fit
/// checks. The <c>all</c> cases assert both what moved and what was left behind.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PutCommandTests
{
    [Fact]
    public void Put_AnObjectInASack_MovesIt()
    {
        Fixture f = Setup();
        GameObject sword = f.Carry(Item(5101, "sword", ItemTypes.Weapon, weight: 5));
        GameObject sack = f.Place(Container(5102, "sack", capacity: 100, maxWeight: 100));

        f.Run("put sword sack");

        Assert.Null(sword.CarriedBy);
        Assert.Same(sack, sword.InObject);
        Assert.Same(sword, sack.Contains);
        Assert.Contains("You put a sword in a sack.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
        Assert.Contains("Actor puts a sword in a sack.", f.Sink.TextFor(f.Bystander), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_WithTheInKeyword_Works()
    {
        Fixture f = Setup();
        f.Carry(Item(5103, "bread", ItemTypes.Food, weight: 1));
        GameObject sack = f.Place(Container(5104, "sack", capacity: 100, maxWeight: 100));

        f.Run("put bread in sack");

        Assert.NotNull(sack.Contains);
    }

    [Fact]
    public void Put_OnAPutOnContainer_UsesTheOnWording()
    {
        Fixture f = Setup();
        f.Carry(Item(5105, "sword", ItemTypes.Weapon, weight: 5));
        GameObject rack = f.Place(
            Container(5106, "rack", capacity: 100, maxWeight: 100, bits: ContainerFlags.PutOn));

        f.Run("put sword rack");

        Assert.Contains("You put a sword on a rack.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
        Assert.NotNull(rack.Contains);
    }

    [Fact]
    public void Put_WithNoArguments_AsksWhat()
    {
        Fixture f = Setup();

        Assert.Contains("Put what in what?", f.Run("put"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_AllAsTheContainer_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains("You can't do that.", f.Run("put sword all"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_IntoSomethingAbsent_SaysItCannotSeeIt()
    {
        Fixture f = Setup();
        f.Carry(Item(5107, "sword", ItemTypes.Weapon));

        Assert.Contains("I see no sack here.", f.Run("put sword sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_IntoANonContainer_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Item(5108, "sword", ItemTypes.Weapon));
        f.Place(Item(5109, "rock", ItemTypes.Trash));

        Assert.Contains("That's not a container.", f.Run("put sword rock"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_IntoAClosedSack_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Item(5110, "sword", ItemTypes.Weapon));
        f.Place(Container(5111, "sack", capacity: 100, maxWeight: 100, bits: ContainerFlags.Closed));

        Assert.Contains("The sack is closed.", f.Run("put sword sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_AnObjectItDoesNotHave_SaysSo()
    {
        Fixture f = Setup();
        f.Place(Container(5112, "sack", capacity: 100, maxWeight: 100));

        Assert.Contains("You do not have that item.", f.Run("put sword sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_ASackIntoItself_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Container(5113, "sack", capacity: 100, maxWeight: 100));

        Assert.Contains("You can't fold it into itself.", f.Run("put sack sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_ANoDropObject_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Item(5114, "sword", ItemTypes.Weapon, extra: ExtraFlags.NoDrop));
        f.Place(Container(5115, "sack", capacity: 100, maxWeight: 100));

        Assert.Contains("You can't let go of it.", f.Run("put sword sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_AQuestItem_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Item(5116, "token", ItemTypes.Treasure, extra: ExtraFlags.Quest));
        f.Place(Container(5117, "sack", capacity: 100, maxWeight: 100));

        Assert.Contains(
            "You can't put a quest item in something.",
            f.Run("put token sack"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Put_AWeightReducingContainer_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Container(5118, "pack", capacity: 100, maxWeight: 100, multiplier: 50));
        f.Place(Container(5119, "sack", capacity: 100, maxWeight: 100));

        Assert.Contains(
            "You have a feeling that would be a bad idea.",
            f.Run("put pack sack"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Put_SomethingTooHeavy_SaysItWillNotFit()
    {
        Fixture f = Setup();
        f.Carry(Item(5120, "boulder", ItemTypes.Trash, weight: 500));
        f.Place(Container(5121, "sack", capacity: 10, maxWeight: 10));

        Assert.Contains("It won't fit.", f.Run("put boulder sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_AGemIntoAPlainSack_IsRefusedByThePouchRule()
    {
        Fixture f = Setup();
        f.Carry(Item(5122, "ruby", ItemTypes.Gem));
        f.Place(Container(5123, "sack", capacity: 100, maxWeight: 100));

        Assert.Contains(
            "Gems may only be placed in leather gem pouches.",
            f.Run("put ruby sack"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Put_AGemIntoTheLeatherPouch_Works()
    {
        Fixture f = Setup();
        f.Carry(Item(5124, "ruby", ItemTypes.Gem));
        GameObject pouch = f.Place(Container(ObjectVnums.GemPouch, "pouch", capacity: 100, maxWeight: 100));

        f.Run("put ruby pouch");

        Assert.NotNull(pouch.Contains);
    }

    [Fact]
    public void Put_CubicZirconiumIntoASilkPouch_Works()
    {
        Fixture f = Setup();
        f.Carry(Item(ObjectVnums.Cubic, "zirconium", ItemTypes.Gem));
        GameObject pouch = f.Place(Container(ObjectVnums.CubicPouch, "pouch", capacity: 100, maxWeight: 100));

        f.Run("put zirconium pouch");

        Assert.NotNull(pouch.Contains);
    }

    [Fact]
    public void Put_All_MovesEverythingUnworn()
    {
        Fixture f = Setup();
        f.Carry(Item(5125, "sword", ItemTypes.Weapon, weight: 1));
        f.Carry(Item(5126, "hammer", ItemTypes.Weapon, weight: 1));
        GameObject sack = f.Place(Container(5127, "sack", capacity: 100, maxWeight: 100));

        f.Run("put all sack");

        Assert.Equal(2, sack.ContentsCount);
        Assert.Contains("You put a sword in a sack.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
        Assert.Contains("You put a hammer in a sack.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_All_SkipsAWornObject()
    {
        Fixture f = Setup();
        GameObject sword = f.Carry(Item(5128, "sword", ItemTypes.Weapon, weight: 1));
        GameObject sack = f.Place(Container(5129, "sack", capacity: 100, maxWeight: 100));

        f.Actor.SetWearLoc(sword, WearSlots.Wield);

        f.Run("put all sack");

        Assert.Null(sack.Contains);
        Assert.Same(sword, f.Actor.Carrying);
    }

    [Fact]
    public void Put_All_WithNothingToMove_SaysSo()
    {
        Fixture f = Setup();
        f.Place(Container(5130, "sack", capacity: 100, maxWeight: 100));

        Assert.Contains("You are not carrying anything.", f.Run("put all sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_AllGemsIntoTheLeatherPouch_CountsThem()
    {
        Fixture f = Setup();
        f.Carry(Item(5131, "ruby", ItemTypes.Gem));
        f.Carry(Item(5132, "emerald", ItemTypes.Gem));
        GameObject pouch = f.Place(Container(ObjectVnums.GemPouch, "pouch", capacity: 100, maxWeight: 100));

        f.Run("put all pouch");

        Assert.Equal(2, pouch.ContentsCount);
        Assert.Contains("You put 2 gems in a pouch.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Put_AllGemsWithNone_SaysSo()
    {
        Fixture f = Setup();
        f.Place(Container(ObjectVnums.GemPouch, "pouch", capacity: 100, maxWeight: 100));

        Assert.Contains(
            "You are not carrying any gems.",
            f.Run("put all pouch"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Put_IntoANonTakeablePit_StampsATimer()
    {
        Fixture f = Setup();
        GameObject junk = f.Carry(Item(5133, "trash", ItemTypes.Trash, weight: 1));
        f.Place(new ObjectData
        {
            Vnum = 5134,
            Name = "pit",
            ShortDescription = "a pit",
            Description = "",
            ItemType = ItemTypes.Pit,
            WearFlags = WearFlags.None,
            Value = [100, 0, 0, 100, 100],
        });

        f.Run("put trash pit");

        Assert.InRange(junk.Timer, 100, 200);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", room);
        Character bystander = CommandFixtures.CreatePlayer(world, "Bystander", room);

        return new Fixture(world, actor, bystander);
    }

    private static ObjectData Item(
        int vnum,
        string name,
        int itemType,
        int weight = 1,
        ExtraFlags extra = ExtraFlags.None) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = itemType,
            WearFlags = WearFlags.Take,
            Weight = weight,
            ExtraFlags = extra,
            Value = [0, 0, 0, 0, 0],
        };

    private static ObjectData Container(
        int vnum,
        string name,
        int capacity,
        int maxWeight,
        int bits = 0,
        int multiplier = 100) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.Container,
            WearFlags = WearFlags.Take,
            Weight = 1,
            Value = [capacity, bits, 0, maxWeight, multiplier],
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
