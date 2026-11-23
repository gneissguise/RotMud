using System.Text;
using RotMud.Server.Net;

namespace RotMud.Tests.Security;

[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class ControlMessageReaderTests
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
}
