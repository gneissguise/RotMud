using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Tests.Unit;

/// <summary>
/// The five odd player verbs: <c>compare</c>, the three paid services
/// <c>heal</c>, <c>repent</c>, and <c>curse</c>, and <c>hit</c>, which is
/// <c>kill</c> under another name.
/// </summary>
/// <remarks>
/// The service cases need a shopkeeper mobile in the room, because all three
/// refuse before they read the argument, and a purse, because the price is
/// checked before anything is charged.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ServiceCommandTests
{
    // ---------------------------------------------------------------- compare

    [Fact]
    public void Compare_WithNoArgument_Asks()
    {
        Fixture f = Setup();

        Assert.Contains(CompareCommand.CompareWhatLine, f.Run("compare"), StringComparison.Ordinal);
    }

    [Fact]
    public void Compare_WithAnObjectNotCarried_Refuses()
    {
        Fixture f = Setup();

        f.Give("sword", 10);

        Assert.Contains(
            CompareCommand.NotCarriedLine,
            f.Run("compare dagger"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Compare_AgainstItself_SaysItLooksTheSame()
    {
        Fixture f = Setup();

        f.Give("sword", 10);

        Assert.Contains(
            "It looks about the same.",
            f.Run("compare sword sword"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Compare_DifferentTypes_CannotBeCompared()
    {
        Fixture f = Setup();

        f.Give("sword", 10, ItemTypes.Weapon);
        f.Give("helm", 10, ItemTypes.Armor);

        Assert.Contains(
            "can't compare",
            f.Run("compare sword helm"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Compare_ABetterWeaponLooksBetter()
    {
        Fixture f = Setup();

        f.Give("dagger", 2);
        f.Give("sword", 12);

        Assert.Contains("looks better than", f.Run("compare sword dagger"), StringComparison.Ordinal);
        Assert.Contains("looks worse than", f.Run("compare dagger sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Compare_WithOneArgument_FindsWhatIsWorn()
    {
        Fixture f = Setup();

        GameObject worn = f.Give("sword", 12);
        GameObject carried = f.Give("dagger", 2);

        f.Actor.Wear(worn, WearSlots.Wield);

        Assert.Contains(
            "looks worse than",
            f.Run("compare dagger"),
            StringComparison.Ordinal);
        Assert.NotNull(carried);
    }

    [Fact]
    public void Compare_WithNothingWorn_SaysSo()
    {
        Fixture f = Setup();

        f.Give("sword", 12);

        Assert.Contains(
            CompareCommand.NothingComparableLine,
            f.Run("compare sword"),
            StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------- heal

    [Fact]
    public void Heal_WithoutAHealer_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains(ServiceCommands.NoShopkeeperLine, f.Run("heal"), StringComparison.Ordinal);
    }

    [Fact]
    public void Heal_WithNoArgument_ShowsThePriceList()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsHealer, "healer");

        string text = f.Run("heal");

        Assert.Contains("cure light wounds", text, StringComparison.Ordinal);
        Assert.Contains("Type heal <type> to be healed.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Heal_AnUnknownService_PointsAtTheList()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsHealer, "healer");

        Assert.Contains(
            "Type 'heal' for a list of spells.",
            f.Run("heal wobble"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Heal_WithoutEnoughMoney_IsRefused()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsHealer, "healer");
        f.Actor.Currency = Currency.FromSilver(100);

        Assert.Contains(
            "You do not have enough gold for my services.",
            f.Run("heal light"),
            StringComparison.Ordinal);
        Assert.Equal(100, f.Actor.Currency.TotalSilver);
    }

    [Fact]
    public void Heal_ChargesThePriceAndMendsTheWounds()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsHealer, "healer", level: 30);
        f.Actor.Currency = Currency.FromSilver(2000);
        f.Actor.Vitals.MaxHit = 500;
        f.Actor.Vitals.Hit = 100;

        f.Run("heal light");

        Assert.True(f.Actor.Currency.TotalSilver < 2000);
        Assert.True(f.Actor.Vitals.Hit > 100);
        Assert.True(f.Actor.Wait > 0);
    }

    [Fact]
    public void Heal_Mana_RaisesTheManaPool()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsHealer, "healer", level: 30);
        f.Actor.Currency = Currency.FromSilver(2000);
        f.Actor.Vitals.MaxMana = 100;
        f.Actor.Vitals.Mana = 10;

        Assert.Contains("A warm", f.Run("heal mana"), StringComparison.Ordinal);
        Assert.True(f.Actor.Vitals.Mana > 10);
    }

    // ----------------------------------------------------------------- repent

    [Fact]
    public void Repent_WithoutAPriest_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains(ServiceCommands.NoShopkeeperLine, f.Run("repent"), StringComparison.Ordinal);
    }

    [Fact]
    public void Repent_WithNoArgument_ShowsThePriceList()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsPriest, "priest");

        string text = f.Run("repent");

        Assert.Contains("Thoth's forgiveness", text, StringComparison.Ordinal);
        Assert.Contains("Type repent <type> to be forgiven.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Repent_Align_PushesAlignmentTowardGood()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsPriest, "priest");
        f.Actor.Currency = Currency.FromSilver(5000);
        f.Actor.Alignment = -400;

        Assert.Contains("Belan's anger", f.Run("repent align"), StringComparison.Ordinal);
        Assert.Equal(-400 + ServiceCommands.AlignmentStep, f.Actor.Alignment);
    }

    [Fact]
    public void Repent_Align_CapsAtAThousand()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsPriest, "priest");
        f.Actor.Currency = Currency.FromSilver(5000);
        f.Actor.Alignment = 950;

        f.Run("repent align");

        Assert.Equal(1000, f.Actor.Alignment);
    }

    [Fact]
    public void Repent_A_PrayerIsRefusedToTheWicked()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsPriest, "priest");
        f.Actor.Currency = Currency.FromSilver(5000);
        f.Actor.Alignment = -100;

        Assert.Contains(
            "does not protect the evil at heart",
            f.Run("repent bless"),
            StringComparison.Ordinal);
        Assert.Equal(5000, f.Actor.Currency.TotalSilver);
    }

    [Fact]
    public void Repent_Bless_TakesThePriceAndGrantsTheAffect()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsPriest, "priest", level: 30);
        f.Actor.Currency = Currency.FromSilver(5000);
        f.Actor.Alignment = 500;

        f.Run("repent bless");

        Assert.Equal(5000 - 2000, f.Actor.Currency.TotalSilver);
        Assert.NotEmpty(f.Actor.Affects);
    }

    [Fact]
    public void Repent_Voodoo_ChargesAFifthAndFindsNoDolls()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsPriest, "priest");
        f.Actor.Currency = Currency.FromSilver(20000);

        Assert.Contains(
            "couldn't find any voodoo dolls",
            f.Run("repent voodoo"),
            StringComparison.Ordinal);
        Assert.Equal(20000 - 2000, f.Actor.Currency.TotalSilver);
    }

    // ------------------------------------------------------------------ curse

    [Fact]
    public void Curse_WithoutASatanist_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains(ServiceCommands.NoShopkeeperLine, f.Run("curse"), StringComparison.Ordinal);
    }

    [Fact]
    public void Curse_WithNoArgument_ShowsThePriceList()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsSatan, "satanist");

        Assert.Contains("Belan's favor", f.Run("curse"), StringComparison.Ordinal);
    }

    [Fact]
    public void Curse_Align_PushesAlignmentTowardEvil()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsSatan, "satanist");
        f.Actor.Currency = Currency.FromSilver(5000);
        f.Actor.Alignment = 400;

        Assert.Contains("Thoth's anger", f.Run("curse align"), StringComparison.Ordinal);
        Assert.Equal(400 - ServiceCommands.AlignmentStep, f.Actor.Alignment);
    }

    [Fact]
    public void Curse_APrayerIsRefusedToThePure()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsSatan, "satanist");
        f.Actor.Currency = Currency.FromSilver(5000);
        f.Actor.Alignment = 100;

        Assert.Contains(
            "does not protect the pure of heart",
            f.Run("curse sanctuary"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Curse_CountsGoldAndSilverButNotPlatinum()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsSatan, "satanist");
        f.Actor.Currency = new Currency(1, 0, 0);
        f.Actor.Alignment = -500;

        // The source compares the price against gold and silver only, so a purse of
        // one platinum buys nothing from Belan even though it is worth ten thousand.
        Assert.Contains(
            "You do not have enough gold for my services.",
            f.Run("curse sanctuary"),
            StringComparison.Ordinal);
        Assert.Equal(1, f.Actor.Currency.Platinum);
    }

    // -------------------------------------------------------------------- hit

    [Fact]
    public void Hit_IsTheKillVerbUnderAnotherName()
    {
        Fixture f = Setup();
        Character victim = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        f.Run("hit guard");

        Assert.Same(victim, f.Actor.Fighting);
        Assert.Same(f.Actor, victim.Fighting);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3301));
        Room here = world.GetRoom(3301)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", here, level: 20);

        actor.Vitals.MaxHit = 100;
        actor.Vitals.Hit = 100;
        actor.Vitals.MaxMove = 100;
        actor.Vitals.Move = 100;

        return new Fixture(world, here, actor);
    }

    private sealed class Fixture(MudWorld world, Room here, Character actor)
    {
        public MudWorld World { get; } = world;

        public Room Here { get; } = here;

        public Character Actor { get; } = actor;

        public RecordingSink Sink { get; } = new();

        public GameObject Give(string name, int dice, int itemType = ItemTypes.Weapon)
        {
            ObjectData prototype = new()
            {
                Vnum = 5900 + World.GameObjects.Count,
                Name = name,
                ShortDescription = "a " + name,
                Description = "",
                ItemType = itemType,
                WearFlags = WearFlags.Take | WearFlags.Wield,
                Weight = 1,
                Level = 1,
                Cost = 10,
                Value = [1, 1, dice, 1, 0],
            };

            World.AddObjectPrototype(prototype);

            GameObject item = GameObject.FromPrototype(prototype);

            World.AddGameObject(item);
            Actor.AddCarried(item);

            return item;
        }

        public Character Shopkeeper(ActFlags flag, string shortDescription, int level = 20)
        {
            Character shopkeeper = CommandFixtures.CreateMobile(World, "keeper", shortDescription, Here);

            shopkeeper.Act |= flag;
            shopkeeper.Level = level;
            shopkeeper.Vitals.MaxHit = 100;
            shopkeeper.Vitals.Hit = 100;

            return shopkeeper;
        }

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
