using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Tests.Unit;

/// <summary>
/// The <c>transport</c> row: the <c>TAR_OBJ_TRAN</c> branch of <c>do_cast</c>, where the object
/// moves instead of the caster.
/// </summary>
/// <remarks>
/// Every case runs the real command, because the branch lives in the target switch rather than in
/// a spell routine: the mana, the lag, and the three lines a room sees are all part of what is
/// under test. The recipient stands in another room, which is the point of the spell.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class TransportSpellTests
{
    private const int CasterRoom = 3001;
    private const int FarRoom = 3002;

    private const int GemVnum = 3500;
    private const int RockVnum = 3501;
    private const int BladeVnum = 3502;
    private const int FillerVnum = 3510;

    private const int Success = 0;
    private const int Failure = 99;

    [Fact]
    public void Transport_WithoutAnObject_AsksWhatToSend()
    {
        Fixture f = Setup();

        Assert.Contains("Transport what to whom?", Run(f, "cast transport"));
    }

    [Fact]
    public void Transport_WithoutARecipient_AsksWhoItGoesTo()
    {
        Fixture f = Setup();

        Assert.Contains("Transport it to whom?", Run(f, "cast transport gem"));
    }

    [Fact]
    public void Transport_AnUncarriedObject_SaysTheCasterDoesNotHaveIt()
    {
        Fixture f = Setup();

        Assert.Contains(
            "You are not carrying that.",
            Run(f, "cast transport sword receiver"));
    }

    [Fact]
    public void Transport_ToAMobile_SaysTheyArentHere()
    {
        Fixture f = Setup();
        CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Caster.InRoom!);

        Assert.Contains(
            "They aren't here.",
            Run(f, "cast transport gem guard"));
    }

    [Fact]
    public void Transport_WithoutEnoughMana_Refuses()
    {
        Fixture f = Setup();
        f.Caster.Vitals.Mana = 0;

        Assert.Contains(
            "You don't have enough mana.",
            Run(f, "cast transport gem receiver"));
        Assert.Same(f.Gem, f.Caster.Carrying);
    }

    [Fact]
    public void Transport_AWornObject_IsNotCarried()
    {
        Fixture f = Setup();
        f.Caster.SetWearLoc(f.Gem, WearSlots.Hold);

        // get_obj_carry skips equipped objects, so the source never reaches its own
        // wear_loc check and answers that the gem is not carried.
        Assert.Contains("You are not carrying that.", Run(f, "cast transport gem receiver"));
    }

    [Fact]
    public void Transport_ToARecipientWhoRefusedTransport_SaysTheyDoNotWantIt()
    {
        Fixture f = Setup();
        f.Recipient.Act |= (ActFlags)PlayerFlags.NoTran;

        Assert.Contains(
            "They don't want it.",
            Run(f, "cast transport gem receiver"));
        Assert.Same(f.Gem, f.Caster.Carrying);
    }

    [Fact]
    public void Transport_ToSomebodyWhoseHandsAreFull_SaysSo()
    {
        Fixture f = Setup();
        ObjectData filler = Prototype(FillerVnum, "pebble stone", "a pebble");

        for (int i = 0; i < f.Recipient.CarryCapacityNumber; i++)
        {
            f.Recipient.AddCarried(Spawn(f.World, filler));
        }

        string text = Run(f, "cast transport gem receiver");

        Assert.Contains("hands full.", text);
        Assert.Same(f.Gem, f.Caster.Carrying);
    }

    [Fact]
    public void Transport_ToSomebodyAlreadyOverloaded_SaysTheWeightIsTooMuch()
    {
        Fixture f = Setup();
        f.Recipient.AddCarried(Spawn(f.World, Prototype(RockVnum, "boulder rock", "a boulder", weight: 100_000)));

        string text = Run(f, "cast transport gem receiver");

        Assert.Contains("can't carry that much weight.", text);
        Assert.Same(f.Gem, f.Caster.Carrying);
    }

    [Fact]
    public void Transport_AnUndroppableObject_CostsAThirdOfTheMana()
    {
        Fixture f = Setup();
        GameObject cursed = Spawn(
            f.World,
            Prototype(GemVnum, "gem cursed", "a cursed gem", extra: ExtraFlags.NoDrop));

        f.Caster.AddCarried(cursed);
        short before = f.Caster.Vitals.Mana;
        int cost = ManaCost(f);

        Assert.Contains(
            "It seems happy where it is.",
            Run(f, "cast transport cursed receiver"));
        Assert.Equal(before - (cost / 3), f.Caster.Vitals.Mana);
        Assert.Same(cursed, f.Caster.Carrying);
    }

    [Fact]
    public void Transport_AVoodooDoll_IsRefusedBelowTheHeroLevel()
    {
        Fixture f = Setup();
        GameObject doll = Spawn(
            f.World,
            Prototype(ObjectVnums.Voodoo, "doll voodoo", "a voodoo doll"));

        f.Caster.AddCarried(doll);
        short before = f.Caster.Vitals.Mana;
        int cost = ManaCost(f);

        Assert.Contains(
            "You can't transport voodoo dolls.",
            Run(f, "cast transport doll receiver"));
        Assert.Equal(before - (cost / 3), f.Caster.Vitals.Mana);
        Assert.Same(doll, f.Caster.Carrying);
    }

    [Fact]
    public void Transport_AVoodooDoll_GoesThroughForAnImmortal()
    {
        Fixture f = Setup();
        GameObject doll = Spawn(
            f.World,
            Prototype(ObjectVnums.Voodoo, "doll voodoo", "a voodoo doll"));

        f.Caster.AddCarried(doll);
        f.Caster.Level = Levels.Immortal;

        Run(f, "cast transport doll receiver");

        Assert.Same(doll, f.Recipient.Carrying);
    }

    [Fact]
    public void Transport_AFailedRoll_CostsHalfTheManaAndLeavesTheObject()
    {
        Fixture f = Setup();
        f.Caster.SetLearned(SkillTable.Lookup("transport"), 50);
        short before = f.Caster.Vitals.Mana;
        int cost = ManaCost(f);

        string text = Run(f, "cast transport gem receiver", Failure);

        Assert.Contains("You lost your concentration.", text);
        Assert.Equal(before - (cost / 2), f.Caster.Vitals.Mana);
        Assert.Same(f.Gem, f.Caster.Carrying);
        Assert.Null(f.Recipient.Carrying);
    }

    [Fact]
    public void Transport_TheObject_MovesItAndSaysAllThreeLines()
    {
        Fixture f = Setup();
        short before = f.Caster.Vitals.Mana;
        int cost = ManaCost(f);

        string text = Run(f, "cast transport gem receiver");

        Assert.Same(f.Gem, f.Recipient.Carrying);
        Assert.Null(f.Caster.Carrying);
        Assert.Equal(before - cost, f.Caster.Vitals.Mana);

        Assert.Contains("A ruby glows", text);
        Assert.Contains("then disappears.", text);

        string recipient = f.Sink.TextFor(f.Recipient);
        Assert.Contains("A ruby suddenly appears in your inventory.", recipient);

        string bystander = f.Sink.TextFor(f.Bystander);
        Assert.Contains("glows", bystander);
        Assert.Contains("disappears from Tester's inventory.", bystander);
    }

    [Fact]
    public void Transport_AForcedPiece_DressesTheRecipient()
    {
        Fixture f = Setup();
        GameObject blade = Spawn(
            f.World,
            Prototype(
                BladeVnum,
                "blade short",
                "a short blade",
                ItemTypes.Weapon,
                WearFlags.Take | WearFlags.Wield,
                extra: ExtraFlags.Forced));

        f.Caster.AddCarried(blade);

        Run(f, "cast transport blade receiver");

        Assert.Same(blade, f.Recipient.Carrying);
        Assert.NotEqual(WearSlots.None, blade.WearLoc);
    }

    /// <summary>One ready world: a caster holding a gem, a recipient in another room, a witness.</summary>
    private sealed record Fixture(
        MudWorld World,
        Character Caster,
        Character Recipient,
        Character Bystander,
        RecordingSink Sink,
        GameObject Gem);

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(CasterRoom),
            CommandFixtures.CreateRoomData(FarRoom));

        Room here = world.GetRoom(CasterRoom)!;
        Room there = world.GetRoom(FarRoom)!;

        Character caster = CommandFixtures.CreatePlayer(world, "Tester", here, level: 30);
        caster.Class = 0;
        caster.Vitals.MaxMana = 500;
        caster.Vitals.Mana = 500;
        caster.SetLearned(SkillTable.Lookup("transport"), 100);

        Character recipient = CommandFixtures.CreatePlayer(world, "Receiver", there, level: 10);
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", here);

        GameObject gem = Spawn(world, Prototype(GemVnum, "gem ruby", "a ruby"));
        caster.AddCarried(gem);

        return new Fixture(world, caster, recipient, bystander, new RecordingSink(), gem);
    }

    private static ObjectData Prototype(
        int vnum,
        string name,
        string shortDescription,
        int itemType = ItemTypes.Treasure,
        WearFlags wear = WearFlags.Take,
        int weight = 1,
        ExtraFlags extra = ExtraFlags.None) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = "Something is here.",
            ItemType = itemType,
            WearFlags = wear,
            Weight = weight,
            Level = 1,
            ExtraFlags = extra,
            Value = new int[ObjectData.ValueCount],
        };

    private static GameObject Spawn(MudWorld world, ObjectData prototype)
    {
        GameObject item = GameObject.FromPrototype(prototype);
        world.AddGameObject(item);
        return item;
    }

    private static string Run(Fixture f, string line, int roll = Success)
    {
        new Interpreter().Execute(
            new CommandContext(f.Caster, f.World, f.Sink, new ScriptedRandom(roll)),
            line);

        return f.Sink.Text;
    }

    private static int ManaCost(Fixture f)
    {
        int skill = SkillTable.Lookup("transport");

        return SpellSave.ManaCost(
            SkillTable.MinimumManaOf(skill),
            f.Caster.Level,
            SkillTable.LevelOf(skill, f.Caster.Class));
    }
}
