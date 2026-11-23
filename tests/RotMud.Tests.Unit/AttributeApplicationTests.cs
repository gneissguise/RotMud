using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The three attribute columns <c>merc.h:2178</c> folds into combat: <c>str_app[].tohit</c>
/// through <c>GET_HITROLL</c>, <c>str_app[].todam</c> through <c>GET_DAMROLL</c>, and
/// <c>dex_app[].defensive</c> through <c>GET_AC</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class AttributeApplicationTests
{
    [Fact]
    public void HitRollBonus_CarriesTheWholeToHitColumn()
    {
        int[] expected =
        [
            -5, -5, -3, -3, -2, -2, -1, -1, 0, 0, 0, 0, 0, 0,
            0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6,
        ];

        // Rows 0 to 2 are unreachable in the source too: get_curr_stat floors at 3.
        for (int strength = Stats.Minimum; strength <= AttributeTables.Maximum; strength++)
        {
            Assert.Equal(expected[strength], AttributeTables.HitRollBonus(strength));
        }
    }

    [Fact]
    public void DamageRollBonus_CarriesTheWholeToDamColumn()
    {
        int[] expected =
        [
            -4, -4, -2, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0,
            1, 1, 2, 3, 3, 4, 5, 6, 6, 7, 8, 9,
        ];

        for (int strength = Stats.Minimum; strength <= AttributeTables.Maximum; strength++)
        {
            Assert.Equal(expected[strength], AttributeTables.DamageRollBonus(strength));
        }
    }

    [Fact]
    public void DefensiveBonus_CarriesTheWholeDexAppColumn()
    {
        int[] expected =
        [
            60, 50, 50, 40, 30, 20, 10, 0, 0, 0, 0, 0, 0, 0,
            0, -10, -15, -20, -30, -40, -50, -60, -75, -90, -105, -120,
        ];

        for (int dexterity = Stats.Minimum; dexterity <= AttributeTables.Maximum; dexterity++)
        {
            Assert.Equal(expected[dexterity], AttributeTables.DefensiveBonus(dexterity));
        }
    }

    [Fact]
    public void TheTables_AreClampedOutsideTheirRange()
    {
        Assert.Equal(-3, AttributeTables.HitRollBonus(0));
        Assert.Equal(6, AttributeTables.HitRollBonus(30));
        Assert.Equal(-1, AttributeTables.DamageRollBonus(0));
        Assert.Equal(9, AttributeTables.DamageRollBonus(30));
        Assert.Equal(40, AttributeTables.DefensiveBonus(0));
        Assert.Equal(-120, AttributeTables.DefensiveBonus(30));
    }

    [Fact]
    public void HitRoll_AddsStrengthToTheCharactersOwnRoll()
    {
        Character warrior = Mobile(Stats.Strength, 25);
        warrior.HitRoll = 4;

        Assert.Equal(10, CombatMath.HitRoll(warrior));
    }

    [Fact]
    public void HitRoll_PenalisesWeaknessAndLeavesThirteenAlone()
    {
        Character weak = Mobile(Stats.Strength, 3);
        Character plain = Mobile(Stats.Strength, 13);

        Assert.Equal(-3, CombatMath.HitRoll(weak));
        Assert.Equal(0, CombatMath.HitRoll(plain));
    }

    [Fact]
    public void DamRoll_AddsStrengthToTheCharactersOwnRoll()
    {
        Character warrior = Mobile(Stats.Strength, 25);
        warrior.DamRoll = 7;

        Assert.Equal(16, CombatMath.DamRoll(warrior));
    }

    [Fact]
    public void DamRoll_PenalisesWeaknessAndLeavesThirteenAlone()
    {
        Character weak = Mobile(Stats.Strength, 3);
        Character plain = Mobile(Stats.Strength, 13);

        Assert.Equal(-1, CombatMath.DamRoll(weak));
        Assert.Equal(0, CombatMath.DamRoll(plain));
    }

    [Fact]
    public void TheRolls_ReadTheEffectiveAttributeNotThePermanentOne()
    {
        Character warrior = Mobile(Stats.Strength, 13);
        warrior.ModStats[Stats.Strength] = 12;

        Assert.Equal(6, CombatMath.HitRoll(warrior));
        Assert.Equal(9, CombatMath.DamRoll(warrior));
    }

    [Fact]
    public void ArmorRating_AddsTheDexterityTermToEverySlot()
    {
        Character nimble = Mobile(Stats.Dexterity, 25);
        nimble.ArmorClass = [10, 20, 30, 40];

        Assert.Equal(10 - 120, CombatMath.ArmorRating(nimble, CombatMath.ArmorPierce));
        Assert.Equal(20 - 120, CombatMath.ArmorRating(nimble, CombatMath.ArmorBash));
        Assert.Equal(30 - 120, CombatMath.ArmorRating(nimble, CombatMath.ArmorSlash));
        Assert.Equal(40 - 120, CombatMath.ArmorRating(nimble, CombatMath.ArmorExotic));
    }

    [Fact]
    public void ArmorRating_LeavesThirteenAlone()
    {
        Character plain = Mobile(Stats.Dexterity, 13);
        plain.ArmorClass = [10, 20, 30, 40];

        Assert.Equal(100, CombatMath.ArmorTotal(plain));
    }

    [Fact]
    public void ArmorRating_DropsTheDexterityTermWhenTheVictimSleeps()
    {
        Character sleeper = Mobile(Stats.Dexterity, 25);
        sleeper.ArmorClass = [10, 20, 30, 40];
        sleeper.Position = Positions.Sleeping;

        Assert.Equal(10, CombatMath.ArmorRating(sleeper, CombatMath.ArmorPierce));
    }

    [Fact]
    public void ArmorRating_AddsBeforeTheCallerDivides()
    {
        // GET_AC is (armor + dex) and only then / 10 in one_hit, so a clumsy character's -5
        // armour and a 40 point reflex penalty truncate once, to 3, not twice to 4.
        Character clumsy = Mobile(Stats.Dexterity, 3);
        clumsy.ArmorClass = [-5, -5, -5, -5];

        Assert.Equal(35, CombatMath.ArmorRating(clumsy, CombatMath.ArmorPierce));
        Assert.Equal(3, CombatMath.ArmorRating(clumsy, CombatMath.ArmorPierce) / 10);
    }

    [Fact]
    public void ArmorTotal_CountsTheDexterityTermFourTimes()
    {
        // do_consider writes the four GET_AC terms out by hand, so the reflex penalty is
        // counted once per slot. That is the source's arithmetic.
        Character agile = Mobile(Stats.Dexterity, 25);
        agile.ArmorClass = [10, 20, 30, 40];

        Assert.Equal(100 - (4 * 120), CombatMath.ArmorTotal(agile));
    }

    private static Character Mobile(int stat, int value)
    {
        Character character = new(1, "tester")
        {
            Act = ActFlags.IsNpc,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        character.PermStats[stat] = value;
        return character;
    }
}
