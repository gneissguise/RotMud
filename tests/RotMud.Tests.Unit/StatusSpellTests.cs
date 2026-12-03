using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Commands.World;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The status cohort: the cures, the detection spells, the light and movement buffs,
/// invisibility, the two protections, and the three spells that put a disease, a poison, or a
/// blindness on somebody, plus the plague tick that damages, weakens, and spreads it.
/// </summary>
/// <remarks>
/// The scripted generator returns one value for every draw, so a roll above the saving-throw
/// chance is used for "the spell gets through" and a roll below it for "the victim saves". A
/// level twenty caster against a level ten victim leaves a five percent save, which is why ten
/// is enough to land a spell and zero is enough to shrug it off.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class StatusSpellTests
{
    [Fact]
    public void Find_ResolvesEveryStatusSpell()
    {
        int[] slots =
        [
            SpellSlots.CureCritical,
            SpellSlots.CureBlindness,
            SpellSlots.CureDisease,
            SpellSlots.CurePoison,
            SpellSlots.DetectEvil,
            SpellSlots.DetectGood,
            SpellSlots.DetectHidden,
            SpellSlots.DetectInvis,
            SpellSlots.DetectMagic,
            SpellSlots.DetectPoison,
            SpellSlots.Infravision,
            SpellSlots.Fly,
            SpellSlots.GiantStrength,
            SpellSlots.Haste,
            SpellSlots.Refresh,
            SpellSlots.Invisibility,
            SpellSlots.MassInvisibility,
            SpellSlots.ProtectionEvil,
            SpellSlots.ProtectionGood,
            SpellSlots.Blindness,
            SpellSlots.Poison,
            SpellSlots.Plague,
        ];

        Assert.All(slots, slot =>
        {
            Assert.True(slot > 0);
            Assert.NotNull(Spells.Find(slot));
        });
    }

    [Fact]
    public void CureCritical_HealsThreeToTwentyFourAndTheLevel()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();
        victim.Vitals.MaxHit = 200;
        victim.Vitals.Hit = 100;

        Spells.CureCritical(context, SpellSlots.CureCritical, 20, caster, victim, null);

        Assert.True(victim.Vitals.Hit > 100);
        Assert.Contains("You feel better!", sink.TextFor(victim));
        Assert.Contains("Ok.", sink.TextFor(caster));
    }

    [Fact]
    public void CureBlindness_StripsTheBlindness()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();

        AffectEngine.Add(victim, Blindness(10));

        Spells.CureBlindness(context, SpellSlots.CureBlindness, 20, caster, victim, null);

        Assert.False(AffectEngine.IsAffected(victim, SpellSlots.Blindness));
        Assert.Contains("Your vision returns!", sink.TextFor(victim));
    }

    [Fact]
    public void CureBlindness_WhenNotBlind_SaysSo()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();

        Spells.CureBlindness(context, SpellSlots.CureBlindness, 20, caster, victim, null);

        Assert.Contains("Victim doesn't appear to be blinded.", sink.TextFor(caster));
    }

    [Fact]
    public void CureBlindness_OnSelfSaysYouArentBlind()
    {
        (_, Character caster, _, RecordingSink sink, SpellContext context) = Setup();

        Spells.CureBlindness(context, SpellSlots.CureBlindness, 20, caster, caster, null);

        Assert.Contains("You aren't blind.", sink.TextFor(caster));
    }

    [Fact]
    public void CureDisease_StripsThePlague()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Plague,
            Level = 10,
            Duration = 5,
            Location = ApplyLocations.Strength,
            Modifier = -5,
            BitVector = (ulong)AffectedBy.Plague,
        });

        Spells.CureDisease(context, SpellSlots.CureDisease, 20, caster, victim, null);

        Assert.False(AffectEngine.IsAffected(victim, SpellSlots.Plague));
        Assert.Contains("Your sores vanish.", sink.TextFor(victim));
    }

    [Fact]
    public void CurePoison_StripsThePoison()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Poison,
            Level = 10,
            Duration = 5,
            Location = ApplyLocations.Strength,
            Modifier = -2,
            BitVector = (ulong)AffectedBy.Poison,
        });

        Spells.CurePoison(context, SpellSlots.CurePoison, 20, caster, victim, null);

        Assert.False(AffectEngine.IsAffected(victim, SpellSlots.Poison));
        Assert.Contains("A warm feeling runs through your body.", sink.TextFor(victim));
    }

    [Fact]
    public void CurePoison_WhenTheDispelFails_SaysSpellFailed()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup(roll: 0);

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Poison,
            Level = 10,
            Duration = 5,
            Location = ApplyLocations.Strength,
            Modifier = -2,
            BitVector = (ulong)AffectedBy.Poison,
        });

        Spells.CurePoison(context, SpellSlots.CurePoison, 20, caster, victim, null);

        Assert.True(AffectEngine.IsAffected(victim, SpellSlots.Poison));
        Assert.Contains("Spell failed.", sink.TextFor(caster));
    }

    [Theory]
    [InlineData(nameof(Spells.DetectEvil))]
    [InlineData(nameof(Spells.DetectGood))]
    [InlineData(nameof(Spells.DetectHidden))]
    [InlineData(nameof(Spells.DetectInvis))]
    [InlineData(nameof(Spells.DetectMagic))]
    public void Detection_SetsItsBitForACastLevelOfHours(string spell)
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();
        int slot = SlotFor(spell);
        AffectedBy bit = BitFor(spell);

        Cast(spell, context, caster, victim, slot, 18);

        Assert.True((victim.AffectedBy & bit) != 0);
        Assert.Equal(18, AffectEngine.Find(victim, slot)!.Duration);

        // Four of the five say the same sentence; detect hidden words it its own way.
        string expected = spell == nameof(Spells.DetectHidden)
            ? "Your awareness improves."
            : "Your eyes tingle.";

        Assert.Contains(expected, sink.TextFor(victim));
    }

    [Fact]
    public void DetectEvil_Twice_SaysAlready()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();

        Cast(nameof(Spells.DetectEvil), context, caster, victim, SpellSlots.DetectEvil, 18);
        Cast(nameof(Spells.DetectEvil), context, caster, victim, SpellSlots.DetectEvil, 18);

        Assert.Contains("Victim can already detect evil.", sink.TextFor(caster));
    }

    [Fact]
    public void Infravision_LastsTwoHoursALevel()
    {
        (_, Character caster, Character victim, _, SpellContext context) = Setup();

        Spells.Infravision(context, SpellSlots.Infravision, 10, caster, victim, null);

        Assert.True((victim.AffectedBy & AffectedBy.Infrared) != 0);
        Assert.Equal(20, AffectEngine.Find(victim, SpellSlots.Infravision)!.Duration);
    }

    [Fact]
    public void Fly_KeepsTheTargetAirborne()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();

        Spells.Fly(context, SpellSlots.Fly, 10, caster, victim, null);

        Assert.True((victim.AffectedBy & AffectedBy.Flying) != 0);
        Assert.Contains("Your feet rise off the ground.", sink.TextFor(victim));
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(18, 2)]
    [InlineData(25, 3)]
    [InlineData(32, 4)]
    public void GiantStrength_FollowsTheLevelLadder(int level, int expected)
    {
        (_, Character caster, Character victim, _, SpellContext context) = Setup();

        Spells.GiantStrength(context, SpellSlots.GiantStrength, level, caster, victim, null);

        Affect affect = AffectEngine.Find(victim, SpellSlots.GiantStrength)!;

        Assert.Equal(ApplyLocations.Strength, affect.Location);
        Assert.Equal(expected, affect.Modifier);
    }

    [Fact]
    public void Haste_HalvesTheDurationOnTheCaster()
    {
        (_, Character caster, Character victim, _, SpellContext context) = Setup();

        Spells.Haste(context, SpellSlots.Haste, 20, caster, caster, null);
        Spells.Haste(context, SpellSlots.Haste, 20, caster, victim, null);

        Assert.Equal(10, AffectEngine.Find(caster, SpellSlots.Haste)!.Duration);
        Assert.Equal(5, AffectEngine.Find(victim, SpellSlots.Haste)!.Duration);
        Assert.True((victim.AffectedBy & AffectedBy.Haste) != 0);
    }

    [Fact]
    public void Haste_RefusesACharacterWhoIsAlreadyFast()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();
        victim.Offense |= OffenseFlags.Fast;

        Spells.Haste(context, SpellSlots.Haste, 20, caster, victim, null);

        Assert.False(AffectEngine.IsAffected(victim, SpellSlots.Haste));
        Assert.Contains("is already moving as fast as", sink.TextFor(caster));
    }

    [Fact]
    public void Refresh_FillsTheMovementPool()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();
        victim.Vitals.MaxMove = 100;
        victim.Vitals.Move = 20;

        Spells.Refresh(context, SpellSlots.Refresh, 100, caster, victim, null);

        Assert.Equal(100, victim.Vitals.Move);
        Assert.Contains("You feel fully refreshed!", sink.TextFor(victim));
    }

    [Fact]
    public void Refresh_PartiallyRefreshedSaysLessTired()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();
        victim.Vitals.MaxMove = 100;
        victim.Vitals.Move = 20;

        Spells.Refresh(context, SpellSlots.Refresh, 30, caster, victim, null);

        Assert.Equal(50, victim.Vitals.Move);
        Assert.Contains("You feel less tired.", sink.TextFor(victim));
    }

    [Fact]
    public void Invisibility_HidesTheTargetForTwelveHoursPlusTheLevel()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();

        Spells.Invisibility(context, SpellSlots.Invisibility, 20, caster, victim, null);

        Assert.True((victim.ShieldedBy & ShieldFlags.Invisible) != 0);
        Assert.Equal(32, AffectEngine.Find(victim, SpellSlots.Invisibility)!.Duration);
        Assert.Contains("You fade out of existence.", sink.TextFor(victim));
    }

    [Fact]
    public void Invisibility_OnAnObjectSetsItsFlag()
    {
        (MudWorld world, Character caster, _, RecordingSink sink, SpellContext context) = Setup();
        GameObject rock = Item(world, 3210, ItemTypes.Treasure);
        rock.MoveToRoom(caster.InRoom!);

        Spells.Invisibility(context, SpellSlots.Invisibility, 20, caster, null, rock);

        Assert.True((rock.ExtraFlags & ExtraFlags.Invis) != 0);
        Assert.Contains("A trinket fades out of sight.", sink.TextFor(caster));
    }

    [Fact]
    public void MassInvisibility_HidesTheCaster()
    {
        (_, Character caster, _, _, SpellContext context) = Setup();

        Spells.MassInvisibility(context, SpellSlots.MassInvisibility, 20, caster, null, null);

        Assert.True((caster.ShieldedBy & ShieldFlags.Invisible) != 0);
        Assert.Equal(24, AffectEngine.Find(caster, SpellSlots.MassInvisibility)!.Duration);
    }

    [Fact]
    public void ProtectionEvil_SetsTheShield()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();

        Spells.ProtectionEvil(context, SpellSlots.ProtectionEvil, 20, caster, victim, null);

        Assert.True((victim.ShieldedBy & ShieldFlags.ProtectEvil) != 0);
        Assert.Contains("You feel holy and pure.", sink.TextFor(victim));
    }

    [Fact]
    public void ProtectionGood_RefusesADifferentProtection()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup();

        Spells.ProtectionEvil(context, SpellSlots.ProtectionEvil, 20, caster, victim, null);
        Spells.ProtectionGood(context, SpellSlots.ProtectionGood, 20, caster, victim, null);

        Assert.True((victim.ShieldedBy & ShieldFlags.ProtectGood) == 0);
        Assert.Contains("Victim is already protected.", sink.TextFor(caster));
    }

    [Fact]
    public void Blindness_BlindsWhenTheSaveFails()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup(roll: 10);

        Spells.Blindness(context, SpellSlots.Blindness, 20, caster, victim, null);

        Assert.True((victim.AffectedBy & AffectedBy.Blind) != 0);
        Assert.Contains("You are blinded!", sink.TextFor(victim));
    }

    [Fact]
    public void Blindness_DoesNothingWhenTheVictimSaves()
    {
        (_, Character caster, Character victim, _, SpellContext context) = Setup(roll: 0);

        Spells.Blindness(context, SpellSlots.Blindness, 20, caster, victim, null);

        Assert.False((victim.AffectedBy & AffectedBy.Blind) != 0);
    }

    [Fact]
    public void Poison_PoisonsWhenTheSaveFails()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup(roll: 10);

        Spells.Poison(context, SpellSlots.Poison, 20, caster, victim, null);

        Assert.True((victim.AffectedBy & AffectedBy.Poison) != 0);
        Assert.Contains("You feel very sick.", sink.TextFor(victim));
    }

    [Fact]
    public void Poison_AFoodObjectGetsThePoisonFlag()
    {
        (MudWorld world, Character caster, _, RecordingSink sink, SpellContext context) = Setup();
        GameObject bread = Item(world, 3211, ItemTypes.Food, value: [10, 10, 0, 0, 0]);

        Spells.Poison(context, SpellSlots.Poison, 20, caster, null, bread);

        Assert.Equal(1, bread.Value[3]);
        Assert.Contains("A trinket is infused with poisonous vapors.", sink.TextFor(caster));
    }

    [Fact]
    public void Poison_AWeaponIsEnvenomed()
    {
        (MudWorld world, Character caster, _, RecordingSink sink, SpellContext context) = Setup();
        GameObject sword = Item(world, 3212, ItemTypes.Weapon, value: [3, 1, 6, 3, 0]);

        Spells.Poison(context, SpellSlots.Poison, 20, caster, null, sword);

        Assert.True(((WeaponFlags)sword.Value[4] & WeaponFlags.Poison) != 0);
        Assert.Contains("A trinket is coated with deadly venom.", sink.TextFor(caster));
    }

    [Fact]
    public void DetectPoison_ReadsTheFoodFlagBack()
    {
        (MudWorld world, Character caster, _, RecordingSink sink, SpellContext context) = Setup();
        GameObject bread = Item(world, 3211, ItemTypes.Food, value: [10, 10, 0, 1, 0]);

        Spells.DetectPoison(context, SpellSlots.DetectPoison, 20, caster, null, bread);

        Assert.Contains("You smell poisonous fumes.", sink.TextFor(caster));
    }

    [Fact]
    public void Plague_RefusesTheUndead()
    {
        (MudWorld world, Character caster, _, RecordingSink sink, SpellContext context) = Setup(roll: 10);
        Character zombie = CommandFixtures.CreateMobile(world, "zombie", "a zombie", caster.InRoom!);

        zombie.Act |= ActFlags.Undead;

        Spells.Plague(context, SpellSlots.Plague, 20, caster, zombie, null);

        Assert.False(AffectEngine.IsAffected(zombie, SpellSlots.Plague));
        Assert.Contains("zombie seems to be unaffected.", sink.TextFor(caster));
    }

    [Fact]
    public void Plague_StoresThreeQuartersOfTheCastLevelAndDrainsStrength()
    {
        (_, Character caster, Character victim, RecordingSink sink, SpellContext context) = Setup(roll: 10);

        Spells.Plague(context, SpellSlots.Plague, 20, caster, victim, null);

        Affect plague = AffectEngine.Find(victim, SpellSlots.Plague)!;

        Assert.Equal(15, plague.Level);
        Assert.Equal(-5, plague.Modifier);
        Assert.True((victim.AffectedBy & AffectedBy.Plague) != 0);
        Assert.Contains("You scream in agony as plague sores erupt from your skin.", sink.TextFor(victim));
    }

    [Fact]
    public void ApplyPlague_DamagesAndSpendsManaAndMovement()
    {
        (MudWorld world, _, Character victim, RecordingSink sink, _) = Setup(roll: 30);

        victim.Level = 10;
        victim.Vitals.MaxHit = 100;
        victim.Vitals.Hit = 100;
        victim.Vitals.Mana = 100;
        victim.Vitals.Move = 100;

        AffectEngine.Add(victim, Plague(10));

        Fight fight = new(world, sink, new ScriptedRandom(30));
        CommandContext context = new(victim, world, sink, new ScriptedRandom(30));

        Assert.True(AffectPulse.ApplyPlague(context, fight, victim, new ScriptedRandom(30)));

        // A tenth-level plague does one point of damage alive beyond the floor of three.
        Assert.True(victim.Vitals.Hit < 100);
        Assert.Equal(100 - 3, victim.Vitals.Mana);
        Assert.Equal(100 - 3, victim.Vitals.Move);
        Assert.Contains("You writhe in agony from the plague.", sink.TextFor(victim));
    }

    [Fact]
    public void ApplyPlague_SpreadsToALowLevelBystander()
    {
        (MudWorld world, Character caster, Character victim, RecordingSink sink, _) = Setup(roll: 32);

        Character bystander = CommandFixtures.CreatePlayer(world, "Bystander", caster.InRoom!, level: 1);

        AffectEngine.Add(victim, Plague(10));

        Fight fight = new(world, sink, new ScriptedRandom(32));
        CommandContext context = new(victim, world, sink, new ScriptedRandom(32));

        AffectPulse.ApplyPlague(context, fight, victim, new ScriptedRandom(32));

        Assert.True(AffectEngine.IsAffected(bystander, SpellSlots.Plague));
        Assert.Contains("You feel hot and feverish.", sink.TextFor(bystander));
    }

    [Fact]
    public void ApplyPlague_ALevelOneStrainDoesNothing()
    {
        (MudWorld world, _, Character victim, RecordingSink sink, _) = Setup(roll: 30);

        victim.Vitals.MaxHit = 100;
        victim.Vitals.Hit = 100;

        AffectEngine.Add(victim, Plague(1));

        Fight fight = new(world, sink, new ScriptedRandom(30));
        CommandContext context = new(victim, world, sink, new ScriptedRandom(30));

        Assert.True(AffectPulse.ApplyPlague(context, fight, victim, new ScriptedRandom(30)));
        Assert.Equal(100, victim.Vitals.Hit);
    }

    [Fact]
    public void CharUpdate_PlagueWinsOverPoison()
    {
        (MudWorld world, _, Character victim, RecordingSink sink, _) = Setup(roll: 0);

        victim.Vitals.MaxHit = 500;
        victim.Vitals.Hit = 500;
        victim.Vitals.Mana = 500;
        victim.Vitals.Move = 500;

        AffectEngine.Add(victim, Plague(10));
        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Poison,
            Level = 10,
            Duration = 5,
            Location = ApplyLocations.Strength,
            Modifier = -2,
            BitVector = (ulong)AffectedBy.Poison,
        });

        CharUpdate.Tick(world, sink, new ScriptedRandom(0));

        Assert.Contains("You writhe in agony from the plague.", sink.TextFor(victim));
        Assert.DoesNotContain("You shiver and suffer.", sink.TextFor(victim));
    }

    private static void Cast(
        string spell,
        in SpellContext context,
        Character caster,
        Character victim,
        int slot,
        int level)
    {
        SpellRoutine? routine = Spells.Find(slot);

        Assert.NotNull(routine);
        _ = spell;
        routine(context, slot, level, caster, victim, null);
    }

    private static int SlotFor(string spell) => spell switch
    {
        nameof(Spells.DetectEvil) => SpellSlots.DetectEvil,
        nameof(Spells.DetectGood) => SpellSlots.DetectGood,
        nameof(Spells.DetectHidden) => SpellSlots.DetectHidden,
        nameof(Spells.DetectInvis) => SpellSlots.DetectInvis,
        _ => SpellSlots.DetectMagic,
    };

    private static AffectedBy BitFor(string spell) => spell switch
    {
        nameof(Spells.DetectEvil) => AffectedBy.DetectEvil,
        nameof(Spells.DetectGood) => AffectedBy.DetectGood,
        nameof(Spells.DetectHidden) => AffectedBy.DetectHidden,
        nameof(Spells.DetectInvis) => AffectedBy.DetectInvis,
        _ => AffectedBy.DetectMagic,
    };

    private static Affect Blindness(int level) => new()
    {
        Where = AffectWhere.Affects,
        Type = SpellSlots.Blindness,
        Level = level,
        Duration = 1 + level,
        Location = ApplyLocations.HitRoll,
        Modifier = -4,
        BitVector = (ulong)AffectedBy.Blind,
    };

    private static Affect Plague(int level) => new()
    {
        Where = AffectWhere.Affects,
        Type = SpellSlots.Plague,
        Level = level,
        Duration = 5,
        Location = ApplyLocations.Strength,
        Modifier = -5,
        BitVector = (ulong)AffectedBy.Plague,
    };

    private static GameObject Item(
        MudWorld world,
        int vnum,
        int itemType,
        int[]? value = null)
    {
        ObjectData prototype = new()
        {
            Vnum = vnum,
            Name = "trinket",
            ShortDescription = "a trinket",
            Description = "",
            ItemType = itemType,
            WearFlags = WearFlags.Take,
            Level = 1,
            Value = value ?? [0, 0, 0, 0, 0],
        };

        GameObject item = new(prototype);

        world.AddGameObject(item);

        return item;
    }

    private static (MudWorld World, Character Caster, Character Victim, RecordingSink Sink, SpellContext Context)
        Setup(int roll = 10)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character caster = CommandFixtures.CreatePlayer(world, "Caster", room, level: 20);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);
        RecordingSink sink = new();
        ScriptedRandom random = new(roll);

        return (world, caster, victim, sink, new SpellContext(world, sink, random, new Fight(world, sink, random)));
    }
}
