using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="CommandInput"/>. The rules come from
/// <c>read_from_buffer</c> in <c>ROT1_4Src/src/comm.c:1475</c>: printable-only
/// filtering, backspace, the 254-character cap, blank lines becoming a space,
/// and the <c>!</c> repeat counters.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CommandInputTests
{
    [Fact]
    public void Canonicalize_KeepsPrintableAscii()
    {
        CommandInput input = new();

        CommandInputResult result = Canonicalize(input, "look guard", out string command);

        Assert.Equal(CommandInputResult.Accepted, result);
        Assert.Equal("look guard", command);
    }

    [Fact]
    public void Canonicalize_StopsAtTheFirstLineTerminator()
    {
        CommandInput input = new();

        Canonicalize(input, "look\r\nextra", out string command);

        Assert.Equal("look", command);
    }

    [Fact]
    public void Canonicalize_DropsControlCharacters()
    {
        CommandInput input = new();

        Canonicalize(input, "lo\tok\u0001", out string command);

        Assert.Equal("look", command);
    }

    [Fact]
    public void Canonicalize_AppliesBackspace()
    {
        CommandInput input = new();

        Canonicalize(input, "looX\bk", out string command);

        Assert.Equal("look", command);
    }

    [Fact]
    public void Canonicalize_IgnoresBackspaceAtTheStartOfTheLine()
    {
        CommandInput input = new();

        Canonicalize(input, "\b\blook", out string command);

        Assert.Equal("look", command);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    public void Canonicalize_TurnsABlankLineIntoASingleSpace(string line)
    {
        CommandInput input = new();

        CommandInputResult result = Canonicalize(input, line, out string command);

        Assert.Equal(CommandInputResult.Accepted, result);
        Assert.Equal(" ", command);
    }

    [Fact]
    public void Canonicalize_KeepsWhitespaceOnlyLinesAsTheyArrive()
    {
        CommandInput input = new();

        Canonicalize(input, "   ", out string command);

        Assert.Equal("   ", command);
    }

    [Fact]
    public void Canonicalize_AcceptsExactlyTheLengthLimit()
    {
        CommandInput input = new();
        string line = new('a', CommandInput.MaxInputLength);

        CommandInputResult result = Canonicalize(input, line, out string command);

        Assert.Equal(CommandInputResult.Accepted, result);
        Assert.Equal(CommandInput.MaxInputLength, command.Length);
    }

    [Fact]
    public void Canonicalize_RejectsLinesBeyondTheLengthLimit()
    {
        CommandInput input = new();
        string line = new('a', CommandInput.MaxInputLength + 1);

        CommandInputResult result = Canonicalize(input, line, out _);

        Assert.Equal(CommandInputResult.LineTooLong, result);
    }

    [Fact]
    public void Canonicalize_ExpandsBangToTheLastCommand()
    {
        CommandInput input = new();
        Canonicalize(input, "look", out _);

        Canonicalize(input, "!", out string command);

        Assert.Equal("look", command);
        Assert.Equal("look", input.LastCommand);
    }

    [Fact]
    public void Canonicalize_CountsRepeatsAndForcesQuit()
    {
        CommandInput input = new();
        List<CommandInputResult> results = [];

        for (int repeat = 1; repeat <= CommandInput.RepeatQuitCount + 1; repeat++)
        {
            CommandInputResult result = Canonicalize(input, "look", out string command);
            if (result != CommandInputResult.Accepted)
            {
                results.Add(result);
            }

            if (result == CommandInputResult.ForcedQuit)
            {
                Assert.Equal(CommandInput.ForcedQuitCommand, command);
            }
        }

        Assert.Equal(
            [CommandInputResult.RepeatWarning, CommandInputResult.RepeatLid, CommandInputResult.ForcedQuit],
            results);
        Assert.Equal(0, input.RepeatCount);
    }

    [Fact]
    public void Canonicalize_ResetsTheRepeatCounterWhenTheCommandChanges()
    {
        CommandInput input = new();
        for (int repeat = 0; repeat < 10; repeat++)
        {
            Canonicalize(input, "look", out _);
        }

        Canonicalize(input, "score", out _);

        Assert.Equal(0, input.RepeatCount);
        Assert.Equal("score", input.LastCommand);
    }

    private static CommandInputResult Canonicalize(CommandInput input, string line, out string command)
    {
        Span<char> buffer = stackalloc char[CommandInput.MaxInputLength];
        CommandInputResult result = input.Canonicalize(line, buffer, out int length);
        command = buffer[..length].ToString();
        return result;
    }
}
