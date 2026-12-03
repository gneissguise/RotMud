using RotMud.Core.Dice;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ParityRandomTests
{
    [Fact]
    public void Next_FollowsTheSharedThirtyOneBitSequence()
    {
        ParityRandom random = new(424242);

        Assert.Equal(
            [1784350339, 1359994880, 436375609, 1612641918, 2143127519],
            new[] { random.Next(), random.Next(), random.Next(), random.Next(), random.Next() });
    }

    [Fact]
    public void NumberMm_ReturnsTheTopBitsOfTheSameSequence()
    {
        ParityRandom random = new(424242);

        Assert.Equal(
            [27880474, 21249920, 6818368, 25197529, 33486367],
            new[] { random.NumberMm(), random.NumberMm(), random.NumberMm(), random.NumberMm(), random.NumberMm() });
    }

    [Fact]
    public void Range_UsesTheCRejectionLoopOnTheSeededStream()
    {
        ParityRandom random = new(424242);

        Assert.Equal(27, Roll.Range(random, 1, 100));
    }
}
