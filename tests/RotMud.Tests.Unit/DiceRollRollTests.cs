using RotMud.Core.Dice;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="DiceRoll"/>. Rolls use a seeded generator so
/// the suite is deterministic, and assertions are invariants rather than exact
/// sequences.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class DiceRollRollTests
{
    [Fact]
    public void MinimumAndMaximumMatchTheDiceFormula()
    {
        DiceRoll roll = DiceRollParser.Parse("3d8+12");

        Assert.Equal(15, roll.Minimum);
        Assert.Equal(36, roll.Maximum);
    }

    [Fact]
    public void RollsStayWithinBounds()
    {
        DiceRoll roll = DiceRollParser.Parse("18d9+100");
        Random random = new(1234);

        for (int iteration = 0; iteration < 1000; iteration++)
        {
            Assert.InRange(roll.Roll(random), roll.Minimum, roll.Maximum);
        }
    }

    [Fact]
    public void EveryFaceAppearsForOneDie()
    {
        DiceRoll roll = new(1, 6);
        Random random = new(2026);
        bool[] seen = new bool[7];

        for (int iteration = 0; iteration < 600; iteration++)
        {
            seen[roll.Roll(random)] = true;
        }

        for (int face = 1; face <= 6; face++)
        {
            Assert.True(seen[face], $"face {face} was never rolled");
        }
    }

    [Fact]
    public void ZeroSidesReturnsTheBonusWithoutRolling()
    {
        DiceRoll roll = new(5, 0, 4);
        Random random = new(7);

        Assert.Equal(4, roll.Minimum);
        Assert.Equal(4, roll.Maximum);
        Assert.Equal(4, roll.Roll(random));
    }

    [Fact]
    public void OneSideReturnsTheCountPlusBonus()
    {
        DiceRoll roll = new(5, 1, 2);
        Random random = new(7);

        Assert.Equal(7, roll.Minimum);
        Assert.Equal(7, roll.Maximum);
        Assert.Equal(7, roll.Roll(random));
    }

    [Fact]
    public void ZeroDiceReturnsTheBonus()
    {
        DiceRoll roll = new(0, 6, 3);

        Assert.Equal(3, roll.Minimum);
        Assert.Equal(3, roll.Maximum);
        Assert.Equal(3, roll.Roll(new Random(7)));
    }

    [Fact]
    public void ParameterlessRollStaysInBounds()
    {
        DiceRoll roll = new(2, 6, 3);

        for (int iteration = 0; iteration < 100; iteration++)
        {
            Assert.InRange(roll.Roll(), roll.Minimum, roll.Maximum);
        }
    }

    [Fact]
    public void NegativeCountIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiceRoll(-1, 6));
    }

    [Fact]
    public void NegativeSidesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiceRoll(1, -6));
    }

    [Fact]
    public void MaximumBeyondInt32IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiceRoll(int.MaxValue, 2));
    }

    [Fact]
    public void RollRejectsANullGenerator()
    {
        DiceRoll roll = new(1, 6);

        Assert.Throws<ArgumentNullException>(() => roll.Roll(null!));
    }
}
