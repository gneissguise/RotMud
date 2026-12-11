using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RotMud.Core.Domain;
using RotMud.Server.Net;
using RotMud.TestKit.Infrastructure;

namespace RotMud.Tests.E2E;

/// <summary>
/// Fifty players on fifty real sockets, which is the one thing an in-process crowd cannot prove: that
/// the transport, the login walk, the pulse loop, and the session index all agree about who is here.
/// </summary>
/// <remarks>
/// <para>
/// <c>PlayerScaleTests</c> covers the crowds that a command sees, over sessions registered the way
/// the loop's own attach path registers them. What it cannot see is the path itself: fifty upgrades,
/// fifty login walks interleaved on one pulse, fifty rows in one listing, and fifty teardowns that
/// have to leave the registry and the world empty. That is the shape a busy evening has, and every
/// part of it is a different component from the one the in-process cases drive.
/// </para>
/// <para>
/// The names are letters only because the login rules refuse a digit, and they are prefixed so the
/// teardown case can count what is left of this class's own crowd rather than every character the
/// host ever made.
/// </para>
/// </remarks>
[Collection(TestCollections.Kestrel)]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public sealed class ConcurrentPlayerTests : IClassFixture<RotMudServerFactory>
{
    private const int Crowd = 50;

    private const string NamePrefix = "Swarm";

    /// <summary>
    /// Fifty logins at once, one listing that has to name all fifty, and fifty quits that have to
    /// leave nothing behind.
    /// </summary>
    /// <remarks>
    /// One case rather than three, because the three claims are only meaningful together: a listing
    /// that saw fifty is worthless if the teardown leaks, and a teardown is only exercised once fifty
    /// sessions really existed. The ceiling is generous, because fifty sockets through an in-memory
    /// host on a shared machine is still fifty sockets.
    /// </remarks>
    [Fact]
    public async Task FiftyPlayersLogInSeeEachOtherAndAllLeave()
    {
        SessionRegistry registry = _factory.Services.GetRequiredService<SessionRegistry>();
        int before = registry.Count;

        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(120));

        Stopwatch elapsed = Stopwatch.StartNew();

        string[] names = [.. Enumerable.Range(0, Crowd).Select(SwarmName)];

        WebSocket[] sockets = await Task.WhenAll(names.Select(name => ConnectAndLoginAsync(name, cts.Token)));

        try
        {
            Assert.Equal(before + Crowd, registry.Count);

            // One player reads the list. Every name has to be in it, and the count line has to
            // agree with the number of rows.
            string listing = await WhoAsync(sockets[0], cts.Token);

            foreach (string name in names)
            {
                Assert.Contains(name, listing, StringComparison.Ordinal);
            }

            Assert.Contains($"Players found: {Crowd}", listing, StringComparison.Ordinal);

            await Task.WhenAll(sockets.Select(QuitAsync));

            // Teardown is posted to the pulse loop, so the registry empties before the world does.
            // Both are asserted, because a session that leaves the world with a registry row is the
            // leak the loop's queue exists to prevent.
            await WaitUntilAsync(
                () => registry.Count == before,
                $"the registry still held {registry.Count - before} sessions after every quit");

            MudWorld world = _factory.Services.GetRequiredService<MudWorld>();

            await WaitUntilAsync(
                () => !world.Characters.Any(character => character.Name.StartsWith(NamePrefix, StringComparison.Ordinal)),
                "the world still held characters the crowd made after every quit");
        }
        finally
        {
            foreach (WebSocket socket in sockets)
            {
                socket.Dispose();
            }
        }

        elapsed.Stop();

        // Fifty logins, one listing, fifty quits, and a drained loop, inside a ceiling rather than a
        // timeout: the point is that the cost is linear in the crowd.
        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(90), $"Fifty concurrent players took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// A name the login rules accept: one capital, then letters and at most twelve of them, with a
    /// two letter suffix so fifty fit in one scheme. Two capitals in a row is refused outright, which
    /// is why the suffix is lowercase.
    /// </summary>
    private static string SwarmName(int index) =>
        NamePrefix + (char)('a' + (index / 26)) + (char)('a' + (index % 26));

    private async Task<WebSocket> ConnectAndLoginAsync(string name, CancellationToken cancellationToken)
    {
        WebSocketClient client = _factory.Server.CreateWebSocketClient();
        WebSocket socket = await client
            .ConnectAsync(new Uri(_factory.Server.BaseAddress, "ws"), cancellationToken)
            .ConfigureAwait(false);

        await ReadUntilAsync(socket, "wish to use", cancellationToken).ConfigureAwait(false);
        await SendAsync(socket, name + "\n", cancellationToken).ConfigureAwait(false);

        // A name this store has never seen is confirmed and then walked through the creation
        // states, which is the login every player takes the first time.
        foreach (LoginHandshake.Step step in LoginHandshake.DirectCreation("hunter2"))
        {
            await ReadUntilAsync(socket, step.Prompt, cancellationToken).ConfigureAwait(false);
            await SendAsync(socket, step.Answer + "\n", cancellationToken).ConfigureAwait(false);
        }

        await AcknowledgeMotdAsync(socket, cancellationToken).ConfigureAwait(false);
        await ReadUntilAsync(socket, LoginHandshake.WelcomeLine, cancellationToken).ConfigureAwait(false);

        return socket;
    }

    private static async Task<string> WhoAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        // The listing is written whole rather than paged, so it arrives as one text message after
        // the command's echo. Colours are stripped because the count line has a token between the
        // label and the number.
        await SendAsync(socket, "who\n", cancellationToken).ConfigureAwait(false);

        string text = await ReadUntilAsync(socket, "Players found:", cancellationToken).ConfigureAwait(false);

        return ColourText.Plain(text);
    }

    private static async Task QuitAsync(WebSocket socket)
    {
        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(30));

        await SendAsync(socket, "quit\n", cts.Token).ConfigureAwait(false);

        while (true)
        {
            string frame = await ReceiveAsync(socket, cts.Token).ConfigureAwait(false);

            if (frame.Length == 0)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Waits for a condition the loop produces, then fails with what did not happen.
    /// </summary>
    /// <remarks>
    /// The budget is its own rather than the test's token: a teardown that never runs has to report
    /// the row it left behind, and a cancellation that unwound the wait would report a cancelled
    /// task instead of the leak.
    /// </remarks>
    private static async Task WaitUntilAsync(Func<bool> condition, string failure)
    {
        Stopwatch waited = Stopwatch.StartNew();

        while (waited.Elapsed < TimeSpan.FromSeconds(30))
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(50).ConfigureAwait(false);
        }

        Assert.Fail($"Waited thirty seconds and {failure}.");
    }

    private static async Task SendAsync(WebSocket socket, string text, CancellationToken cancellationToken) =>
        await socket
            .SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, endOfMessage: true, cancellationToken)
            .ConfigureAwait(false);

    /// <summary>Reads one whole message, however many frames it arrives in.</summary>
    /// <returns>The text, or an empty string once the peer has closed.</returns>
    private static async Task<string> ReceiveAsync(WebSocket socket, CancellationToken cancellationToken) =>
        (await ReceiveTypedAsync(socket, cancellationToken).ConfigureAwait(false)).Payload;

    /// <summary>
    /// Reads one whole message and keeps its type, which the state handshake needs: the control
    /// frames are the only binary messages.
    /// </summary>
    /// <returns>The message type and text, or an empty payload once the peer has closed.</returns>
    private static async Task<(bool IsBinary, string Payload)> ReceiveTypedAsync(
        WebSocket socket,
        CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[16 * 1024];
        StringBuilder message = new();

        while (true)
        {
            ValueWebSocketReceiveResult result = await socket
                .ReceiveAsync(buffer.AsMemory(), cancellationToken)
                .ConfigureAwait(false);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                return (false, string.Empty);
            }

            message.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));

            if (result.EndOfMessage)
            {
                return (result.MessageType == WebSocketMessageType.Binary, message.ToString());
            }
        }
    }

    /// <summary>Acknowledges the message of the day every login prints.</summary>
    /// <param name="socket">Connection that just authenticated.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes once the session is in the world.</returns>
    private static Task AcknowledgeMotdAsync(WebSocket socket, CancellationToken cancellationToken) =>
        LoginHandshake.AcknowledgeMotdAsync(
            (text, token) => SendAsync(socket, text, token),
            token => ReceiveTypedAsync(socket, token),
            cancellationToken);

    private static async Task<string> ReadUntilAsync(WebSocket socket, string needle, CancellationToken cancellationToken)
    {
        StringBuilder seen = new();

        while (true)
        {
            string frame = await ReceiveAsync(socket, cancellationToken).ConfigureAwait(false);

            if (frame.Length == 0)
            {
                Assert.Fail($"The connection closed before '{needle}' arrived. It said: {seen}");
            }

            if (frame.Contains(needle, StringComparison.Ordinal))
            {
                return frame;
            }

            seen.Append(frame);
        }
    }

    private readonly RotMudServerFactory _factory;

    public ConcurrentPlayerTests(RotMudServerFactory factory) => _factory = factory;
}
