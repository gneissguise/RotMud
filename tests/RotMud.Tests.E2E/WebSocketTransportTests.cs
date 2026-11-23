using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using RotMud.Server.Net;

namespace RotMud.Tests.E2E;

[Collection("Kestrel")]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class WebSocketTransportTests : IClassFixture<RotMudServerFactory>
{
    private const string DefaultPrompt = "<100hp 100m 100mv> ";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly RotMudServerFactory _factory;

    public WebSocketTransportTests(RotMudServerFactory factory)
    {
        _factory = factory;
    }

    private readonly record struct Frame(WebSocketMessageType Type, string Payload);

    [Fact]
    public async Task UpgradeDeliversServerHelloFirst()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        Frame frame = await ReadFrameAsync(socket, cts.Token);

        Assert.Equal(WebSocketMessageType.Binary, frame.Type);

        using JsonDocument document = JsonDocument.Parse(frame.Payload);
        Assert.Equal("server.hello", document.RootElement.GetProperty("type").GetString());
        Assert.Equal(1, document.RootElement.GetProperty("protocol").GetInt32());
        Assert.Equal(254, document.RootElement.GetProperty("maxLine").GetInt32());
    }

    [Fact]
    public async Task LoginMasksThePasswordAndThenReachesPlay()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await ReadUntilAsync(socket, frame => Text(frame, "wish to be known"), cts.Token);

        await SendTextAsync(socket, "Prober\n", cts.Token);
        Frame masked = await ReadUntilAsync(socket, frame => EchoFrame(frame, mask: true), cts.Token);
        Assert.Contains("\"mask\":true", masked.Payload, StringComparison.Ordinal);

        await SendTextAsync(socket, "hunter2\n", cts.Token);
        Frame unmasked = await ReadUntilAsync(socket, frame => EchoFrame(frame, mask: false), cts.Token);
        Assert.Contains("\"mask\":false", unmasked.Payload, StringComparison.Ordinal);

        Frame welcome = await ReadUntilAsync(socket, frame => Text(frame, "Welcome, Prober."), cts.Token);

        Assert.EndsWith(DefaultPrompt, welcome.Payload, StringComparison.Ordinal);
        // The prompt has no trailing newline, so the browser keeps the cursor on it.
        Assert.DoesNotContain("\r\n", welcome.Payload[^DefaultPrompt.Length..], StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookProducesOutputFollowedByAPrompt()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await LoginAsync(socket, "Looker", cts.Token);
        await SendTextAsync(socket, "look\n", cts.Token);

        Frame frame = await ReadUntilAsync(socket, candidate => candidate.Type == WebSocketMessageType.Text, cts.Token);

        Assert.EndsWith(DefaultPrompt, frame.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SayReachesTheSpeakerThroughTheInterpreter()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await LoginAsync(socket, "Orator", cts.Token);
        await SendTextAsync(socket, "say hello there\n", cts.Token);

        Frame frame = await ReadUntilAsync(socket, candidate => Text(candidate, "hello there"), cts.Token);

        Assert.Contains("You ", frame.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ScrollRowReachesTheInterpreterThroughTheTransport()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await LoginAsync(socket, "Pager", cts.Token);
        await SendTextAsync(socket, "scroll\n", cts.Token);

        // The only rows left without a handler are the immortal OLC editors, so this pins a
        // newly bound player row instead of the not-available-yet reply.
        await ReadUntilAsync(
            socket,
            candidate => Text(candidate, "You currently display 24 lines per page."),
            cts.Token);
    }

    [Fact]
    public async Task UnknownWordSaysHuh()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await LoginAsync(socket, "Typer", cts.Token);
        await SendTextAsync(socket, "womble\n", cts.Token);

        await ReadUntilAsync(socket, candidate => Text(candidate, "Huh?"), cts.Token);
    }

    [Fact]
    public async Task SocialPlaysInsteadOfSayingHuh()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await LoginAsync(socket, "Slogger", cts.Token);
        await SendTextAsync(socket, "smile\n", cts.Token);

        Frame frame = await ReadUntilAsync(socket, candidate => Text(candidate, "You smile happily."), cts.Token);

        Assert.DoesNotContain("Huh?", frame.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ScoreShowsTheCharacterSheet()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await LoginAsync(socket, "Auditor", cts.Token);
        await SendTextAsync(socket, "score\n", cts.Token);

        await ReadUntilAsync(socket, candidate => Text(candidate, "You have scored"), cts.Token);
    }

    [Fact]
    public async Task WhoListsTheLoggedInPlayer()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await LoginAsync(socket, "Roster", cts.Token);
        await SendTextAsync(socket, "who\n", cts.Token);

        await ReadUntilAsync(socket, candidate => Text(candidate, "Roster"), cts.Token);
    }

    [Fact]
    public async Task QuitSaysFarewellWithoutAPromptAndClosesNormally()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await LoginAsync(socket, "Quitter", cts.Token);
        await SendTextAsync(socket, "quit\n", cts.Token);

        StringBuilder output = new();
        int closeCode;

        while (true)
        {
            Frame frame = await ReadFrameAsync(socket, cts.Token);

            if (frame.Type == WebSocketMessageType.Close)
            {
                closeCode = (int)(socket.CloseStatus ?? WebSocketCloseStatus.Empty);
                break;
            }

            output.Append(frame.Payload);
        }

        string farewell = output.ToString();

        Assert.Contains("Reality is attacking you!", farewell, StringComparison.Ordinal);
        Assert.Contains("UNSPEAKABLE things to you!", farewell, StringComparison.Ordinal);
        Assert.DoesNotContain(DefaultPrompt, farewell, StringComparison.Ordinal);
        Assert.Equal((int)WebSocketCloseStatus.NormalClosure, closeCode);
    }

    [Fact]
    public async Task TwoLinesInOneFrameDispatchOnePerPulse()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await LoginAsync(socket, "Burst", cts.Token);
        await SendTextAsync(socket, "look\nlook\n", cts.Token);

        Frame first = await ReadUntilAsync(socket, candidate => candidate.Type == WebSocketMessageType.Text, cts.Token);
        Frame second = await ReadUntilAsync(socket, candidate => candidate.Type == WebSocketMessageType.Text, cts.Token);

        Assert.EndsWith(DefaultPrompt, first.Payload, StringComparison.Ordinal);
        Assert.EndsWith(DefaultPrompt, second.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OverlongLineIsReportedAndTheConnectionStaysOpen()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await ReadUntilAsync(socket, frame => Text(frame, "wish to be known"), cts.Token);
        await SendTextAsync(socket, new string('a', 255) + "\n", cts.Token);

        Frame error = await ReadUntilAsync(socket, frame => Contains(frame, "server.error"), cts.Token);
        Assert.Contains("line-too-long", error.Payload, StringComparison.Ordinal);

        // The socket is still usable: a valid name advances to the password prompt.
        await SendTextAsync(socket, "StillHere\n", cts.Token);
        Frame next = await ReadUntilAsync(socket, frame => Text(frame, "Password:"), cts.Token);
        Assert.Equal(WebSocketMessageType.Text, next.Type);
    }

    [Fact]
    public async Task InvalidUtf8ClosesWithInvalidPayload()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await SendRawAsync(socket, [0xFF, 0xFE, 0xFD], WebSocketMessageType.Text, cts.Token);

        Assert.Equal(1007, await WaitForCloseAsync(socket, cts.Token));
    }

    [Fact]
    public async Task MalformedControlJsonIsReportedWithoutClosing()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await SendRawAsync(socket, Encoding.UTF8.GetBytes("not json"), WebSocketMessageType.Binary, cts.Token);

        Frame error = await ReadUntilAsync(socket, frame => Contains(frame, "server.error"), cts.Token);
        Assert.Contains("bad-control-frame", error.Payload, StringComparison.Ordinal);

        await SendTextAsync(socket, "Alive\n", cts.Token);
        await ReadUntilAsync(socket, frame => Text(frame, "Password:"), cts.Token);
    }

    [Fact]
    public async Task SixtyFiveLinesCloseTheSocket()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        string frame = string.Join('\n', Enumerable.Repeat("a", 65));
        await SendTextAsync(socket, frame, cts.Token);

        Assert.Equal(1008, await WaitForCloseAsync(socket, cts.Token));
    }

    [Fact]
    public async Task OversizedFrameClosesTheSocket()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await SendTextAsync(socket, new string('a', WebConstants.MaxFrameBytes + 64), cts.Token);

        Assert.Equal(1008, await WaitForCloseAsync(socket, cts.Token));
    }

    [Fact]
    public async Task UnsupportedProtocolVersionCloses()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await SendRawAsync(
            socket,
            Encoding.UTF8.GetBytes("""{ "type": "client.hello", "protocol": 99 }"""),
            WebSocketMessageType.Binary,
            cts.Token);

        Assert.Equal(4001, await WaitForCloseAsync(socket, cts.Token));
    }

    [Fact]
    public async Task ForeignOriginIsRejected()
    {
        using CancellationTokenSource cts = new(Timeout);

        WebSocketClient client = _factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = request => request.Headers.Origin = "http://evil.example";

        using WebSocket socket = await client.ConnectAsync(new Uri(_factory.Server.BaseAddress, "ws"), cts.Token);

        Assert.Equal(4003, await WaitForCloseAsync(socket, cts.Token));
    }

    private async Task<WebSocket> ConnectAsync(CancellationToken cancellationToken)
    {
        WebSocketClient client = _factory.Server.CreateWebSocketClient();
        return await client.ConnectAsync(new Uri(_factory.Server.BaseAddress, "ws"), cancellationToken);
    }

    // The name has to be one that no mobile answers to. The corpus this factory loads holds a green
    // tree snake called lister and a wizard called speaker, and the login rules refuse any name a
    // loaded mobile already answers to.
    private static async Task LoginAsync(WebSocket socket, string name, CancellationToken cancellationToken)
    {
        await ReadUntilAsync(socket, frame => Text(frame, "wish to be known"), cancellationToken);
        await SendTextAsync(socket, name + "\n", cancellationToken);
        await ReadUntilAsync(socket, frame => EchoFrame(frame, mask: true), cancellationToken);
        await SendTextAsync(socket, "hunter2\n", cancellationToken);
        await ReadUntilAsync(socket, frame => Text(frame, "Welcome, " + name + "."), cancellationToken);
    }

    private static bool Text(in Frame frame, string contains) =>
        frame.Type == WebSocketMessageType.Text && frame.Payload.Contains(contains, StringComparison.Ordinal);

    private static bool Contains(in Frame frame, string contains) =>
        frame.Payload.Contains(contains, StringComparison.Ordinal);

    private static bool EchoFrame(in Frame frame, bool mask) =>
        frame.Type == WebSocketMessageType.Binary
        && frame.Payload.Contains("\"server.echo\"", StringComparison.Ordinal)
        && frame.Payload.Contains(mask ? "\"mask\":true" : "\"mask\":false", StringComparison.Ordinal);

    private static async Task<Frame> ReadFrameAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[16 * 1024];
        WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, cancellationToken);

        if (result.MessageType == WebSocketMessageType.Close)
        {
            return new Frame(WebSocketMessageType.Close, socket.CloseStatus?.ToString() ?? "closed");
        }

        return new Frame(result.MessageType, Encoding.UTF8.GetString(buffer, 0, result.Count));
    }

    private static async Task<Frame> ReadUntilAsync(
        WebSocket socket,
        Func<Frame, bool> predicate,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            Frame frame = await ReadFrameAsync(socket, cancellationToken);

            if (frame.Type == WebSocketMessageType.Close)
            {
                Assert.Fail($"The connection closed before the expected frame arrived: {frame.Payload}");
            }

            if (predicate(frame))
            {
                return frame;
            }
        }
    }

    private static async Task<int> WaitForCloseAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        while (true)
        {
            Frame frame = await ReadFrameAsync(socket, cancellationToken);

            if (frame.Type == WebSocketMessageType.Close)
            {
                return (int)(socket.CloseStatus ?? WebSocketCloseStatus.Empty);
            }
        }
    }

    private static async Task SendTextAsync(WebSocket socket, string text, CancellationToken cancellationToken) =>
        await SendRawAsync(socket, Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, cancellationToken);

    private static async Task SendRawAsync(
        WebSocket socket,
        byte[] payload,
        WebSocketMessageType messageType,
        CancellationToken cancellationToken) =>
        await socket.SendAsync(payload, messageType, endOfMessage: true, cancellationToken);
}
