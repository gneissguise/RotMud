using System.Globalization;
using FsCheck;
using FsCheck.Fluent;
using RotMud.IO.Lexing;

namespace RotMud.Tests.Unit.Properties;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LexerPropertiesTests
{
    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property NumbersRoundTrip() =>
        Prop.ForAll(Gen.Choose(0, 1_000_000).ToArbitrary(), value =>
            ReadNumber(value.ToString(CultureInfo.InvariantCulture)) == value);

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property SurroundingWhitespaceDoesNotChangeANumber() =>
        Prop.ForAll(Gen.Choose(0, 1_000_000).ToArbitrary(), value =>
            ReadNumber(" \t\n" + value.ToString(CultureInfo.InvariantCulture) + " tail") == value);

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property WordsComeBackWhole() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word => ReadWord(word + " tail") == word);

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property TildeStringsComeBackWithoutTheTilde() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word => ReadTilde("  " + word + "~rest") == word);

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property LettersSkipWhitespaceAndComeBack() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word =>
            ReadLetter(" \t\n" + word) == word[0]);

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property PushbackReturnsTheSameLetter() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word => PushbackSurvives(" " + word));

    private static int ReadNumber(string text)
    {
        AreaSpanLexer lexer = new(text);
        return lexer.ReadNumber();
    }

    private static string ReadWord(string text)
    {
        AreaSpanLexer lexer = new(text);
        return lexer.ReadWordSpan().ToString();
    }

    private static string ReadTilde(string text)
    {
        AreaSpanLexer lexer = new(text);
        return lexer.ReadTildeString().ToString();
    }

    private static char ReadLetter(string text)
    {
        AreaSpanLexer lexer = new(text);
        return lexer.ReadLetter();
    }

    private static bool PushbackSurvives(string text)
    {
        AreaSpanLexer lexer = new(text);
        char first = lexer.ReadLetter();
        lexer.PushBack(first);

        return lexer.ReadLetter() == first;
    }
}
