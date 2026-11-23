using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Pins the arithmetic of a fight: the attack roll, weapon skill, skill chances, armour
/// slots, and immunities. Every rule here comes from <c>one_hit</c>, <c>get_skill</c>, or
/// <c>check_immune</c>, and each one is checked against the value the C source produces.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CombatMathTests
{
    [Fact]
    public void Interpolate_MatchesTheSourceFormula()
    {
        Assert.Equal(20, CombatMath.Interpolate(0, 20, -4));
        Assert.Equal(8, CombatMath.Interpolate(16, 20, -4));
        Assert.Equal(-4, CombatMath.Interpolate(32, 20, -4));
    }

    [Fact]
    public void Thac0_WarriorImprovesWithLevelAndHalvesBelowZero()
    {
        Character warrior = Player(level: 32, classIndex: 3);

        // 20 at level 0 and -10 at level 32 interpolates to -10 here, then the source halves
        // a negative thac0 once.
        Assert.Equal(-5, CombatMath.Thac0(warrior));
        Assert.Equal(20, CombatMath.Thac0(Player(level: 0, classIndex: 3)));
    }

    [Fact]
    public void Thac0_MageStaysPositiveWhereTheWarriorIsNegative()
    {
        Assert.Equal(6, CombatMath.Thac0(Player(level: 32, classIndex: 0)));
        Assert.Equal(10, CombatMath.Thac0(Player(level: 0, classIndex: 7)));
    }

    [Fact]
    public void Thac0_MobileReadsItsClassBits()
    {
        Character vampire = Mobile(level: 32, ActFlags.IsNpc | ActFlags.Vampire);
        Character plain = Mobile(level: 32, ActFlags.IsNpc);

        // -4 interpolates to -2 for a plain fighter; the vampire column starts at -30, which
        // halves to -15 and then takes the second, softer halving.
        Assert.Equal(-2, CombatMath.Thac0(plain));
        Assert.Equal(-10, CombatMath.Thac0(vampire));
        Assert.True(CombatMath.Thac0(vampire) <= CombatMath.Thac0(Mobile(level: 32, ActFlags.IsNpc | ActFlags.Mage)));
    }

    [Fact]
    public void WeaponSkillPercent_MobileWithoutAWeaponUsesHandToHand()
    {
        Assert.Equal(60, CombatMath.WeaponSkillPercent(Mobile(level: 10, ActFlags.IsNpc)));
    }

    [Fact]
    public void SkillPercent_PlayerBelowTheClassLevelHasNoChance()
    {
        // A mage never learns parry, so the level gate bites whatever the learned table says.
        Character player = Player(level: 1, classIndex: 0);
        player.SetLearned(CombatSkills.Parry, 80);

        Assert.Equal(0, CombatMath.SkillPercent(player, CombatSkills.Parry));
    }

    [Fact]
    public void SkillPercent_PlayerAboveTheClassLevelUsesTheLearnedTable()
    {
        Character player = Player(level: 30, classIndex: 3);
        player.SetLearned(CombatSkills.Parry, 62);

        Assert.Equal(62, CombatMath.SkillPercent(player, CombatSkills.Parry));
    }

    [Fact]
    public void SkillPercent_DazeCutsASkillToTwoThirds()
    {
        Character player = Player(level: 30, classIndex: 3);
        player.SetLearned(CombatSkills.Parry, 60);
        player.Daze = 4;

        Assert.Equal(40, CombatMath.SkillPercent(player, CombatSkills.Parry));
    }

    [Fact]
    public void SkillPercent_UnknownSlotHasNoChance()
    {
        Assert.Equal(0, CombatMath.SkillPercent(Player(level: 30, classIndex: 3), -1));
        Assert.Equal(0, CombatMath.SkillPercent(Player(level: 30, classIndex: 3), SkillTable.Count + 5));
    }

    [Fact]
    public void ArmorSlotFor_MapsTheFourDamageClasses()
    {
        Assert.Equal(CombatMath.ArmorPierce, CombatMath.ArmorSlotFor(DamageClass.Pierce));
        Assert.Equal(CombatMath.ArmorBash, CombatMath.ArmorSlotFor(DamageClass.Bash));
        Assert.Equal(CombatMath.ArmorSlash, CombatMath.ArmorSlotFor(DamageClass.Slash));
        Assert.Equal(CombatMath.ArmorExotic, CombatMath.ArmorSlotFor(DamageClass.Fire));
    }

    [Fact]
    public void ArmorTotal_SumsEverySlot()
    {
        Character victim = Player(level: 10, classIndex: 3);
        victim.ArmorClass = [10, 20, 30, 40];

        Assert.Equal(100, CombatMath.ArmorTotal(victim));
    }

    [Fact]
    public void CheckImmunity_WeaponBitsCoverThePhysicalClasses()
    {
        Character victim = Player(level: 10, classIndex: 3);
        victim.Immunity = ImmunityFlags.Weapon;

        Assert.Equal(DamageResponse.Immune, CombatMath.CheckImmunity(victim, DamageClass.Slash));
        Assert.Equal(DamageResponse.Normal, CombatMath.CheckImmunity(victim, DamageClass.Fire));
    }

    [Fact]
    public void CheckImmunity_MagicBitsCoverTheElementalClasses()
    {
        Character victim = Player(level: 10, classIndex: 3);
        victim.Resistance = ResistanceFlags.Magic;

        Assert.Equal(DamageResponse.Resistant, CombatMath.CheckImmunity(victim, DamageClass.Fire));
        Assert.Equal(DamageResponse.Normal, CombatMath.CheckImmunity(victim, DamageClass.Pierce));
    }

    [Fact]
    public void CheckImmunity_ASpecificBitOutranksTheBroadOne()
    {
        Character resistant = Player(level: 10, classIndex: 3);
        resistant.Resistance = ResistanceFlags.Slash;
        resistant.Vulnerability = VulnerabilityFlags.Slash;

        Character immune = Player(level: 10, classIndex: 3);
        immune.Immunity = ImmunityFlags.Weapon;
        immune.Vulnerability = VulnerabilityFlags.Bash;

        // The specific chain returns its own answer: a resist is not cancelled by also being
        // vulnerable, and a bash vulnerability outranks a weapon immunity.
        Assert.Equal(DamageResponse.Resistant, CombatMath.CheckImmunity(resistant, DamageClass.Slash));
        Assert.Equal(DamageResponse.Vulnerable, CombatMath.CheckImmunity(immune, DamageClass.Bash));
    }

    [Fact]
    public void CheckImmunity_UntypedDamageIsNeverModified()
    {
        Character victim = Player(level: 10, classIndex: 3);
        victim.Immunity = ImmunityFlags.Weapon | ImmunityFlags.Magic;

        Assert.Equal(DamageResponse.Normal, CombatMath.CheckImmunity(victim, DamageClass.None));
    }

    [Fact]
    public void AlignmentOf_UsesThreeHundredFiftyAsTheEdge()
    {
        Character character = Player(level: 10, classIndex: 3);

        character.Alignment = 350;
        Assert.Equal(AlignmentBand.Good, CombatMath.AlignmentOf(character));

        character.Alignment = 349;
        Assert.Equal(AlignmentBand.Neutral, CombatMath.AlignmentOf(character));

        character.Alignment = -350;
        Assert.Equal(AlignmentBand.Evil, CombatMath.AlignmentOf(character));
    }

    [Fact]
    public void IsSameGroup_ResolvesBothSidesThroughTheirLeader()
    {
        Character leader = Player(level: 10, classIndex: 3);
        Character follower = Player(level: 10, classIndex: 3);
        Character outsider = Player(level: 10, classIndex: 3);

        follower.Leader = leader;

        Assert.True(CombatMath.IsSameGroup(leader, follower));
        Assert.True(CombatMath.IsSameGroup(follower, follower));
        Assert.False(CombatMath.IsSameGroup(leader, outsider));
        Assert.False(CombatMath.IsSameGroup(leader, null));
    }

    [Fact]
    public void ClanTable_KnowsWhichClansMayFightPlayers()
    {
        Character clanless = Player(level: 10, classIndex: 3);
        Character loner = Player(level: 10, classIndex: 3);
        loner.Clan = 1;

        Character rot = Player(level: 10, classIndex: 3);
        rot.Clan = 14;

        Assert.False(ClanTable.IsClan(clanless));
        Assert.True(ClanTable.IsClan(loner));
        Assert.True(ClanTable.IsPlayerKill(loner));
        Assert.False(ClanTable.IsPlayerKill(rot));
        Assert.True(ClanTable.IsSameClan(loner, rot) == false);
    }

    private static Character Player(int level, int classIndex) =>
        new(1, "tester")
        {
            Level = level,
            Class = classIndex,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

    private static Character Mobile(int level, ActFlags act) =>
        new(1, "mobile")
        {
            Level = level,
            Act = act,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };
}
