using RotMud.Commands.Olc;

namespace RotMud.Tests.Unit;

/// <summary>
/// The <c>string.c</c> helpers every editor runs a captured description through:
/// <c>format_string</c>, <c>string_replace</c>, <c>first_arg</c>, <c>string_unpad</c>, and
/// <c>string_proper</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class OlcTextTests
{
    [Fact]
    public void FormatCollapsesRunsOfWhitespace()
    {
        // A full stop writes two spaces and nothing trims the tail, so the text ends with
        // them. That is the source's own output.
        Assert.Equal("One room.  \n\r", OlcText.Format("One    room."));
    }

    [Fact]
    public void FormatTreatsALineBreakAsASpace()
    {
        Assert.Equal("One room.  \n\r", OlcText.Format("One\n\r\n\rroom."));
    }

    [Fact]
    public void FormatPadsTwoSpacesAfterASentence()
    {
        Assert.Equal("Stop.  Go.  \n\r", OlcText.Format("Stop. Go."));
    }

    [Fact]
    public void FormatCapitalisesTheFirstLetterOfEachSentence()
    {
        Assert.Equal("First.  Second?  \n\r", OlcText.Format("first. second?"));
    }

    [Fact]
    public void FormatKeepsAQuotesSpacing()
    {
        Assert.Equal(
            "He said \"go.\"  Then left.  \n\r",
            OlcText.Format("he said \"go.\" then left."));
    }

    [Fact]
    public void FormatPullsAParenthesisBackOverASentenceGap()
    {
        Assert.Equal("Go.)  \n\r", OlcText.Format("go. )"));
    }

    [Fact]
    public void FormatWrapsLongText()
    {
        string words = string.Join(' ', Enumerable.Repeat("word", 40));
        string formatted = OlcText.Format(words);

        string[] lines = formatted.Split("\n\r", StringSplitOptions.RemoveEmptyEntries);

        Assert.True(lines.Length > 1);
        foreach (string line in lines)
        {
            Assert.True(line.Length <= 77, $"'{line}' is {line.Length} columns");
        }
    }

    [Fact]
    public void FormatEndsEveryResultWithABreak()
    {
        Assert.EndsWith("\n\r", OlcText.Format("Word."), StringComparison.Ordinal);
        Assert.Equal("\n\r", OlcText.Format(""));
    }

    [Fact]
    public void ReplaceSubstitutesTheFirstMatchOnly()
    {
        Assert.Equal("red red", OlcText.Replace("blue red", "blue", "red"));
    }

    [Fact]
    public void ReplaceWithoutAMatchReturnsTheTextUnchanged()
    {
        Assert.Equal("same", OlcText.Replace("same", "other", "new"));
    }

    [Fact]
    public void UnpadTrimsBothEnds()
    {
        Assert.Equal("middle", OlcText.Unpad("   middle   "));
        Assert.Equal("", OlcText.Unpad("   "));
    }

    [Fact]
    public void ProperCapitalisesEveryWord()
    {
        Assert.Equal("The Red Door", OlcText.Proper("the red door"));
    }

    [Fact]
    public void FirstArgumentStopsAtASpace()
    {
        ReadOnlySpan<char> rest = OlcText.FirstArgument("one two three", out ReadOnlySpan<char> word);

        Assert.Equal("one", word.ToString());
        Assert.Equal("two three", rest.ToString());
    }

    [Fact]
    public void FirstArgumentUnderstandsQuotesAndParentheses()
    {
        OlcText.FirstArgument("\"two words\" tail", out ReadOnlySpan<char> quoted);
        Assert.Equal("two words", quoted.ToString());

        OlcText.FirstArgument("(three words) tail", out ReadOnlySpan<char> bracketed);
        Assert.Equal("three words", bracketed.ToString());

        OlcText.FirstArgument("'four words' tail", out ReadOnlySpan<char> single);
        Assert.Equal("four words", single.ToString());
    }

    [Fact]
    public void FirstArgumentOfAnEmptyLineIsEmpty()
    {
        ReadOnlySpan<char> rest = OlcText.FirstArgument("   ", out ReadOnlySpan<char> word);

        Assert.True(word.IsEmpty);
        Assert.True(rest.IsEmpty);
    }
}
