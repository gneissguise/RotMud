using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The three elemental shields and the reflection they give a character who is struck.
/// </summary>
/// <remarks>
/// The reflection lives at the end of <c>one_hit</c>, so these cases drive a real blow with a
/// scripted generator: a roll of nineteen is a guaranteed hit, and every later draw of the same
/// value keeps the reflected damage a fact rather than a lottery.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ShieldSpellTests
{
    [Fact]
    public void Find_ResolvesEveryShieldSpell()
    {
        int[] slots = [SpellSlots.IceShield, SpellSlots.FireShield, SpellSlots.ShockShield];

        Assert.All(slots, slot =>
        {
            Assert.True(slot > 0);
            Assert.NotNull(Spells.Find(slot));
        });
    }

    [Theory]
    [InlineData("ice")]
    [InlineData("fire")]
    [InlineData("shock")]
    public void EachShield_SetsItsOwnBit(string kind)
    {
        (_, Character caster, Character victim, SpellContext context) = Setup();

        Cast(kind, context, caster, victim, level: 20);

        Assert.NotEqual(0UL, (ulong)(victim.ShieldedBy & ShieldOf(kind)));
        Assert.True(AffectEngine.IsAffected(victim, SlotOf(kind)));
        Assert.Equal(3, AffectEngine.Find(victim, SlotOf(kind))!.Duration);
    }

    [Theory]
    [InlineData("ice")]
    [InlineData("fire")]
    [InlineData("shock")]
    public void EachShield_RefusesAMonster(string kind)
    {
        (MudWorld world, Character caster, Character _, RecordingSink sink, SpellContext context) =
            Setup(hasSink: true);

        Character monster = CommandFixtures.CreateMobile(world, "monster", "the monster", caster.InRoom!);

        Cast(kind, context, caster, monster, level: 20);

        Assert.Equal(0UL, (ulong)(monster.ShieldedBy & ShieldOf(kind)));
        Assert.Contains("You failed.", sink.TextFor(caster));
    }

    [Fact]
    public void IceShield_SaysSoToACasterWhoAlreadyWearsOne()
    {
        (_, Character caster, Character _, RecordingSink sink, SpellContext context) =
            Setup(hasSink: true);

        Cast("ice", context, caster, caster, level: 20);
        Cast("ice", context, caster, caster, level: 20);

        Assert.Contains("You are already surrounded by an {Cicy{x shield.", sink.TextFor(caster));
    }

    [Fact]
    public void FireShield_AnnouncesItselfToTheRoom()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) =
            Setup(hasSink: true);

        Cast("fire", context, caster, victim, level: 24);

        Assert.Contains("You are surrounded by a {Rfiery{x shield.", sink.TextFor(victim));
        Assert.Contains("surrounded by a {Rfiery{x shield.", sink.TextFor(caster));
    }

    [Theory]
    [InlineData("ice", 13)]
    [InlineData("fire", 18)]
    [InlineData("shock", 23)]
    public void Reflection_HurtsWhoeverStrikesAShieldedVictim(string kind, int expected)
    {
        (MudWorld world, Character caster, Character target, SpellContext context) = Setup();

        _ = caster;
        _ = context;

        Character victim = ToughMobile(world, "victim", target.InRoom!);
        Character attacker = CommandFixtures.CreatePlayer(world, "Attacker", target.InRoom!, level: 20);
        Fight fight = new(world, new RecordingSink(), new ScriptedRandom(19));

        victim.ShieldedBy |= ShieldOf(kind);

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);

        // The scripted generator answers nineteen to every draw, which lands the blow and puts
        // each reflection at the same point of its range: thirteen of the ice shield's five to
        // fifteen, eighteen of the fire shield's ten to twenty, and twenty three of the shock
        // shield's fifteen to twenty five.
        Assert.Equal(attacker.Vitals.MaxHit - expected, attacker.Vitals.Hit);
    }

    [Fact]
    public void Reflection_LeavesAnAttackerWhoWearsTheSameShieldAlone()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character victim = ToughMobile(world, "victim", room);
        Character attacker = CommandFixtures.CreatePlayer(world, "Attacker", room, level: 20);
        Fight fight = new(world, new RecordingSink(), new ScriptedRandom(19));

        victim.ShieldedBy |= ShieldFlags.Fire;
        attacker.ShieldedBy |= ShieldFlags.Fire;

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
        Assert.Equal(attacker.Vitals.MaxHit, attacker.Vitals.Hit);
    }

    [Fact]
    public void Reflection_StaysQuietWhenTheBlowMisses()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character victim = ToughMobile(world, "victim", room);
        Character attacker = CommandFixtures.CreatePlayer(world, "Attacker", room, level: 20);
        Fight fight = new(world, new RecordingSink(), new ScriptedRandom(0));

        victim.ShieldedBy |= ShieldFlags.Shock;

        fight.OneHit(attacker, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.Equal(victim.Vitals.MaxHit, victim.Vitals.Hit);
        Assert.Equal(attacker.Vitals.MaxHit, attacker.Vitals.Hit);
    }

    private static void Cast(string kind, SpellContext context, Character caster, Character victim, int level) =>
        Spells.Find(SlotOf(kind))!(context, SlotOf(kind), level, caster, victim, null);

    private static int SlotOf(string kind) => kind switch
    {
        "ice" => SpellSlots.IceShield,
        "fire" => SpellSlots.FireShield,
        _ => SpellSlots.ShockShield,
    };

    private static ShieldFlags ShieldOf(string kind) => kind switch
    {
        "ice" => ShieldFlags.Ice,
        "fire" => ShieldFlags.Fire,
        _ => ShieldFlags.Shock,
    };

    private static Character ToughMobile(MudWorld world, string name, Room room)
    {
        Character character = CommandFixtures.CreateMobile(world, name, "the " + name, room);
        character.Level = 10;
        character.Vitals.Hit = 500;
        character.Vitals.MaxHit = 500;
        return character;
    }

    private static (MudWorld World, Character Caster, Character Victim, SpellContext Context) Setup()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink _, SpellContext context) =
            Setup(hasSink: false);

        return (world, caster, victim, context);
    }

    private static (
        MudWorld World,
        Character Caster,
        Character Victim,
        RecordingSink Sink,
        SpellContext Context) Setup(bool hasSink)
    {
        _ = hasSink;

        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);
        RecordingSink sink = new();
        ScriptedRandom random = new(19);

        return (world, caster, victim, sink, new SpellContext(world, sink, random, new Fight(world, sink, random)));
    }
}
