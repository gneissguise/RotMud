using RotMud.TestKit;

namespace RotMud.Tests.Unit;

/// <summary>
/// The helper the scale cases read captured output through: two representations of the same code,
/// and the one token that is not a code.
/// </summary>
/// <remarks>
/// A helper that silently removes too much makes every assertion that goes through it pass, so it
/// gets cases of its own rather than being trusted because the cases that use it are green.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ColourTextTests
{
    [Fact]
    public void Plain_RemovesBraceTokens()
    {
        Assert.Equal(
            "Visible Mortals: [  1 Mag] Swarmaa",
            ColourText.Plain("{xVisible {GMortals{x: {R[  1 {yMag] Swarmaa{x"));
    }

    [Fact]
    public void Plain_RemovesAnsiSgrRuns()
    {
        Assert.Equal(
            "Players found: 50",
            ColourText.Plain("\u001b[1;34mPlayers found: \u001b[1;37m50\u001b[0m"));
    }

    [Fact]
    public void Plain_KeepsTheOneBraceTokenThatProducesACharacter()
    {
        // `{{` is the literal, so two braces become one, and the trailing `{x` is a reset.
        Assert.Equal("say {hi}", ColourText.Plain("say {{hi{x}"));
    }

    [Fact]
    public void Plain_LeavesTextWithNoCodesAlone()
    {
        const string text = "You receive 7 experience points.\n\r";

        Assert.Equal(text, ColourText.Plain(text));
    }
}
