using RotMud.Server.Net;

namespace RotMud.Tests.Security;

[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class TextFrameLineReaderTests
{
    private static List<string> Read(string text)
    {
        List<string> lines = [];
        TextFrameLineReader reader = new(text);

        while (reader.TryReadLine(out ReadOnlySpan<char> line))
        {
            lines.Add(new string(line));
        }

        return lines;
    }

    [Theory]
    [InlineData("look", new[] { "look" })]
    [InlineData("look\n", new[] { "look" })]
    [InlineData("look\r", new[] { "look" })]
    [InlineData("look\r\n", new[] { "look" })]
    [InlineData("a\nb", new[] { "a", "b" })]
    [InlineData("a\r\nb\r\n", new[] { "a", "b" })]
    [InlineData("a\r\n\r\nb", new[] { "a", "b" })]
    public void SplitsLinesOnAnyTerminator(string frame, string[] expected)
    {
        Assert.Equal(expected, Read(frame));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r\r\n\n")]
    public void ATerminatorOnlyFrameYieldsOneEmptyLine(string frame)
    {
        Assert.Equal([string.Empty], Read(frame));
    }

    [Fact]
    public void ConsecutiveDifferentTerminatorsAreOneBreak()
    {
        Assert.Equal(["say hi", "north"], Read("say hi\n\rnorth"));
    }

    [Fact]
    public void RepeatedSameTerminatorsStillBreakOnEachLine()
    {
        Assert.Equal(["a", "b"], Read("a\n\nb"));
    }

    [Fact]
    public void EmptyFrameYieldsNothing()
    {
        Assert.Empty(Read(string.Empty));
    }

    [Fact]
    public void NulIsDetected()
    {
        TextFrameLineReader reader = new("look\0");

        Assert.True(reader.ContainsNul);
    }

    [Fact]
    public void SixtyFourLinesAreAccepted()
    {
        TextFrameLineReader reader = new(string.Join('\n', Enumerable.Repeat("a", 64)));

        while (reader.TryReadLine(out _))
        {
        }

        Assert.Equal(64, reader.LinesRead);
        Assert.False(reader.OverLineLimit);
    }

    [Fact]
    public void SixtyFiveLinesExceedTheLimit()
    {
        TextFrameLineReader reader = new(string.Join('\n', Enumerable.Repeat("a", 65)));

        while (reader.TryReadLine(out _))
        {
        }

        Assert.Equal(65, reader.LinesRead);
        Assert.True(reader.OverLineLimit);
    }
}
