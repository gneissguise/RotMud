using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RotMud.Core.Progression;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;
using RotMud.TestKit.Infrastructure;

namespace RotMud.Tests.E2E;

/// <summary>
/// A connection that ends is a session that ends, and a session that ends owes a save.
/// </summary>
/// <remarks>
/// <para>
/// The transport detaches a character as soon as the socket goes away, which ROT 1.4 never does:
/// the source leaves a lost client link-dead in the world until <c>check_reconnect</c> collects
/// it, so nothing is lost by a dropped socket there. Here the character leaves the world
/// immediately, which means the snapshot has to be queued first, and the queue is what this file
/// reads back.
/// </para>
/// <para>
/// These cases need <see cref="PersistentLoginServerFactory"/> rather than
/// <see cref="RotMudServerFactory"/>: a development login is a transient character that updates
/// no row, so there would be nothing to read back.
/// </para>
/// </remarks>
[Collection("Kestrel")]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class SessionEndPersistenceTests : IClassFixture<PersistentLoginServerFactory>
{
    private const string Password = "hunter2";
    private const string Title = "The scribbler";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan SaveDeadline = TimeSpan.FromSeconds(20);

    private readonly PersistentLoginServerFactory _factory;

    public SessionEndPersistenceTests(PersistentLoginServerFactory factory)
    {
        _factory = factory;
    }

    private readonly record struct Frame(WebSocketMessageType Type, string Payload);

    [Fact]
    public async Task DroppingTheSocketSavesTheCharacter()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await CreateCharacterAsync("Dropper", cts.Token);

        await SendTextAsync(socket, "title " + Title + "\n", cts.Token);
        await ReadUntilAsync(socket, candidate => Text(candidate, "Ok."), cts.Token);

        socket.Abort();

        CharacterSaveData saved = await ReadStoredAsync("Dropper", candidate => candidate.Title.Contains(
            "scribbler",
            StringComparison.Ordinal), cts.Token);

        // set_title adds a leading space, and the source's own {x keeps the colour closed.
        Assert.Equal(" " + Title + "{x", saved.Title);
    }

    [Fact]
    public async Task DroppingTheSocketKeepsWhatTheCharacterCarried()
    {
        using CancellationTokenSource cts = new(Timeout);
        using WebSocket socket = await CreateCharacterAsync("Packrat", cts.Token);

        socket.Abort();

        CharacterSaveData saved = await ReadStoredAsync(
            "Packrat",
            candidate => candidate.Items.Count > 1,
            cts.Token);

        // The survival pack and its three maps are handed out on entry, so a snapshot taken
        // after the carried objects were released from the world index would come back empty.
        Assert.Contains(saved.Items, item => item.Vnum == NewbieEquipment.SurvivalPackVnum);
        Assert.All(
            saved.Items.Where(item => item.Vnum == NewbieEquipment.SurvivalPackVnum),
            pack => Assert.NotEmpty(pack.Contents));
    }

    private async Task<CharacterSaveData> ReadStoredAsync(
        string name,
        Func<CharacterSaveData, bool> arrived,
        CancellationToken cancellationToken)
    {
        CharacterRepository repository = _factory.Services.GetRequiredService<CharacterRepository>();
        CharacterSaver saver = _factory.Services.GetRequiredService<CharacterSaver>();
        string normalized = CharacterSaveData.NormalizeName(name);

        while (true)
        {
            // Taken before the row is read, so a write that lands in between still wakes the loop.
            Task written = saver.WaitForWriteAsync(cancellationToken);

            CharacterSaveData? stored = await repository.LoadAsync(normalized, cancellationToken);

            if (stored is not null && arrived(stored))
            {
                return stored;
            }

            try
            {
                await written.WaitAsync(SaveDeadline, cancellationToken);
            }
            catch (TimeoutException)
            {
                Assert.Fail($"No matching save for {name} arrived within {SaveDeadline}.");
            }
        }
    }

    /// <summary>
    /// Walks the real creation states, because a stored row is what makes a save observable.
    /// </summary>
    /// <remarks>
    /// The first password is only the credential check: an unused name comes back as
    /// <see cref="RotMud.Server.Net.LoginOutcome.NewCharacter"/>, and the new character then picks
    /// their own password and retypes it, the way <c>nanny</c> asks.
    /// </remarks>
    private async Task<WebSocket> CreateCharacterAsync(string name, CancellationToken cancellationToken)
    {
        WebSocketClient client = _factory.Server.CreateWebSocketClient();
        WebSocket socket = await client.ConnectAsync(new Uri(_factory.Server.BaseAddress, "ws"), cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "wish to use"), cancellationToken);
        await SendTextAsync(socket, name + "\n", cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "Password: "), cancellationToken);
        await SendTextAsync(socket, Password + "\n", cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "Give me a password for " + name), cancellationToken);
        await SendTextAsync(socket, Password + "\n", cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "Please retype password"), cancellationToken);
        await SendTextAsync(socket, Password + "\n", cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "What is your race"), cancellationToken);
        await SendTextAsync(socket, "human\n", cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "What is your sex"), cancellationToken);
        await SendTextAsync(socket, "m\n", cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "What is your class"), cancellationToken);
        await SendTextAsync(socket, "warrior\n", cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "Which alignment"), cancellationToken);
        await SendTextAsync(socket, "n\n", cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "Customize (Y/N)?"), cancellationToken);
        await SendTextAsync(socket, "n\n", cancellationToken);

        // nanny offers only the weapons the class already has a skill for, and a warrior
        // starts with the sword.
        await ReadUntilAsync(socket, frame => Text(frame, "Your choice?"), cancellationToken);
        await SendTextAsync(socket, "sword\n", cancellationToken);

        // The acknowledgement releases the world, and the greeting that follows it is where the
        // pack, the newbie help, and the arrival look begin.
        await AcknowledgeMotdAsync(socket, cancellationToken);
        await ReadUntilAsync(socket, frame => Text(frame, LoginHandshake.WelcomeLine), cancellationToken);

        return socket;
    }

    private static bool Text(in Frame frame, string contains) =>
        frame.Type == WebSocketMessageType.Text && frame.Payload.Contains(contains, StringComparison.Ordinal);

    private static async Task<Frame> ReadUntilAsync(
        WebSocket socket,
        Func<Frame, bool> predicate,
        CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[16 * 1024];

        while (true)
        {
            WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, cancellationToken);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                Assert.Fail("The connection closed before the expected frame arrived.");
            }

            Frame frame = new(result.MessageType, Encoding.UTF8.GetString(buffer, 0, result.Count));

            if (predicate(frame))
            {
                return frame;
            }
        }
    }

    /// <summary>Acknowledges the message of the day every login prints.</summary>
    /// <param name="socket">Connection that just authenticated.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes once the session is in the world.</returns>
    private static Task AcknowledgeMotdAsync(WebSocket socket, CancellationToken cancellationToken) =>
        LoginHandshake.AcknowledgeMotdAsync(
            (text, token) => SendTextAsync(socket, text, token),
            async token =>
            {
                byte[] buffer = new byte[64 * 1024];
                WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, token);

                return (result.MessageType == WebSocketMessageType.Binary, Encoding.UTF8.GetString(buffer, 0, result.Count));
            },
            cancellationToken);

    private static async Task SendTextAsync(WebSocket socket, string text, CancellationToken cancellationToken) =>
        await socket.SendAsync(
            Encoding.UTF8.GetBytes(text),
            WebSocketMessageType.Text,
            endOfMessage: true,
            cancellationToken);
}
