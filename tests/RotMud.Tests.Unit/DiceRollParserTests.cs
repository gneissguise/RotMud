using RotMud.Core.Dice;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="DiceRollParser"/>. The notation is the port's
/// in-memory form of the three-token dice triples in <c>.are</c> files.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class DiceRollParserTests
{
    [Theory]
    [InlineData("3d8+12", 3, 8, 12)]
    [InlineData("18d9+100", 18, 9, 100)]
    [InlineData("2d6+3", 2, 6, 3)]
    [InlineData("3d8", 3, 8, 0)]
    [InlineData("1d1+0", 1, 1, 0)]
    [InlineData("0d0", 0, 0, 0)]
    [InlineData("  3d8+12  ", 3, 8, 12)]
    [InlineData("3 d 8 + 12", 3, 8, 12)]
    [InlineData("3d8-2", 3, 8, -2)]
    public void Parse_ReadsCountSidesAndBonus(string text, int count, int sides, int bonus)
    {
        DiceRoll roll = DiceRollParser.Parse(text);

        Assert.Equal(count, roll.Count);
        Assert.Equal(sides, roll.Sides);
        Assert.Equal(bonus, roll.Bonus);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("d8")]
    [InlineData("3d")]
    [InlineData("3d8+")]
    [InlineData("3d8++2")]
    [InlineData("3d8+2+3")]
    [InlineData("3d8+2d4")]
    [InlineData("3dd8")]
    [InlineData("3x8")]
    [InlineData("-3d8")]
    [InlineData("3d-8")]
    [InlineData("3D8")]
    [InlineData("3d8.5")]
    public void TryParse_RejectsMalformedExpressions(string text)
    {
        Assert.False(DiceRollParser.TryParse(text, out _));
    }

    [Fact]
    public void Parse_ThrowsFormatExceptionForMalformedText()
    {
        FormatException exception = Assert.Throws<FormatException>(() => DiceRollParser.Parse("3d"));

        Assert.Contains("'3d'", exception.Message);
    }

    [Theory]
    [InlineData("2147483648d1")]
    [InlineData("3d8+2147483648")]
    [InlineData("2147483647d2")]
    public void TryParse_RejectsValuesThatDoNotFitInAnInt32(string text)
    {
        Assert.False(DiceRollParser.TryParse(text, out _));
    }

    [Fact]
    public void TryParse_AllocatesNothing()
    {
        _ = DiceRollParser.TryParse("3d8+12", out _);

        long before = GC.GetAllocatedBytesForCurrentThread();
        bool parsed = DiceRollParser.TryParse("18d9+100", out DiceRoll roll);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(parsed);
        Assert.Equal(100, roll.Bonus);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData("3d8+12", "3d8+12")]
    [InlineData("3d8", "3d8")]
    [InlineData("3d8-2", "3d8-2")]
    public void ToString_RoundTripsThroughParse(string text, string expected)
    {
        Assert.Equal(expected, DiceRollParser.Parse(text).ToString());
    }
}
