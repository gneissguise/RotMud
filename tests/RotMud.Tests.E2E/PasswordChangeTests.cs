using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RotMud.Core.Flags;
using RotMud.Core.Serialization;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Security;
using RotMud.TestKit.Infrastructure;

namespace RotMud.Tests.E2E;

/// <summary>
/// The masked password change over a real socket: the terminal is told to mask, the new password is
/// the one that logs in afterwards, and the old one is refused.
/// </summary>
/// <remarks>
/// <para>
/// This is the only path where a secret crosses the wire, so the frame contract matters as much as
/// the store: the client is masked before the first prompt and unmasked again whichever way the
/// exchange ends, and neither prompt draws a game prompt on top of itself. A browser that never saw
/// the mask frame would print the password, so the binary frames are asserted here rather than in
/// the unit suite, which can only read the buffer.
/// </para>
/// <para>
/// The character is seeded rather than created, because the creation states have their own journey
/// and this one starts where that ends.
/// </para>
/// </remarks>
[Collection("Kestrel")]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class PasswordChangeTests : IClassFixture<PersistentLoginServerFactory>
{
    private const string OriginalPassword = "zebra-hunter-2-sword";
    private const string NewPassword = "quiet-lantern-9";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly PersistentLoginServerFactory _factory;

    public PasswordChangeTests(PersistentLoginServerFactory factory) => _factory = factory;

    private readonly record struct Frame(WebSocketMessageType Type, string Payload);

    /// <summary>
    /// A change made at the prompt is the credential the next login needs, and the one it replaced is
    /// refused.
    /// </summary>
    [Fact]
    public async Task AChangedPasswordIsTheOneThatLogsInAfterwards()
    {
        const string name = "Xylophon";

        using CancellationTokenSource cts = new(Timeout);

        await SeedAsync(name);

        using (WebSocket socket = await ConnectAsync(cts.Token))
        {
            await ReadUntilAsync(socket, frame => Text(frame, LoginFlow.NamePrompt), cts.Token);

            await SendTextAsync(socket, name + "\n", cts.Token);
            await ReadUntilAsync(socket, frame => Text(frame, LoginFlow.PasswordPrompt), cts.Token);

            await SendTextAsync(socket, OriginalPassword + "\n", cts.Token);
            await EnterWorldAsync(socket, cts.Token);
            await ReadUntilAsync(socket, frame => Text(frame, LoginHandshake.WelcomeLine), cts.Token);

            await SendTextAsync(socket, "password\n", cts.Token);

            await ReadUntilAsync(socket, frame => Control(frame, "\"mask\":true"), cts.Token);
            await ReadUntilAsync(socket, frame => Text(frame, PasswordFlow.OldPasswordPrompt), cts.Token);

            await SendTextAsync(socket, OriginalPassword + "\n", cts.Token);
            await ReadUntilAsync(socket, frame => Text(frame, PasswordFlow.NewPasswordPrompt), cts.Token);

            await SendTextAsync(socket, NewPassword + "\n", cts.Token);
            await ReadUnmaskedAndLineAsync(socket, PasswordFlow.SuccessLine, cts.Token);

            socket.Abort();
        }

        using (WebSocket socket = await ConnectAsync(cts.Token))
        {
            await ReadUntilAsync(socket, frame => Text(frame, LoginFlow.NamePrompt), cts.Token);

            await SendTextAsync(socket, name + "\n", cts.Token);
            await ReadUntilAsync(socket, frame => Text(frame, LoginFlow.PasswordPrompt), cts.Token);

            await SendTextAsync(socket, NewPassword + "\n", cts.Token);
            await EnterWorldAsync(socket, cts.Token);
            await ReadUntilAsync(socket, frame => Text(frame, LoginHandshake.WelcomeLine), cts.Token);

            socket.Abort();
        }

        using (WebSocket socket = await ConnectAsync(cts.Token))
        {
            await ReadUntilAsync(socket, frame => Text(frame, LoginFlow.NamePrompt), cts.Token);

            await SendTextAsync(socket, name + "\n", cts.Token);
            await ReadUntilAsync(socket, frame => Text(frame, LoginFlow.PasswordPrompt), cts.Token);

            await SendTextAsync(socket, OriginalPassword + "\n", cts.Token);
            await ReadUntilAsync(socket, frame => Text(frame, "Wrong name or password."), cts.Token);
        }
    }

    /// <summary>
    /// A wrong old password ends the exchange with the lockout line and unmasks the terminal again,
    /// so the next command is not typed into a mirrored prompt.
    /// </summary>
    [Fact]
    public async Task AWrongOldPasswordUnmasksAndEndsTheExchange()
    {
        const string name = "Qwiller";

        using CancellationTokenSource cts = new(Timeout);

        await SeedAsync(name);

        using WebSocket socket = await ConnectAsync(cts.Token);

        await ReadUntilAsync(socket, frame => Text(frame, LoginFlow.NamePrompt), cts.Token);
        await SendTextAsync(socket, name + "\n", cts.Token);
        await ReadUntilAsync(socket, frame => Text(frame, LoginFlow.PasswordPrompt), cts.Token);
        await SendTextAsync(socket, OriginalPassword + "\n", cts.Token);
        await EnterWorldAsync(socket, cts.Token);
        await ReadUntilAsync(socket, frame => Text(frame, LoginHandshake.WelcomeLine), cts.Token);

        await SendTextAsync(socket, "password\n", cts.Token);
        await ReadUntilAsync(socket, frame => Control(frame, "\"mask\":true"), cts.Token);
        await ReadUntilAsync(socket, frame => Text(frame, PasswordFlow.OldPasswordPrompt), cts.Token);

        await SendTextAsync(socket, "not-the-password\n", cts.Token);
        await ReadUnmaskedAndLineAsync(socket, PasswordFlow.WrongPasswordLine, cts.Token);

        // The exchange is over, so an ordinary command is dispatched again.
        await SendTextAsync(socket, "score\n", cts.Token);
        await ReadUntilAsync(socket, frame => Text(frame, "You have scored"), cts.Token);
    }

    /// <summary>Seeds a stored character the socket can log in as.</summary>
    /// <param name="name">Character name.</param>
    /// <returns>A task that completes once the row exists.</returns>
    /// <remarks>
    /// A prompt is a preference rather than a given, so a session without the flag plays but never
    /// draws the line the journey waits on, and a fresh character sits at POS_DEAD, so a document
    /// taken from one logs in dead. The names are picked to avoid the keyword of any loaded mobile:
    /// the moneychanger in Midgaard owns <c>changer</c>, so a player called Changer is refused at
    /// the prompt by the mobile sweep.
    /// </remarks>
    private async Task SeedAsync(string name)
    {
        CharacterRepository repository = _factory.Services.GetRequiredService<CharacterRepository>();
        IPasswordHasher hasher = _factory.Services.GetRequiredService<IPasswordHasher>();

        CharacterSaveData save = CharacterSaveData.FromCharacter(
            new Core.Domain.Character(0, name)
            {
                Level = 1,
                Position = Core.Domain.Positions.Standing,
                DefaultPosition = Core.Domain.Positions.Standing,
                Comm = CommFlags.Prompt | CommFlags.Compact,
            },
            DateTimeOffset.UtcNow);

        Assert.True(await repository.CreateAsync(save, hasher.Hash(OriginalPassword)), $"could not seed {name}");
    }

    private async Task<WebSocket> ConnectAsync(CancellationToken cancellationToken)
    {
        WebSocketClient client = _factory.Server.CreateWebSocketClient();

        return await client.ConnectAsync(new Uri(_factory.Server.BaseAddress, "ws"), cancellationToken);
    }

    private static bool Text(in Frame frame, string contains) =>
        frame.Type == WebSocketMessageType.Text && frame.Payload.Contains(contains, StringComparison.Ordinal);

    private static bool Control(in Frame frame, string contains) =>
        frame.Type == WebSocketMessageType.Binary && frame.Payload.Contains(contains, StringComparison.Ordinal);

    /// <summary>
    /// Reads until the unmask frame and the closing line have both arrived, in whichever order the
    /// transport puts them.
    /// </summary>
    /// <param name="socket">Connection to read.</param>
    /// <param name="line">The line the exchange ends with.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes once both arrived.</returns>
    private static async Task ReadUnmaskedAndLineAsync(
        WebSocket socket,
        string line,
        CancellationToken cancellationToken)
    {
        bool unmasked = false;
        bool answered = false;

        while (!unmasked || !answered)
        {
            Frame frame = await ReadFrameAsync(socket, cancellationToken);

            unmasked |= Control(frame, "\"mask\":false");
            answered |= Text(frame, line);
        }
    }

    /// <summary>Acknowledges the message of the day, which every login prints.</summary>
    /// <param name="socket">Connection that just authenticated.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes once the session is in the world.</returns>
    /// <remarks>
    /// The greeting arrives after the acknowledgement rather than after the password, so a test that
    /// types a command at once loses it to the pager.
    /// </remarks>
    private static Task EnterWorldAsync(WebSocket socket, CancellationToken cancellationToken) =>
        LoginHandshake.AcknowledgeMotdAsync(
            (text, token) => SendTextAsync(socket, text, token),
            async token =>
            {
                Frame frame = await ReadFrameAsync(socket, token);

                return (frame.Type == WebSocketMessageType.Binary, frame.Payload);
            },
            cancellationToken);

    private static async Task<Frame> ReadFrameAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[16 * 1024];
        WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, cancellationToken);

        if (result.MessageType == WebSocketMessageType.Close)
        {
            Assert.Fail("The connection closed before the expected frame arrived.");
        }

        return new Frame(result.MessageType, Encoding.UTF8.GetString(buffer, 0, result.Count));
    }

    private static async Task<Frame> ReadUntilAsync(
        WebSocket socket,
        Func<Frame, bool> predicate,
        CancellationToken cancellationToken)
    {
        StringBuilder seen = new();

        while (true)
        {
            Frame frame;

            try
            {
                frame = await ReadFrameAsync(socket, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                Assert.Fail($"No matching frame arrived. Saw: {seen}");
                throw;
            }

            if (predicate(frame))
            {
                return frame;
            }

            seen.Append(frame.Type).Append(": ").Append(frame.Payload).Append('\n');
        }
    }

    private static async Task SendTextAsync(WebSocket socket, string text, CancellationToken cancellationToken) =>
        await socket.SendAsync(
            Encoding.UTF8.GetBytes(text),
            WebSocketMessageType.Text,
            endOfMessage: true,
            cancellationToken);
}
