using System.Buffers;
using System.Text;
using System.Text.Json;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ControlMessageWriterTests
{
    private static JsonDocument Write(Action<ArrayBufferWriter<byte>> build)
    {
        ArrayBufferWriter<byte> output = new();
        build(output);

        return JsonDocument.Parse(Encoding.UTF8.GetString(output.WrittenSpan));
    }

    [Fact]
    public void HelloAdvertisesTheProtocolParameters()
    {
        using JsonDocument document = Write(staging => ControlMessageWriter.WriteHello(staging));
        JsonElement root = document.RootElement;

        Assert.Equal("server.hello", root.GetProperty("type").GetString());
        Assert.Equal(WebConstants.ProtocolVersion, root.GetProperty("protocol").GetInt32());
        Assert.Equal("utf-8", root.GetProperty("encoding").GetString());
        Assert.True(root.GetProperty("ansi").GetBoolean());
        Assert.Equal(CommandInput.MaxInputLength, root.GetProperty("maxLine").GetInt32());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EchoCarriesTheMaskFlag(bool mask)
    {
        using JsonDocument document = Write(staging => ControlMessageWriter.WriteEcho(staging, mask));

        Assert.Equal("server.echo", document.RootElement.GetProperty("type").GetString());
        Assert.Equal(mask, document.RootElement.GetProperty("mask").GetBoolean());
    }

    [Fact]
    public void StateUsesTheKebabWireName()
    {
        using JsonDocument document = Write(staging => ControlMessageWriter.WriteState(staging, ConnectionState.GetOldPassword));

        Assert.Equal("server.state", document.RootElement.GetProperty("type").GetString());
        Assert.Equal("get-old-password", document.RootElement.GetProperty("state").GetString());
    }

    [Fact]
    public void PingCarriesTheNonce()
    {
        using JsonDocument document = Write(staging => ControlMessageWriter.WritePing(staging, 1730000000));

        Assert.Equal("server.ping", document.RootElement.GetProperty("type").GetString());
        Assert.Equal(1730000000L, document.RootElement.GetProperty("nonce").GetInt64());
    }

    [Fact]
    public void ErrorCarriesCodeAndMessage()
    {
        using JsonDocument document = Write(staging => ControlMessageWriter.WriteError(staging, "line-too-long", "too long"));

        Assert.Equal("server.error", document.RootElement.GetProperty("type").GetString());
        Assert.Equal("line-too-long", document.RootElement.GetProperty("code").GetString());
        Assert.Equal("too long", document.RootElement.GetProperty("message").GetString());
    }
}
