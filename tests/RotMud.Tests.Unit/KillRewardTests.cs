using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// Pins <c>xp_compute</c>: the base table, the level scaling, the alignment shift a kill
/// causes, and the division a group takes.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class KillRewardTests
{
    [Fact]
    public void BaseExperience_MatchesTheSourceTable()
    {
        Assert.Equal(1, KillReward.BaseExperience(-9));
        Assert.Equal(11, KillReward.BaseExperience(-5));
        Assert.Equal(83, KillReward.BaseExperience(0));
        Assert.Equal(165, KillReward.BaseExperience(4));
    }

    [Fact]
    public void BaseExperience_OutsideTheTableIsZero()
    {
        Assert.Equal(0, KillReward.BaseExperience(-30));
        Assert.Equal(0, KillReward.BaseExperience(9));
    }

    [Fact]
    public void Compute_PlayerVersusPlayerPaysOne()
    {
        Character killer = Player(level: 20, alignment: 0);
        Character victim = Player(level: 20, alignment: 0);

        Assert.Equal(1, KillReward.Compute(killer, victim, 20, new Random(7)));
    }

    [Fact]
    public void Compute_TheNeutralAlignmentBonusStartsBelowMinusFiveHundred()
    {
        Character killer = Player(level: 20, alignment: 0);

        int near = KillReward.Compute(killer, Mobile(level: 20, alignment: -400), 20, new ScriptedRandom(0));
        int far = KillReward.Compute(killer, Mobile(level: 20, alignment: -600), 20, new ScriptedRandom(0));

        Assert.True(far > near, $"expected {far} > {near}");
    }

    [Fact]
    public void Compute_AFurtherAboveVictimPaysMore()
    {
        Character killer = Player(level: 20, alignment: 0);

        int even = KillReward.Compute(killer, Mobile(level: 20), 20, new Random(11));

        killer.Experience = 0;
        int harder = KillReward.Compute(killer, Mobile(level: 25), 20, new Random(11));

        Assert.True(harder > even, $"expected {harder} > {even}");
    }

    [Fact]
    public void Compute_KillingAGoodVictimMakesAnEvilKillerMoreEvil()
    {
        Character killer = Player(level: 10, alignment: -600);
        Character victim = Mobile(level: 10);
        victim.Alignment = 900;

        _ = KillReward.Compute(killer, victim, 10, new Random(3));

        // (1500 - 500) * 83 / 500 * 10 / 10 = 166, applied as a drop toward evil.
        Assert.Equal(-766, killer.Alignment);
    }

    [Fact]
    public void Compute_KillingAnEvilVictimMakesAGoodKillerMoreGood()
    {
        Character killer = Player(level: 10, alignment: 600);
        Character victim = Mobile(level: 10);
        victim.Alignment = -900;

        _ = KillReward.Compute(killer, victim, 10, new Random(3));

        Assert.Equal(766, killer.Alignment);
    }

    [Fact]
    public void Compute_ANoAlignVictimCostsNothingAndLeavesAlignmentAlone()
    {
        Character killer = Player(level: 10, alignment: 400);
        Character victim = Mobile(level: 10);
        victim.Alignment = -900;
        victim.Act |= ActFlags.NoAlign;

        _ = KillReward.Compute(killer, victim, 10, new Random(3));

        Assert.Equal(400, killer.Alignment);
    }

    [Fact]
    public void Compute_AGroupSplitsTheRewardByLevelTotal()
    {
        Character killer = Player(level: 20, alignment: 0);
        Character victim = Mobile(level: 20);

        int solo = KillReward.Compute(killer, victim, 20, new Random(5));

        killer.Alignment = 0;
        int grouped = KillReward.Compute(killer, victim, 40, new Random(5));

        Assert.True(grouped < solo, $"expected {grouped} < {solo}");
    }

    private static Character Player(int level, int alignment) =>
        new(1, "tester")
        {
            Level = level,
            Class = 3,
            Alignment = alignment,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

    private static Character Mobile(int level, int alignment = 0) =>
        new(2, "mobile")
        {
            Level = level,
            Act = ActFlags.IsNpc | ActFlags.Warrior,
            Alignment = alignment,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };
}
