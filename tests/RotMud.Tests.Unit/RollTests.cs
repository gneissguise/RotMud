using RotMud.Core.Dice;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class RollTests
{
    private sealed class SequenceSource(params int[] values) : Random, INumberSource
    {
        private readonly Queue<int> _values = new(values);

        public int Draws { get; private set; }

        public int NumberMm()
        {
            Draws++;
            return _values.Dequeue();
        }
    }

    [Fact]
    public void Range_ReturnsZeroForTheEmptyRangeWithoutADraw()
    {
        SequenceSource source = new();

        Assert.Equal(0, Roll.Range(source, 0, 0));
        Assert.Equal(0, source.Draws);
    }

    [Fact]
    public void Range_ReturnsTheOnlyValueWithoutADraw()
    {
        SequenceSource source = new();

        Assert.Equal(5, Roll.Range(source, 5, 5));
        Assert.Equal(0, source.Draws);
    }

    [Fact]
    public void Range_UsesThePowerOfTwoMaskAndRetriesAboveTheCount()
    {
        SequenceSource source = new(127, 5);

        Assert.Equal(6, Roll.Range(source, 1, 100));
        Assert.Equal(2, source.Draws);
    }

    [Fact]
    public void Range_RetriesUntilTheMaskedValueFallsInsideTheRange()
    {
        SequenceSource source = new(7, 5, 3);

        Assert.Equal(3, Roll.Range(source, 0, 4));
        Assert.Equal(3, source.Draws);
    }

    [Fact]
    public void Percent_RetriesAboveNinetyNineAndReturnsOneMore()
    {
        SequenceSource source = new(127, 100, 99);

        Assert.Equal(100, Roll.Percent(source));
        Assert.Equal(3, source.Draws);
    }

    [Fact]
    public void Bits_MasksTheRawDraw()
    {
        SequenceSource source = new(0x1F);

        Assert.Equal(15, Roll.Bits(source, 4));
        Assert.Equal(1, source.Draws);
    }

    [Fact]
    public void Fuzzy_ClampsAtOne()
    {
        SequenceSource source = new(0);

        Assert.Equal(1, Roll.Fuzzy(source, 1));
    }

    [Fact]
    public void Fuzzy_AddsOneForTheHighQuarter()
    {
        SequenceSource source = new(3);

        Assert.Equal(11, Roll.Fuzzy(source, 10));
    }

    [Fact]
    public void Bits_RejectsAWidthOutsideTheTable()
    {
        SequenceSource source = new();

        Assert.Throws<ArgumentOutOfRangeException>(() => Roll.Bits(source, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Roll.Bits(source, 31));
    }
}
