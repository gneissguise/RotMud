using System.Text;
using RotMud.Server.Net;

namespace RotMud.Tests.Security;

/// <summary>
/// The payload limits the transport refuses: a control frame over its byte cap, a text frame over
/// its line cap, an oversized or empty control payload, invalid UTF-8, and a NUL the line reader
/// has to report so the session can close with 1007.
/// </summary>
/// <remarks>
/// Two readers, one class, because a limit is only meaningful beside the reader that enforces it:
/// the frame cap and the line cap are the pair a client has to stay inside, and a case that moved
/// one without the other would read as covered while half the bound was untested. The 64-line cap
/// and the 8 KiB control cap are the numbers the security model states, so a change to either has
/// to change a case here.
/// </remarks>
[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class LimitsTests
{
    private static ControlReadResult Read(string json, out ClientControlMessage message) =>
        ControlMessageReader.TryRead(Encoding.UTF8.GetBytes(json), out message);

    [Fact]
    public void ParsesClientHello()
    {
        ControlReadResult result = Read(
            """{ "type": "client.hello", "protocol": 1, "client": "xterm.js/5.5" }""",
            out ClientControlMessage message);

        Assert.Equal(ControlReadResult.Ok, result);
        Assert.Equal(ClientControlKind.Hello, message.Kind);
        Assert.Equal(1, message.Protocol);
        Assert.Equal("xterm.js/5.5", message.ClientName);
    }

    [Fact]
    public void ParsesClientResize()
    {
        ControlReadResult result = Read("""{ "type": "client.resize", "cols": 120, "rows": 40 }""", out ClientControlMessage message);

        Assert.Equal(ControlReadResult.Ok, result);
        Assert.Equal(ClientControlKind.Resize, message.Kind);
        Assert.Equal(120, message.Columns);
        Assert.Equal(40, message.Rows);
    }

    [Fact]
    public void ParsesClientPong()
    {
        ControlReadResult result = Read("""{ "type": "client.pong", "nonce": 1730000000 }""", out ClientControlMessage message);

        Assert.Equal(ControlReadResult.Ok, result);
        Assert.Equal(ClientControlKind.Pong, message.Kind);
        Assert.Equal(1730000000L, message.Nonce);
    }

    [Fact]
    public void UnknownTypeIsIgnoredRatherThanRejected()
    {
        ControlReadResult result = Read("""{ "type": "client.unknown" }""", out ClientControlMessage message);

        Assert.Equal(ControlReadResult.Ok, result);
        Assert.Equal(ClientControlKind.Unknown, message.Kind);
    }

    [Fact]
    public void UnknownFieldsAreIgnoredIncludingNestedValues()
    {
        ControlReadResult result = Read(
            """{ "type": "client.resize", "extra": { "deep": [1, 2, 3] }, "cols": 80 }""",
            out ClientControlMessage message);

        Assert.Equal(ControlReadResult.Ok, result);
        Assert.Equal(80, message.Columns);
    }

    [Theory]
    [InlineData("{ }")]
    [InlineData("""{ "protocol": 1 }""")]
    [InlineData("""{ "type": "client.hello", "type": "client.pong" }""")]
    [InlineData("""{ "type": "client.hello" } trailing""")]
    [InlineData("""[ { "type": "client.hello" } ]""")]
    [InlineData("""{ "type": "client.hello", }""")]
    [InlineData("not json")]
    [InlineData("""{ "type": 5 }""")]
    public void RejectsMalformedFrames(string json)
    {
        ControlReadResult result = Read(json, out _);

        Assert.Equal(ControlReadResult.Malformed, result);
    }

    [Fact]
    public void RejectsOversizedFrames()
    {
        string padding = new('a', WebConstants.MaxControlBytes);
        ControlReadResult result = Read($$"""{ "type": "client.hello", "client": "{{padding}}" }""", out _);

        Assert.Equal(ControlReadResult.TooLarge, result);
    }

    [Fact]
    public void RejectsEmptyPayload()
    {
        Assert.Equal(ControlReadResult.Malformed, ControlMessageReader.TryRead([], out _));
    }

    [Fact]
    public void RejectsATruncatedUtf8String()
    {
        byte[] frame =
        [
            .. "{\"type\":\"client.hello\",\"client\":\"fu"u8,
            0xC3,
            (byte)'"',
            (byte)'}',
        ];

        Assert.Equal(ControlReadResult.Malformed, ControlMessageReader.TryRead(frame, out _));
    }

    private static List<string> ReadLines(string text)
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
        Assert.Equal(expected, ReadLines(frame));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r\r\n\n")]
    public void ATerminatorOnlyFrameYieldsOneEmptyLine(string frame)
    {
        Assert.Equal([string.Empty], ReadLines(frame));
    }

    [Fact]
    public void ConsecutiveDifferentTerminatorsAreOneBreak()
    {
        Assert.Equal(["say hi", "north"], ReadLines("say hi\n\rnorth"));
    }

    [Fact]
    public void RepeatedSameTerminatorsStillBreakOnEachLine()
    {
        Assert.Equal(["a", "b"], ReadLines("a\n\nb"));
    }

    [Fact]
    public void EmptyFrameYieldsNothing()
    {
        Assert.Empty(ReadLines(string.Empty));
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
