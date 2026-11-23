using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Item casting: <c>obj_cast_spell</c> with its target fallbacks and its refusals, and the three
/// verbs that drive it, including the charge accounting and the item destruction.
/// </summary>
/// <remarks>
/// The item skills are learned at a hundred here, which leaves one percent of failure on the
/// source's `20 + skill * 4 / 5` check, so a scripted roll of zero succeeds and a roll of
/// ninety-nine fails.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ItemCastTests
{
    [Fact]
    public void Recite_FiresTheScrollsSpellAndDestroysTheScroll()
    {
        (ItemFixture fixture, Character ch, _) = Recite();
        GameObject scroll = Scroll(fixture, level: 20, SpellSlots.Armor);

        ch.AddCarried(scroll);

        fixture.Run(ch, "recite recall");

        Assert.True(AffectEngine.IsAffected(ch, SpellSlots.Armor));
        Assert.DoesNotContain(scroll, fixture.World.GameObjects);
        Assert.Null(ch.Carrying);
    }

    [Fact]
    public void Recite_MispronouncesOnABadRollAndStillBurnsTheScroll()
    {
        (ItemFixture fixture, Character ch, _) = Recite(roll: 99);
        GameObject scroll = Scroll(fixture, level: 20, SpellSlots.Armor);

        ch.AddCarried(scroll);

        string text = fixture.Run(ch, "recite recall");

        Assert.Contains("You mispronounce a syllable.", text);
        Assert.False(AffectEngine.IsAffected(ch, SpellSlots.Armor));
        Assert.DoesNotContain(scroll, fixture.World.GameObjects);
    }

    [Fact]
    public void Recite_RefusesAnObjectThatIsNotAScroll()
    {
        (ItemFixture fixture, Character ch, _) = Recite();
        GameObject sword = Item(fixture.World, 3302, ItemTypes.Weapon, "sword", "a sword", level: 1);

        ch.AddCarried(sword);

        Assert.Contains("You can recite only scrolls.", fixture.Run(ch, "recite sword"));
    }

    [Fact]
    public void Recite_RefusesAScrollAboveTheReadersLevel()
    {
        (ItemFixture fixture, Character ch, _) = Recite();
        GameObject scroll = Scroll(fixture, level: 50, SpellSlots.Armor);

        ch.AddCarried(scroll);

        Assert.Contains(
            "This scroll is too complex for you to comprehend.",
            fixture.Run(ch, "recite recall"));
    }

    [Fact]
    public void Recite_WithoutTheScroll_SaysSo()
    {
        (ItemFixture fixture, Character ch, _) = Recite();

        Assert.Contains("You do not have that scroll.", fixture.Run(ch, "recite recall"));
    }

    [Fact]
    public void Recite_WhileStunned_Refuses()
    {
        (ItemFixture fixture, Character ch, _) = Recite();
        GameObject scroll = Scroll(fixture, level: 20, SpellSlots.Armor);

        ch.AddCarried(scroll);
        ch.Vitals.Stun = 2;

        Assert.Contains("You're still a little woozy.", fixture.Run(ch, "recite recall"));
    }

    [Fact]
    public void Recite_ABlessedTargetNamesTheVictim()
    {
        (ItemFixture fixture, Character ch, Character mobile) = Recite();
        GameObject scroll = Scroll(fixture, level: 20, SpellSlots.Bless);

        ch.AddCarried(scroll);

        fixture.Run(ch, "recite recall guard");

        Assert.True(AffectEngine.IsAffected(mobile, SpellSlots.Bless));
        Assert.False(AffectEngine.IsAffected(ch, SpellSlots.Bless));
    }

    [Fact]
    public void Zap_FiresTheWandsSpellAndSpendsACharge()
    {
        (ItemFixture fixture, Character ch, Character mobile) = Recite();
        GameObject wand = Held(fixture, 3303, ItemTypes.Wand, "wand", "a wand", charges: 2, SpellSlots.MagicMissile);

        ch.AddCarried(wand);
        ch.Wear(wand, WearSlots.Hold);
        mobile.Vitals.MaxHit = 500;
        mobile.Vitals.Hit = 500;

        fixture.Run(ch, "zap guard");

        Assert.True(mobile.Vitals.Hit < 500);
        Assert.Equal(1, wand.Value[2]);
        Assert.Contains(wand, fixture.World.GameObjects);
    }

    [Fact]
    public void Zap_DestroysTheWandOnItsLastCharge()
    {
        (ItemFixture fixture, Character ch, Character mobile) = Recite();
        GameObject wand = Held(fixture, 3303, ItemTypes.Wand, "wand", "a wand", charges: 1, SpellSlots.MagicMissile);

        ch.AddCarried(wand);
        ch.Wear(wand, WearSlots.Hold);
        mobile.Vitals.MaxHit = 500;
        mobile.Vitals.Hit = 500;

        string text = fixture.Run(ch, "zap guard");

        Assert.DoesNotContain(wand, fixture.World.GameObjects);
        Assert.Contains("Your a wand explodes into fragments.", text);
    }

    [Fact]
    public void Zap_SmokeAndSparksOnABadRollStillSpendsTheCharge()
    {
        (ItemFixture fixture, Character ch, Character mobile) = Recite(roll: 99);
        GameObject wand = Held(fixture, 3303, ItemTypes.Wand, "wand", "a wand", charges: 2, SpellSlots.MagicMissile);

        ch.AddCarried(wand);
        ch.Wear(wand, WearSlots.Hold);
        mobile.Vitals.MaxHit = 500;
        mobile.Vitals.Hit = 500;

        string text = fixture.Run(ch, "zap guard");

        Assert.Equal(500, mobile.Vitals.Hit);
        Assert.Equal(1, wand.Value[2]);
        Assert.Contains("produce only smoke and sparks", text);
    }

    [Fact]
    public void Zap_WithoutATargetOrAFight_AsksForOne()
    {
        (ItemFixture fixture, Character ch, _) = Recite();

        Assert.Contains("Zap whom or what?", fixture.Run(ch, "zap"));
    }

    [Fact]
    public void Zap_RefusesAnObjectThatIsNotAWand()
    {
        (ItemFixture fixture, Character ch, Character mobile) = Recite();
        GameObject staff = Held(fixture, 3304, ItemTypes.Staff, "staff", "a staff", charges: 2, SpellSlots.Bless);

        ch.AddCarried(staff);
        ch.Wear(staff, WearSlots.Hold);

        Assert.Contains("You can zap only with a wand.", fixture.Run(ch, "zap guard"));
        _ = mobile;
    }

    [Fact]
    public void Brandish_HastesEveryPlayerTheSpellCanReach()
    {
        (ItemFixture fixture, Character ch, _) = Recite();
        Character other = CommandFixtures.CreatePlayer(fixture.World, "Ally", ch.InRoom!, level: 10);
        GameObject staff = Held(fixture, 3304, ItemTypes.Staff, "staff", "a staff", charges: 3, SpellSlots.Haste);

        ch.AddCarried(staff);
        ch.Wear(staff, WearSlots.Hold);

        fixture.Run(ch, "brandish");

        Assert.True((ch.AffectedBy & AffectedBy.Haste) != 0);
        Assert.True((other.AffectedBy & AffectedBy.Haste) != 0);
        Assert.Equal(2, staff.Value[2]);
    }

    [Fact]
    public void Brandish_DestroysTheStaffOnItsLastCharge()
    {
        (ItemFixture fixture, Character ch, _) = Recite();
        GameObject staff = Held(fixture, 3304, ItemTypes.Staff, "staff", "a staff", charges: 1, SpellSlots.Haste);

        ch.AddCarried(staff);
        ch.Wear(staff, WearSlots.Hold);

        string text = fixture.Run(ch, "brandish");

        Assert.DoesNotContain(staff, fixture.World.GameObjects);
        Assert.Contains("blazes bright and is gone", text);
    }

    [Fact]
    public void Brandish_WithAnEmptyHand_Refuses()
    {
        (ItemFixture fixture, Character ch, _) = Recite();

        Assert.Contains("You hold nothing in your hand.", fixture.Run(ch, "brandish"));
    }

    [Fact]
    public void ObjCast_FallsBackToTheOpponentForAnOffensiveSpell()
    {
        (ItemFixture fixture, Character ch, Character mobile) = Recite();
        mobile.Vitals.MaxHit = 500;
        mobile.Vitals.Hit = 500;

        ch.StartFighting(mobile);
        mobile.StartFighting(ch);

        ObjCast.Cast(Ambient(fixture, ch), SpellSlots.MagicMissile, 20, ch, null, null);

        Assert.True(mobile.Vitals.Hit < 500);
    }

    [Fact]
    public void ObjCast_RefusesAnOffensiveSpellWithNothingToAttack()
    {
        (ItemFixture fixture, Character ch, _) = Recite();

        ObjCast.Cast(Ambient(fixture, ch), SpellSlots.MagicMissile, 20, ch, null, null);

        Assert.Contains(ObjCast.NoTarget, fixture.Sink.TextFor(ch));
    }

    [Fact]
    public void ObjCast_RefusesInASafeRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(
            3001,
            flags: RoomFlags.Safe));
        Character ch = CommandFixtures.CreatePlayer(world, "Caster", world.GetRoom(3001)!, level: 20);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", world.GetRoom(3001)!);
        RecordingSink sink = new();
        ScriptedRandom random = new(0);

        mobile.Vitals.MaxHit = 500;
        mobile.Vitals.Hit = 500;

        SpellContext spells = new(world, sink, random, new Fight(world, sink, random));

        ObjCast.Cast(spells, SpellSlots.MagicMissile, 20, ch, mobile, null);

        Assert.Equal(500, mobile.Vitals.Hit);
        Assert.Contains(ObjCast.Protected, sink.TextFor(ch));
    }

    [Fact]
    public void ObjCast_IgnoresASkillThatIsNotInTheTable()
    {
        (ItemFixture fixture, Character ch, Character mobile) = Recite();

        mobile.Vitals.MaxHit = 500;
        mobile.Vitals.Hit = 500;

        ObjCast.Cast(Ambient(fixture, ch), -1, 20, ch, mobile, null);

        Assert.Equal(500, mobile.Vitals.Hit);
    }

    private static SpellContext Ambient(ItemFixture fixture, Character ch) =>
        new(fixture.World, fixture.Sink, fixture.Random, new Fight(fixture.World, fixture.Sink, fixture.Random));

    private static (ItemFixture Fixture, Character Character, Character Mobile) Recite(int roll = 0)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character ch = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        ch.SetLearned(SkillTable.Lookup("scrolls"), 100);
        ch.SetLearned(SkillTable.Lookup("staves"), 100);
        ch.SetLearned(SkillTable.Lookup("wands"), 100);

        mobile.Vitals.MaxHit = 500;
        mobile.Vitals.Hit = 500;

        return (new ItemFixture(world, new ScriptedRandom(roll)), ch, mobile);
    }

    private static GameObject Scroll(ItemFixture fixture, int level, int spell) =>
        Item(
            fixture.World,
            3301,
            ItemTypes.Scroll,
            "recall",
            "a scroll of recall",
            level,
            [level, spell, 0, 0, 0]);

    private static GameObject Held(
        ItemFixture fixture,
        int vnum,
        int itemType,
        string name,
        string shortDescription,
        int charges,
        int spell) =>
        Item(fixture.World, vnum, itemType, name, shortDescription, 20, [20, charges, charges, spell, 0]);

    private static GameObject Item(
        MudWorld world,
        int vnum,
        int itemType,
        string name,
        string shortDescription,
        int level = 1,
        int[]? value = null)
    {
        ObjectData prototype = new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = "",
            ItemType = itemType,
            WearFlags = WearFlags.Take | WearFlags.Hold,
            Level = level,
            Value = value ?? [0, 0, 0, 0, 0],
        };

        GameObject item = new(prototype)
        {
            Level = level,
        };

        world.AddGameObject(item);

        return item;
    }

    /// <summary>A world, a scripted generator, and one sink, so a verb can be driven in order.</summary>
    private sealed class ItemFixture(MudWorld world, ScriptedRandom random)
    {
        public MudWorld World { get; } = world;

        public ScriptedRandom Random { get; } = random;

        public RecordingSink Sink { get; } = new();

        /// <summary>Runs one line with this fixture's generator and returns what the actor saw.</summary>
        public string Run(Character ch, string line)
        {
            CommandContext context = new(ch, World, Sink, Random);

            new Interpreter().Execute(context, line);

            return Sink.TextFor(ch);
        }
    }
}
