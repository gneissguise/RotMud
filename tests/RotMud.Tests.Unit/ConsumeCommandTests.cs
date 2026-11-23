using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>eat</c>, <c>drink</c>, and <c>quaff</c>.
/// </summary>
/// <remarks>
/// These are the only verbs that move the condition counters outside the tick, so the assertions
/// are mostly on <see cref="Character.Conditions"/> after a meal or a swallow. The rest are the
/// refusals and the two item halves: a pill and a potion both fire their four spell slots, and a
/// poisoned bite or swallow adds the poison affect.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ConsumeCommandTests
{
    [Fact]
    public void Eat_Food_RaisesFullnessAndHunger()
    {
        Fixture f = Setup();
        GameObject bread = f.Carry(Food(5201, "bread", fullness: 20, hunger: 15));

        f.Actor.Conditions[Conditions.Full] = 10;
        f.Actor.Conditions[Conditions.Hunger] = 0;

        string text = f.Run("eat bread");

        Assert.Equal(30, f.Actor.Conditions[Conditions.Full]);
        Assert.Equal(15, f.Actor.Conditions[Conditions.Hunger]);
        Assert.Contains("You eat a bread.", text, StringComparison.Ordinal);
        Assert.Contains("You are no longer hungry.", text, StringComparison.Ordinal);
        Assert.Null(bread.CarriedBy);
        Assert.DoesNotContain(bread, f.World.GameObjects);
    }

    [Fact]
    public void Eat_WithNoArgument_AsksWhat()
    {
        Fixture f = Setup();

        Assert.Contains("Eat what?", f.Run("eat"), StringComparison.Ordinal);
    }

    [Fact]
    public void Eat_SomethingNotCarried_SaysSo()
    {
        Fixture f = Setup();

        Assert.Contains("You do not have that item.", f.Run("eat bread"), StringComparison.Ordinal);
    }

    [Fact]
    public void Eat_SomethingInedible_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Item(5202, "sword", ItemTypes.Weapon));

        Assert.Contains("That's not edible.", f.Run("eat sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Eat_APartReclassifiedAsTrash_Refuses()
    {
        // death_cry turns a food item cut from a body that is not edible into trash, and the
        // check reads the instance rather than the prototype, so the part cannot be eaten.
        Fixture f = Setup();
        GameObject part = f.Carry(Food(5204, "guts", fullness: 20, hunger: 10));

        part.ItemType = ItemTypes.Trash;

        Assert.Contains("That's not edible.", f.Run("eat guts"), StringComparison.Ordinal);
        Assert.Same(f.Actor, part.CarriedBy);
    }

    [Fact]
    public void Eat_WhenTooFull_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Food(5203, "bread", fullness: 5, hunger: 5));

        f.Actor.Conditions[Conditions.Full] = 45;

        Assert.Contains("You are too full to eat more.", f.Run("eat bread"), StringComparison.Ordinal);
    }

    [Fact]
    public void Eat_PoisonedFood_PoisonTheEater()
    {
        Fixture f = Setup();
        f.Carry(Food(5204, "bread", fullness: 5, hunger: 5, poisoned: true));

        string text = f.Run("eat bread");

        Assert.Contains("You choke and gag.", text, StringComparison.Ordinal);
        Assert.Contains(f.Actor.Affects, affect => affect.Type == SpellSlots.Poison);
    }

    [Fact]
    public void Eat_APill_FiresItsSpell()
    {
        Fixture f = Setup();
        f.Carry(Pill(5205, "pill", SpellSlots.Armor));

        f.Run("eat pill");

        Assert.Contains(f.Actor.Affects, affect => affect.Type == SpellSlots.Armor);
    }

    [Fact]
    public void Quaff_APotion_FiresItsSpell()
    {
        Fixture f = Setup();
        f.Carry(Potion(5206, "potion", SpellSlots.Armor, level: 10));

        string text = f.Run("quaff potion");

        Assert.Contains("You quaff a potion.", text, StringComparison.Ordinal);
        Assert.Contains(f.Actor.Affects, affect => affect.Type == SpellSlots.Armor);
    }

    [Fact]
    public void Quaff_SomethingThatIsNotAPotion_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Item(5207, "sword", ItemTypes.Weapon));

        Assert.Contains("You can quaff only potions.", f.Run("quaff sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Quaff_APotionAboveTheDrinkersLevel_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Potion(5208, "potion", SpellSlots.Armor, level: 40));

        Assert.Contains(
            "This liquid is too powerful for you to drink.",
            f.Run("quaff potion"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Quaff_WhileStunned_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Potion(5209, "potion", SpellSlots.Armor, level: 1));

        f.Actor.Vitals.Stun = 1;

        Assert.Contains("You're still a little woozy.", f.Run("quaff potion"), StringComparison.Ordinal);
    }

    [Fact]
    public void Drink_FromAContainer_EmptiesSwallowsAndQuenches()
    {
        Fixture f = Setup();
        GameObject flask = f.Carry(Drink(5210, "flask", capacity: 40, amount: 40, liquid: 0));

        string text = f.Run("drink flask");

        int sip = Liquids.Get(Liquids.Water).SipSize;

        Assert.Contains("You drink water from a flask.", text, StringComparison.Ordinal);
        Assert.Equal(sip * Liquids.Get(Liquids.Water).Thirst / 10, f.Actor.Conditions[Conditions.Thirst]);
        Assert.Equal(40 - sip, flask.Value[1]);
    }

    [Fact]
    public void Drink_FromAWaterSkinThatIsEmpty_SaysSo()
    {
        Fixture f = Setup();
        f.Carry(Drink(5211, "flask", capacity: 10, amount: 0, liquid: 0));

        Assert.Contains("It is already empty.", f.Run("drink flask"), StringComparison.Ordinal);
    }

    [Fact]
    public void Drink_WithNoArgument_TakesTheFountain()
    {
        Fixture f = Setup();
        f.Place(new ObjectData
        {
            Vnum = 5212,
            Name = "fountain",
            ShortDescription = "a fountain",
            Description = "",
            ItemType = ItemTypes.Fountain,
            Value = [0, 0, 0, 0, 0],
        });

        Assert.Contains("You drink water from a fountain.", f.Run("drink"), StringComparison.Ordinal);
    }

    [Fact]
    public void Drink_WithoutAFountain_AsksWhat()
    {
        Fixture f = Setup();

        Assert.Contains("Drink what?", f.Run("drink"), StringComparison.Ordinal);
    }

    [Fact]
    public void Drink_WhenDrunk_CannotReachTheMouth()
    {
        Fixture f = Setup();
        f.Carry(Drink(5213, "flask", capacity: 10, amount: 10, liquid: 1));

        f.Actor.Conditions[Conditions.Drunk] = 11;

        Assert.Contains(
            "You fail to reach your mouth.  *Hic*",
            f.Run("drink flask"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Drink_BeerGetsTheDrinkerDrunk()
    {
        Fixture f = Setup();
        f.Carry(Drink(5214, "flask", capacity: 40, amount: 40, liquid: 1));

        f.Actor.Conditions[Conditions.Drunk] = 9;

        string text = f.Run("drink flask");

        Assert.True(f.Actor.Conditions[Conditions.Drunk] > 0);
        Assert.Contains("You feel drunk.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Drink_PoisonedWater_PoisonsTheDrinker()
    {
        Fixture f = Setup();
        f.Carry(Drink(5215, "flask", capacity: 10, amount: 10, liquid: 0, poisoned: true));

        string text = f.Run("drink flask");

        Assert.Contains("You choke and gag.", text, StringComparison.Ordinal);
        Assert.Contains(f.Actor.Affects, affect => affect.Type == SpellSlots.Poison);
    }

    [Fact]
    public void Drink_FromSomethingThatIsNotADrink_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Item(5216, "sword", ItemTypes.Weapon));

        Assert.Contains("You can't drink from that.", f.Run("drink sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Drink_WhenTooFull_Refuses()
    {
        Fixture f = Setup();
        f.Carry(Drink(5218, "flask", capacity: 40, amount: 40, liquid: 0));

        f.Actor.Conditions[Conditions.Full] = 46;

        Assert.Contains("You're too full to drink more.", f.Run("drink flask"), StringComparison.Ordinal);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", room, level: 20);
        Character bystander = CommandFixtures.CreatePlayer(world, "Bystander", room);

        // A brand new character starts full at forty eight, which is above both of the source's
        // limits, so every case here starts with empty counters and sets only what it needs.
        actor.Conditions[Conditions.Drunk] = 0;
        actor.Conditions[Conditions.Full] = 0;
        actor.Conditions[Conditions.Thirst] = 0;
        actor.Conditions[Conditions.Hunger] = 0;

        return new Fixture(world, actor, bystander);
    }

    private static ObjectData Item(int vnum, string name, int itemType) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = itemType,
            WearFlags = WearFlags.Take,
            Weight = 1,
            Value = [0, 0, 0, 0, 0],
        };

    private static ObjectData Food(
        int vnum,
        string name,
        int fullness,
        int hunger,
        bool poisoned = false) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.Food,
            WearFlags = WearFlags.Take,
            Weight = 1,
            Value = [fullness, hunger, 0, poisoned ? 1 : 0, 0],
        };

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

    private static ObjectData Pill(int vnum, string name, int skill) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.Pill,
            WearFlags = WearFlags.Take,
            Weight = 1,
            Value = [10, skill, -1, -1, -1],
        };

    private static ObjectData Potion(int vnum, string name, int skill, int level) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.Potion,
            WearFlags = WearFlags.Take,
            Weight = 1,
            Level = level,
            Value = [10, skill, -1, -1, -1],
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
