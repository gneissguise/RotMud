using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Tests.Unit;

/// <summary>
/// The saving throws and the mana formula: the boundaries the source clamps to, and the
/// immunity that skips the roll entirely.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SpellSaveTests
{
    [Fact]
    public void SavesSpell_AnImmunityIsNotARoll()
    {
        Character victim = Player(level: 1);
        victim.Immunity = ImmunityFlags.Fire;

        Assert.True(SpellSave.SavesSpell(99, victim, DamageClass.Fire, new ScriptedRandom(99)));
    }

    [Fact]
    public void SavesSpell_AnEvenMatchSavesBelowFifty()
    {
        Character victim = Player(level: 10);

        // 50 + (10 - 10) * 5 - 0 * 2 = 50, and a roll must be strictly under it.
        Assert.True(SpellSave.SavesSpell(10, victim, DamageClass.Fire, new ScriptedRandom(48)));
        Assert.False(SpellSave.SavesSpell(10, victim, DamageClass.Fire, new ScriptedRandom(49)));
    }

    [Fact]
    public void SavesSpell_ABetterSavingThrowMakesItHarderToSave()
    {
        Character lucky = Player(level: 10);
        Character cursed = Player(level: 10);

        // Bless stores a negative modifier, so a negative throw resists magic more often.
        cursed.SavingThrow = 5;

        Assert.True(SpellSave.SavesSpell(10, cursed, DamageClass.Fire, new ScriptedRandom(38)));
        Assert.False(SpellSave.SavesSpell(10, cursed, DamageClass.Fire, new ScriptedRandom(39)));
        Assert.True(SpellSave.SavesSpell(10, lucky, DamageClass.Fire, new ScriptedRandom(48)));
    }

    [Fact]
    public void SavesSpell_AManaClassLosesATenthOfItsChance()
    {
        Character mage = Player(level: 10);
        mage.Class = 0;

        // 50 * 9 / 10 = 45.
        Assert.True(SpellSave.SavesSpell(10, mage, DamageClass.Fire, new ScriptedRandom(43)));
        Assert.False(SpellSave.SavesSpell(10, mage, DamageClass.Fire, new ScriptedRandom(44)));
    }

    [Fact]
    public void SavesSpell_AResistanceAddsTwoAndAVulnerabilityTakesTwo()
    {
        Character resistant = Player(level: 10);
        resistant.Resistance = ResistanceFlags.Fire;

        Character vulnerable = Player(level: 10);
        vulnerable.Vulnerability = VulnerabilityFlags.Fire;

        Assert.True(SpellSave.SavesSpell(10, resistant, DamageClass.Fire, new ScriptedRandom(50)));
        Assert.True(SpellSave.SavesSpell(10, vulnerable, DamageClass.Fire, new ScriptedRandom(46)));
        Assert.False(SpellSave.SavesSpell(10, vulnerable, DamageClass.Fire, new ScriptedRandom(47)));
    }

    [Fact]
    public void SavesSpell_IsClampedBetweenFiveAndNinetyFive()
    {
        Character weak = Player(level: 1);

        // A level 100 effect drives the chance far below five, and a roll of one still saves.
        Assert.True(SpellSave.SavesSpell(100, weak, DamageClass.Fire, new ScriptedRandom(0)));

        Character strong = Player(level: 100);
        Assert.True(SpellSave.SavesSpell(1, strong, DamageClass.Fire, new ScriptedRandom(93)));
        Assert.False(SpellSave.SavesSpell(1, strong, DamageClass.Fire, new ScriptedRandom(94)));
    }

    [Fact]
    public void SavesDispel_APermanentEffectCountsAsFiveLevelsStronger()
    {
        // 50 + (spell - dispel) * 5, with the permanent effect counting as five levels higher.
        // That lands at 100, which the clamp pulls down to 95.
        Assert.True(SpellSave.SavesDispel(10, 15, -1, new ScriptedRandom(93)));
        Assert.False(SpellSave.SavesDispel(10, 15, -1, new ScriptedRandom(94)));

        // Without the permanent shift the same pair is an even match at 75.
        Assert.True(SpellSave.SavesDispel(10, 15, 3, new ScriptedRandom(73)));
        Assert.False(SpellSave.SavesDispel(10, 15, 3, new ScriptedRandom(74)));
    }

    [Fact]
    public void ManaCost_FirstLevelOfASpellCostsFifty()
    {
        Assert.Equal(50, SpellSave.ManaCost(5, casterLevel: 11, spellLevel: 13));
    }

    [Fact]
    public void ManaCost_FallsAsTheCasterOutgrowsTheSpell()
    {
        Assert.Equal(100, SpellSave.ManaCost(5, casterLevel: 12, spellLevel: 13));
        Assert.Equal(11, SpellSave.ManaCost(5, casterLevel: 20, spellLevel: 13));
        Assert.Equal(15, SpellSave.ManaCost(15, casterLevel: 20, spellLevel: 13));
    }

    private static Character Player(int level) =>
        new(1, "tester")
        {
            Level = level,
            Class = 3,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };
}
