using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using RotMud.TestKit.Infrastructure;

namespace RotMud.Tests.E2E;

/// <summary>
/// The journeys a real Kestrel host and a real socket are needed for: what a browser client sees
/// from the first frame to the close handshake, and the handshake checks that happen before there
/// is a socket at all.
/// </summary>
/// <remarks>
/// The frame-level cases, fragmentation, the byte and line limits, NUL and invalid UTF-8, the
/// control frames, and the protocol version, live in <c>SessionConnectionLoopTests</c> over a
/// scripted socket, because none of them needs a listener to be true. What is left here is the part
/// a scripted socket cannot answer: that the pipeline delivers a journey end to end, and that the
/// origin check runs before the upgrade.
/// </remarks>
[Collection("Kestrel")]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class WebSocketTransportTests : IClassFixture<RotMudServerFactory>
{
    private const string DefaultPrompt = "<100hp 100m 100mv> ";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly RotMudServerFactory _factory;

    public WebSocketTransportTests(RotMudServerFactory factory) => _factory = factory;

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
    public async Task MotdAcknowledgementWaitsUntilAuthenticationCompletes()
    {
        int framesRead = 0;
        int linesSent = 0;
        (bool IsBinary, string Payload)[] frames =
        [
            (false, "password processing"),
            (true, LoginHandshake.ReadMotdState),
            (true, LoginHandshake.PlayingState),
        ];

        await LoginHandshake.AcknowledgeMotdAsync(
            (line, _) =>
            {
                Assert.Equal(2, framesRead);
                Assert.Equal("\n", line);
                linesSent++;
                return Task.CompletedTask;
            },
            _ => Task.FromResult(frames[framesRead++]),
            TestContext.Current.CancellationToken);

        Assert.Equal(1, linesSent);
        Assert.Equal(3, framesRead);
    }

    [Fact]
    public async Task LoginMasksThePasswordAndThenReachesPlay()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await ConnectAsync(cts.Token);

        await ReadUntilAsync(socket, frame => Text(frame, "wish to use"), cts.Token);
        await SendTextAsync(socket, "Prober\n", cts.Token);

        bool masked = false;
        bool unmasked = false;

        foreach (LoginHandshake.Step step in LoginHandshake.DirectCreation("hunter2"))
        {
            Frame prompt = await ReadUntilAsync(
                socket,
                candidate =>
                {
                    masked |= EchoFrame(candidate, mask: true);
                    unmasked |= EchoFrame(candidate, mask: false);

                    return Text(candidate, step.Prompt);
                },
                cts.Token);

            Assert.False(string.IsNullOrEmpty(prompt.Payload));

            await SendTextAsync(socket, step.Answer + "\n", cts.Token);
        }

        await AcknowledgeMotdAsync(socket, cts.Token);
        Frame greeting = await ReadUntilAsync(socket, frame => Text(frame, LoginHandshake.WelcomeLine), cts.Token);

        Frame last = Text(greeting, DefaultPrompt) ? greeting : await ReadUntilAsync(
            socket,
            candidate =>
            {
                masked |= EchoFrame(candidate, mask: true);
                unmasked |= EchoFrame(candidate, mask: false);

                return Text(candidate, DefaultPrompt);
            },
            cts.Token);

        Assert.True(masked, "the terminal was never told to mask a typed password");
        Assert.True(unmasked, "the terminal was never unmasked after the password exchange");
        Assert.EndsWith(DefaultPrompt, last.Payload, StringComparison.Ordinal);
        // The prompt has no trailing newline, so the browser keeps the cursor on it.
        Assert.DoesNotContain("\r\n", last.Payload[^DefaultPrompt.Length..], StringComparison.Ordinal);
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
        int opening = farewell.IndexOf("Reality is attacking you!", StringComparison.Ordinal);

        Assert.True(opening >= 0, $"the farewell never arrived. Saw: {farewell}");
        Assert.Contains("UNSPEAKABLE things to you!", farewell, StringComparison.Ordinal);

        // The prompt the login left behind is not the subject: once the farewell starts, nothing
        // draws a prompt and the socket closes normally.
        Assert.DoesNotContain(DefaultPrompt, farewell[opening..], StringComparison.Ordinal);
        Assert.Equal((int)WebSocketCloseStatus.NormalClosure, closeCode);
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
        await ReadUntilAsync(socket, frame => Text(frame, "wish to use"), cancellationToken);
        await SendTextAsync(socket, name + "\n", cancellationToken);

        // A name the host has never seen runs the creation states, which is the walk the
        // production login takes and the reason a probe cannot simply type a password.
        foreach (LoginHandshake.Step step in LoginHandshake.DirectCreation("hunter2"))
        {
            await ReadUntilAsync(socket, frame => Text(frame, step.Prompt), cancellationToken);
            await SendTextAsync(socket, step.Answer + "\n", cancellationToken);
        }

        await AcknowledgeMotdAsync(socket, cancellationToken);
        Frame greeting = await ReadUntilAsync(socket, frame => Text(frame, LoginHandshake.WelcomeLine), cancellationToken);

        // The greeting frame carries the arrival look and the prompt, but they can arrive as their
        // own frame, so the walk ends where a player would start typing.
        if (!Text(greeting, DefaultPrompt))
        {
            await ReadUntilAsync(socket, frame => Text(frame, DefaultPrompt), cancellationToken);
        }
    }

    /// <summary>Reads and acknowledges the message of the day every login prints.</summary>
    /// <param name="socket">Connection that just authenticated.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes once the session is in the world.</returns>
    private static Task AcknowledgeMotdAsync(WebSocket socket, CancellationToken cancellationToken) =>
        LoginHandshake.AcknowledgeMotdAsync(
            (text, token) => SendTextAsync(socket, text, token),
            async token =>
            {
                Frame frame = await ReadFrameAsync(socket, token);

                return (frame.Type == WebSocketMessageType.Binary, frame.Payload);
            },
            cancellationToken);

    private static bool Text(in Frame frame, string contains) =>
        frame.Type == WebSocketMessageType.Text && frame.Payload.Contains(contains, StringComparison.Ordinal);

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
        await socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
}
