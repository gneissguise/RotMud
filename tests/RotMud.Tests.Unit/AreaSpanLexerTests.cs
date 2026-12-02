using RotMud.IO.Lexing;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="AreaSpanLexer"/>. Every expectation below is
/// taken from the ROT 1.4 <c>fread_*</c> implementations in
/// <c>rot14-src/src/db.c</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AreaSpanLexerTests
{
    [Fact]
    public void ReadWordSpan_ResumesAtTheCharacterItPushedBack()
    {
        // ReadNumber pushes its non-space terminator back, so the next word starts at that
        // character and not one position earlier.
        var lexer = new AreaSpanLexer("5# 0");

        Assert.Equal(5, lexer.ReadNumber());
        Assert.Equal("#", lexer.ReadWordSpan().ToString());
        Assert.Equal(0, lexer.ReadNumber());
    }

    [Theory]
    [InlineData("x", 'x')]
    [InlineData("  x", 'x')]
    [InlineData("\n\t#", '#')]
    [InlineData(" \r\n S", 'S')]
    public void ReadLetter_SkipsWhitespaceAndReturnsNextCharacter(string text, char expected)
    {
        var lexer = new AreaSpanLexer(text);

        Assert.Equal(expected, lexer.ReadLetter());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\t")]
    public void ReadLetter_ReturnsEofAtEndOfInput(string text)
    {
        var lexer = new AreaSpanLexer(text);

        Assert.Equal(AreaSpanLexer.Eof, lexer.ReadLetter());
    }

    // db.c applies the sign before adding the '|' chain, so the sign binds to
    // the leading term and "-1|2" is 1.
    [Theory]
    [InlineData("123", 123)]
    [InlineData("  42", 42)]
    [InlineData("-5", -5)]
    [InlineData("+7", 7)]
    [InlineData("100|5", 105)]
    [InlineData("1| 2", 3)]
    [InlineData("-1|2", 1)]
    [InlineData("1|-2", -1)]
    [InlineData("-1|-2", -3)]
    [InlineData("-5|2|3", 0)]
    [InlineData("0", 0)]
    public void ReadNumber_MatchesFreadNumber(string text, int expected)
    {
        var lexer = new AreaSpanLexer(text);

        Assert.Equal(expected, lexer.ReadNumber());
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-")]
    [InlineData("+")]
    [InlineData("")]
    [InlineData("-#1")]
    public void ReadNumber_ThrowsWhenNoDigitFollowsTheSign(string text)
    {
        Assert.Throws<AreaFormatException>(() =>
        {
            var lexer = new AreaSpanLexer(text);
            lexer.ReadNumber();
        });
    }

    [Fact]
    public void ReadNumber_ConsumesSpaceTerminatorButPushesBackNewLine()
    {
        var spaced = new AreaSpanLexer("12 34");
        Assert.Equal(12, spaced.ReadNumber());
        Assert.Equal('3', spaced.Peek());

        var newlined = new AreaSpanLexer("12\n#3");
        Assert.Equal(12, newlined.ReadNumber());
        Assert.Equal('\n', newlined.Peek());
        Assert.Equal('#', newlined.ReadLetter());
    }

    [Fact]
    public void ReadNumber_HandlesLongPipeChains()
    {
        string text = string.Join('|', Enumerable.Repeat("1", 2048));

        Assert.Equal(2048, new AreaSpanLexer(text).ReadNumber());
    }

    [Theory]
    [InlineData("A", 1UL)]
    [InlineData("Z", 1UL << 25)]
    [InlineData("a", 1UL << 26)]
    [InlineData("g", 1UL << 32)]
    [InlineData("z", 1UL << 51)]
    [InlineData("AB", 3UL)]
    [InlineData("A|B", 3UL)]
    [InlineData("0", 0UL)]
    [InlineData("#", 0UL)]
    [InlineData("", 0UL)]
    public void ReadFlag_MatchesFreadFlag(string text, ulong expected)
    {
        var lexer = new AreaSpanLexer(text);

        Assert.Equal(expected, lexer.ReadFlag());
    }

    [Fact]
    public void ReadFlag_AddsRepeatedLettersAndAppendsDigitsDecimally()
    {
        // db.c adds flag_convert() once per letter and then multiplies the total
        // by ten for each digit, so "gg" is two copies of bit 32 and "AB12" is
        // ((1 + 2) * 10 + 1) * 10 + 2.
        Assert.Equal(1UL << 33, new AreaSpanLexer("gg").ReadFlag());
        Assert.Equal(312UL, new AreaSpanLexer("AB12").ReadFlag());
    }

    [Fact]
    public void ReadFlag_NegatesWithTwosComplement()
    {
        var lexer = new AreaSpanLexer("-A");

        Assert.Equal(ulong.MaxValue, lexer.ReadFlag());
    }

    [Fact]
    public void ReadFlag_NegatesTheWholePipeChain()
    {
        var lexer = new AreaSpanLexer("-1|2");

        Assert.Equal(unchecked(0UL - 3UL), lexer.ReadFlag());
    }

    [Fact]
    public void ReadFlag_AppliesNestedSignsToTheRemainder()
    {
        Assert.Equal(1UL, new AreaSpanLexer("-1|-2").ReadFlag());
        Assert.Equal(4UL, new AreaSpanLexer("-1|-2|3").ReadFlag());
        Assert.Equal(unchecked(0UL - 1UL), new AreaSpanLexer("1|-2").ReadFlag());
        Assert.Equal(unchecked(0UL - 4UL), new AreaSpanLexer("1|-2|3").ReadFlag());
    }

    [Fact]
    public void ReadFlag_HandlesLongPipeChains()
    {
        string text = string.Join('|', Enumerable.Repeat("A", 2048));

        Assert.Equal(2048UL, new AreaSpanLexer(text).ReadFlag());
    }

    [Fact]
    public void ReadFlag_DoesNotThrowOnUnexpectedCharacters()
    {
        var lexer = new AreaSpanLexer("~");

        Assert.Equal(0UL, lexer.ReadFlag());
        Assert.Equal('~', lexer.Peek());
    }

    [Theory]
    [InlineData("hello", "hello")]
    [InlineData("  hello  ", "hello")]
    [InlineData("'two words'", "two words")]
    [InlineData("\"two words\"", "two words")]
    [InlineData("''", "")]
    [InlineData("a~b", "a~b")]
    public void ReadWordSpan_MatchesFreadWord(string text, string expected)
    {
        var lexer = new AreaSpanLexer(text);

        Assert.Equal(expected, lexer.ReadWordSpan().ToString());
    }

    [Fact]
    public void ReadWordSpan_PushesBackTheTerminator()
    {
        var lexer = new AreaSpanLexer("ab cd");

        Assert.Equal("ab", lexer.ReadWordSpan().ToString());
        Assert.Equal(' ', lexer.Peek());
        Assert.Equal("cd", lexer.ReadWordSpan().ToString());
    }

    [Fact]
    public void ReadWordSpan_AcceptsWordsOfExactly255Characters()
    {
        string text = new('a', 255);
        var lexer = new AreaSpanLexer(text);

        Assert.Equal(255, lexer.ReadWordSpan().Length);
    }

    [Fact]
    public void ReadWordSpan_RejectsWordsLongerThan255Characters()
    {
        string text = new('a', 256);

        Assert.Throws<AreaFormatException>(() =>
        {
            var lexer = new AreaSpanLexer(text);
            lexer.ReadWordSpan();
        });
    }

    [Fact]
    public void ReadWordSpan_RejectsUnterminatedQuotedWord()
    {
        Assert.Throws<AreaFormatException>(() =>
        {
            var lexer = new AreaSpanLexer("'abc");
            lexer.ReadWordSpan();
        });
    }

    [Fact]
    public void ReadWordSpan_RejectsMissingWordAtEndOfInput()
    {
        Assert.Throws<AreaFormatException>(() =>
        {
            var lexer = new AreaSpanLexer("   ");
            lexer.ReadWordSpan();
        });
    }

    [Theory]
    [InlineData("abc~", "abc")]
    [InlineData("~", "")]
    [InlineData("  \n  value~", "value")]
    [InlineData("line one\nline two~", "line one\n\rline two")]
    [InlineData("line one\r\nline two~", "line one\n\rline two")]
    [InlineData("a\rb~", "ab")]
    [InlineData("#not a header~", "#not a header")]
    [InlineData("abc~#2\ndef~", "abc")]
    public void ReadTildeString_MatchesFreadString(string text, string expected)
    {
        var lexer = new AreaSpanLexer(text);

        Assert.Equal(expected, lexer.ReadTildeString().ToString());
    }

    [Fact]
    public void ReadTildeString_RejectsMissingTerminator()
    {
        Assert.Throws<AreaFormatException>(() =>
        {
            var lexer = new AreaSpanLexer("no terminator here");
            lexer.ReadTildeString();
        });
    }

    [Fact]
    public void ReadTildeString_AllocatesNothingForSingleLineValues()
    {
        // Warm up so first-call work is not measured.
        _ = new AreaSpanLexer("warmup~").ReadTildeString().Length;

        long before = GC.GetAllocatedBytesForCurrentThread();
        int length = new AreaSpanLexer("the palace guard~").ReadTildeString().Length;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(16, length);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void ReadNumber_AllocatesNothing()
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        int value = new AreaSpanLexer("  12345\n").ReadNumber();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(12345, value);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void ReadToEol_SkipsBlankLinesAndPushesBackTheNextLine()
    {
        var lexer = new AreaSpanLexer("* a comment\n\n\n#7\n");

        Assert.Equal('*', lexer.ReadLetter());
        lexer.ReadToEol();
        Assert.Equal('#', lexer.ReadLetter());
        Assert.Equal(7, lexer.ReadNumber());
    }

    [Fact]
    public void ReadToEol_StopsAtEndOfInput()
    {
        var lexer = new AreaSpanLexer("trailing junk");

        lexer.ReadToEol();

        Assert.Equal(AreaSpanLexer.Eof, lexer.ReadLetter());
    }

    [Fact]
    public void PushBack_ReturnsTheCharacterOnTheNextRead()
    {
        var lexer = new AreaSpanLexer("abc");

        Assert.Equal('a', lexer.ReadLetter());
        lexer.PushBack('a');

        Assert.Equal('a', lexer.ReadLetter());
        Assert.Equal('b', lexer.ReadLetter());
    }

    [Fact]
    public void PushBack_IgnoresEof()
    {
        var lexer = new AreaSpanLexer("");

        lexer.PushBack(AreaSpanLexer.Eof);

        Assert.True(lexer.IsAtEnd);
    }

    [Fact]
    public void PushBack_RequiresACharacterAlreadyRead()
    {
        Assert.Throws<InvalidOperationException>(static () => new AreaSpanLexer("abc").PushBack('a'));
    }

    [Fact]
    public void ReadLineSpan_ReturnsOneLineAndConsumesTheBreak()
    {
        var lexer = new AreaSpanLexer("one\r\ntwo\nthree");

        Assert.Equal("one", lexer.ReadLineSpan().ToString());
        Assert.Equal("two", lexer.ReadLineSpan().ToString());
        Assert.Equal("three", lexer.ReadLineSpan().ToString());
        Assert.True(lexer.IsAtEnd);
    }

    [Fact]
    public void ReadLineSpan_SkipsBlankLines()
    {
        var lexer = new AreaSpanLexer("\n\n  hello world  \nnext");

        Assert.Equal("hello world  ", lexer.ReadLineSpan().ToString());
        Assert.Equal("next", lexer.ReadLineSpan().ToString());
    }

    [Fact]
    public void ReadsAnObjectRecordFromTheShippedCorpus()
    {
        const string record =
            "#1\ncoin silver gcash~\na silver coin~\nOne miserable silver coin.~\nsilver~\n" +
            "money 0 A\n1 0 0 0 0\n0 10 0 P\n";

        var lexer = new AreaSpanLexer(record, "limbo.are");

        Assert.Equal('#', lexer.ReadLetter());
        Assert.Equal(1, lexer.ReadNumber());
        Assert.Equal("coin silver gcash", lexer.ReadTildeString().ToString());
        Assert.Equal("a silver coin", lexer.ReadTildeString().ToString());
        Assert.Equal("One miserable silver coin.", lexer.ReadTildeString().ToString());
        Assert.Equal("silver", lexer.ReadTildeString().ToString());
        Assert.Equal("money", lexer.ReadWordSpan().ToString());
        Assert.Equal(0, lexer.ReadNumber());
        Assert.Equal(1UL, lexer.ReadFlag());
        Assert.Equal(1, lexer.ReadNumber());
        Assert.Equal(0, lexer.ReadNumber());
        Assert.Equal(0, lexer.ReadNumber());
        Assert.Equal(0, lexer.ReadNumber());
        Assert.Equal(0, lexer.ReadNumber());
        Assert.Equal(0, lexer.ReadNumber());
        Assert.Equal(10, lexer.ReadNumber());
        Assert.Equal(0, lexer.ReadNumber());
        Assert.Equal('P', lexer.ReadLetter());
    }

    [Fact]
    public void TracksLineNumbers()
    {
        var lexer = new AreaSpanLexer("#1\nname~\n", "limbo.are");

        Assert.Equal(1, lexer.Line);
        lexer.ReadLetter();
        lexer.ReadNumber();
        lexer.ReadTildeString();

        Assert.Equal(2, lexer.Line);
    }

    [Fact]
    public void ReportsSourceLocationInErrors()
    {
        var exception = Assert.Throws<AreaFormatException>(() =>
        {
            var lexer = new AreaSpanLexer("#1\nbad~", "limbo.are");
            lexer.ReadLetter();
            lexer.ReadNumber();
            lexer.ReadNumber();
        });

        Assert.Equal("limbo.are", exception.SourceName);
        Assert.Equal(2, exception.Line);
        Assert.Contains("limbo.are", exception.Message);
    }
}
