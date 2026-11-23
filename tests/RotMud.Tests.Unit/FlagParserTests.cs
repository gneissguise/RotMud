using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="FlagParser"/>. Expectations come from
/// <c>fread_flag</c> in <c>ROT1_4Src/src/db.c</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FlagParserTests
{
    [Theory]
    [InlineData("A", 1UL << 0)]
    [InlineData("Z", 1UL << 25)]
    [InlineData("a", 1UL << 26)]
    [InlineData("g", 1UL << 32)]
    [InlineData("z", 1UL << 51)]
    [InlineData("AB", 3UL)]
    [InlineData("A|B", 3UL)]
    [InlineData("100", 100UL)]
    [InlineData("100|A", 101UL)]
    [InlineData("A|100", 101UL)]
    [InlineData("  AB  ", 3UL)]
    [InlineData("gg", 1UL << 33)]
    [InlineData("AB12", 312UL)]
    [InlineData("|A", 1UL)]
    public void Parse_MatchesFreadFlag(string text, ulong expected)
    {
        Assert.Equal(expected, FlagParser.Parse(text));
    }

    [Fact]
    public void Parse_NegatesWithTwosComplement()
    {
        Assert.Equal(ulong.MaxValue, FlagParser.Parse("-A"));
        Assert.Equal(unchecked(0UL - 3UL), FlagParser.Parse("-AB"));
        Assert.Equal(unchecked(0UL - 3UL), FlagParser.Parse("-A|B"));
    }

    [Fact]
    public void NegationAppliesToTheWholeRemainingChain()
    {
        // fread_flag returns sign * (term + rest), so a '-' affects every term
        // that follows it until the end of the expression.
        Assert.Equal(unchecked(0UL - 7UL), FlagParser.Parse("-A|B|C"));
        Assert.Equal(unchecked(0UL - 5UL), FlagParser.Parse("A|-B|C"));
        Assert.Equal(3UL, FlagParser.Parse("A|-B|-C"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    [InlineData("|")]
    [InlineData("A|")]
    [InlineData("A B")]
    [InlineData("A-B")]
    [InlineData("+A")]
    [InlineData("A#")]
    [InlineData("12AB")]
    [InlineData("--A")]
    public void TryParse_RejectsMalformedExpressions(string text)
    {
        Assert.False(FlagParser.TryParse(text, out ulong flags));
        Assert.Equal(0UL, flags);
    }

    [Fact]
    public void Parse_ThrowsFormatExceptionForMalformedText()
    {
        FormatException exception = Assert.Throws<FormatException>(() => FlagParser.Parse("A#"));

        Assert.Contains("'A#'", exception.Message);
    }

    [Theory]
    [InlineData('A', 1UL << 0)]
    [InlineData('Z', 1UL << 25)]
    [InlineData('a', 1UL << 26)]
    [InlineData('z', 1UL << 51)]
    [InlineData('0', 0UL)]
    [InlineData('#', 0UL)]
    public void LetterBit_MapsTheAlphabet(char letter, ulong expected)
    {
        Assert.Equal(expected, FlagParser.LetterBit(letter));
    }

    [Fact]
    public void TryParse_AllocatesNothing()
    {
        _ = FlagParser.TryParse("AB", out _);

        long before = GC.GetAllocatedBytesForCurrentThread();
        bool parsed = FlagParser.TryParse(
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz",
            out ulong flags);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(parsed);
        Assert.Equal((1UL << 52) - 1, flags);
        Assert.Equal(0, allocated);
    }
}
