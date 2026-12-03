using System.Buffers;
using System.Text;
using RotMud.IO.Ansi;
using RotMud.Core.Ansi;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AnsiParserTests
{
    private const string Escape = "\u001b[";

    private static string Transform(string source, AnsiColorState state)
    {
        ArrayBufferWriter<byte> output = new();
        AnsiParser.Write(source, output, state);
        return Encoding.UTF8.GetString(output.WrittenSpan);
    }

    private static string Transform(string source) => Transform(source, AnsiColorState.Default);

    [Theory]
    [InlineData("{r", "\u001b[0;31m")]
    [InlineData("{1", "\u001b[0;31m")]
    [InlineData("{g", "\u001b[0;32m")]
    [InlineData("{y", "\u001b[0;33m")]
    [InlineData("{b", "\u001b[0;34m")]
    [InlineData("{m", "\u001b[0;35m")]
    [InlineData("{c", "\u001b[0;36m")]
    [InlineData("{w", "\u001b[0;37m")]
    public void BaseColoursProduceNormalSgr(string token, string expected)
    {
        Assert.Equal(expected, Transform(token));
    }

    [Theory]
    [InlineData("{R", "\u001b[1;31m")]
    [InlineData("{!", "\u001b[1;31m")]
    [InlineData("{G", "\u001b[1;32m")]
    [InlineData("{Y", "\u001b[1;33m")]
    [InlineData("{B", "\u001b[1;34m")]
    [InlineData("{M", "\u001b[1;35m")]
    [InlineData("{C", "\u001b[1;36m")]
    [InlineData("{W", "\u001b[1;37m")]
    [InlineData("{D", "\u001b[1;30m")]
    [InlineData("{8", "\u001b[1;30m")]
    [InlineData("{*", "\u001b[1;30m")]
    public void BrightColoursProduceBrightSgr(string token, string expected)
    {
        Assert.Equal(expected, Transform(token));
    }

    [Theory]
    [InlineData("{x", "\u001b[0m")]
    [InlineData("{0", "\u001b[0m")]
    [InlineData("{z", "\u001b[5m")]
    public void ControlTokensProduceSgr(string token, string expected)
    {
        Assert.Equal(expected, Transform(token));
    }

    [Theory]
    [InlineData("{rred{x", "red")]
    [InlineData("{Bblue{x and {Ggreen{x", "blue and green")]
    [InlineData("{{red}", "{red}")]
    [InlineData("trailing{", "trailing")]
    [InlineData("plain", "plain")]
    public void PlainStateStripsBraceTokens(string source, string expected)
    {
        Assert.Equal(expected, Transform(source, AnsiColorState.Plain));
    }

    [Fact]
    public void DoubleBraceProducesOneLiteralBrace()
    {
        Assert.Equal("{red}", Transform("{{red}"));
    }

    [Fact]
    public void UnknownTokenResetsAndConsumesBothCharacters()
    {
        Assert.Equal(Escape + "0m", Transform("{q"));
        Assert.Equal(Escape + "0mz", Transform("{qz"));
    }

    [Fact]
    public void TrailingBraceIsLiteral()
    {
        Assert.Equal("{", Transform("{"));
    }

    [Fact]
    public void TextAroundTokensIsPreserved()
    {
        Assert.Equal("a" + Escape + "0;31mb" + Escape + "0mc", Transform("a{rb{xc"));
    }

    [Theory]
    [InlineData("{A", "\u001b[1;32m")]
    [InlineData("{E", "\u001b[1;31m")]
    [InlineData("{F", "\u001b[1;35m")]
    [InlineData("{H", "\u001b[1;34m")]
    [InlineData("{J", "\u001b[0;33m")]
    [InlineData("{K", "\u001b[0;36m")]
    [InlineData("{L", "\u001b[1;37m")]
    [InlineData("{N", "\u001b[1;36m")]
    [InlineData("{P", "\u001b[1;33m")]
    [InlineData("{Q", "\u001b[0;32m")]
    [InlineData("{S", "\u001b[0;35m")]
    [InlineData("{T", "\u001b[0;31m")]
    [InlineData("{U", "\u001b[0;36m")]
    [InlineData("{V", "\u001b[0;37m")]
    [InlineData("{a", "\u001b[0;35m")]
    [InlineData("{e", "\u001b[1;34m")]
    [InlineData("{f", "\u001b[1;31m")]
    [InlineData("{h", "\u001b[1;34m")]
    [InlineData("{i", "\u001b[0;36m")]
    [InlineData("{j", "\u001b[1;33m")]
    [InlineData("{l", "\u001b[1;36m")]
    public void ChannelTokensUseTheirDefaults(string token, string expected)
    {
        Assert.Equal(expected, Transform(token));
    }

    [Fact]
    public void WitnessTokenFallsBackToReset()
    {
        Assert.Equal(Escape + "0m", Transform("{k"));
    }

    [Fact]
    public void ChannelOverrideReplacesTheDefault()
    {
        AnsiChannelPalette palette = new();
        palette[AnsiChannel.Say] = 1;
        AnsiColorState state = new(true, 0, palette);

        Assert.Equal("\u001b[0;31m", Transform("{S", state));
    }

    [Theory]
    [InlineData(9, "\u001b[1;31m")]
    [InlineData(15, "\u001b[1;37m")]
    [InlineData(16, "\u001b[0;30m")]
    public void ChannelOverrideSelectionMapsToColour(byte selection, string expected)
    {
        AnsiChannelPalette palette = new();
        palette[AnsiChannel.Say] = selection;
        AnsiColorState state = new(true, 0, palette);

        Assert.Equal(expected, Transform("{S", state));
    }

    [Fact]
    public void DisabledStateStripsTheTokens()
    {
        Assert.Equal("red", Transform("{Rred{x", AnsiColorState.Plain));
    }

    [Fact]
    public void DefaultForegroundIsAppliedAfterReset()
    {
        AnsiColorState state = new(true, 1, null);

        // {x is a plain reset; the unknown token and the witness token fall through
        // to colour_clear, which resets and then applies the stored colour.
        Assert.Equal("\u001b[0m", Transform("{x", state));
        Assert.Equal("\u001b[0m\u001b[0;31m", Transform("{q", state));
        Assert.Equal("\u001b[0m\u001b[0;31m", Transform("{k", state));
    }

    [Fact]
    public void NonAsciiTextIsEncodedAsUtf8()
    {
        Assert.Equal("café", Transform("café"));
    }
}
