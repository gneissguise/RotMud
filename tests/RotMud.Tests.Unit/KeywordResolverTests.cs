using RotMud.Commands.Lookup;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class KeywordResolverTests
{
    [Theory]
    [InlineData("gua", "guard city", true)]
    [InlineData("guard", "guard city", true)]
    [InlineData("city gua", "guard city", true)]
    [InlineData("guard city", "guard city", true)]
    [InlineData("guardian", "guard city", false)]
    [InlineData("womble", "guard city", false)]
    [InlineData("", "guard city", true)]
    public void IsNameMatchesEachQueryWordByPrefix(string query, string keywords, bool expected)
    {
        Assert.Equal(expected, KeywordResolver.IsName(query, keywords));
    }

    [Theory]
    [InlineData("guard", "guard city", true)]
    [InlineData("gua", "guard city", false)]
    [InlineData("city guard", "guard city", true)]
    public void IsExactNameRequiresWholeWords(string query, string keywords, bool expected)
    {
        Assert.Equal(expected, KeywordResolver.IsExactName(query, keywords));
    }

    [Fact]
    public void MultiWordQueryIsAcceptedByTheWholeInputShortcut()
    {
        Assert.True(KeywordResolver.IsName("claymore two", "claymore two"));
    }

    [Fact]
    public void OneArgumentReadsASingleQuotedWord()
    {
        ReadOnlySpan<char> word = ArgumentReader.Word("'claymore two' sword", out ReadOnlySpan<char> rest);

        Assert.Equal("claymore two", word.ToString());
        Assert.Equal("sword", rest.ToString());
    }

    [Fact]
    public void OneArgumentTrimsAndSplitsOnWhitespace()
    {
        ReadOnlySpan<char> word = ArgumentReader.Word("   north   gate", out ReadOnlySpan<char> rest);

        Assert.Equal("north", word.ToString());
        Assert.Equal("gate", rest.ToString());
    }

    [Fact]
    public void OneArgumentReturnsEmptyWhenExhausted()
    {
        ReadOnlySpan<char> word = ArgumentReader.Word("   ", out ReadOnlySpan<char> rest);

        Assert.True(word.IsEmpty);
        Assert.True(rest.IsEmpty);
    }

    [Theory]
    [InlineData("2.sword", 2, "sword")]
    [InlineData("14.guard", 14, "guard")]
    [InlineData("sword", 1, "sword")]
    [InlineData("junk.thing", 0, "thing")]
    [InlineData("99999999999.sword", int.MaxValue, "sword")]
    public void NumberArgumentSplitsACountFromAName(string argument, int expected, string expectedName)
    {
        int number = ArgumentReader.NumberArgument(argument, out ReadOnlySpan<char> name);

        Assert.Equal(expected, number);
        Assert.Equal(expectedName, name.ToString());
    }
}
