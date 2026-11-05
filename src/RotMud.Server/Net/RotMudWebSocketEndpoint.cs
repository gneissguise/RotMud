using System.Buffers;
using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Configuration;
using RotMud.Server.Loop;
using RotMud.Server.Persistence;

namespace RotMud.Server.Net;

/// <summary>
/// The <c>/ws</c> endpoint: origin check, socket lifecycle, frame routing, and
/// the per-connection send loop.
/// </summary>
/// <remarks>
/// <para>
/// The receive loop never touches world state. Text frames are canonicalised
/// with <see cref="CommandInput"/> and queued on the connection's
/// <see cref="ConnectionChannel"/>; the pulse loop drains at most one line per
/// pulse. Binary frames are parsed as control messages. Membership in the pulse
/// loop's connection list changes only through <c>MudWorld.EnqueueAction</c>.
/// </para>
/// <para>
/// The receive loop owns a local <see cref="PooledBufferWriter"/> for protocol
/// errors and repeat warnings, because <see cref="DescriptorData.Staging"/>
/// belongs to the pulse thread. Both feed the same thread-safe
/// <see cref="OutboundBuffer"/>.
/// </para>
/// </remarks>
public static class RotMudWebSocketEndpoint
{
    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private static readonly string LineTooLongMessage = "Input exceeds 254 characters";
    private static readonly string RepeatLidMessage = "*** PUT A LID ON IT!!! ***";
    private static readonly string RepeatQuitMessage = "*** I WARNED YOU!!! ***";
    private static readonly string BadControlMessage = "Control frame is not valid JSON";

    private const string LogCategory = "RotMud.Server.Net";

    private static readonly TimeSpan SendDrainTimeout = TimeSpan.FromSeconds(2);

    /// <summary>How long a close handshake may take before the socket is abandoned.</summary>
    private static readonly TimeSpan CloseHandshakeTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Maps the WebSocket endpoint.</summary>
    /// <param name="endpoints">Application endpoint builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapRotMudWebSocket(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.Map(WebConstants.EndpointPath, HandleAsync);
        return endpoints;
    }

    private static async Task HandleAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        IServiceProvider services = context.RequestServices;
        ServerOptions options = services.GetRequiredService<ServerOptions>();
        SessionRegistry registry = services.GetRequiredService<SessionRegistry>();
        LoginFlow login = services.GetRequiredService<LoginFlow>();
        GameLoop loop = services.GetRequiredService<GameLoop>();
        TimeProvider clock = services.GetRequiredService<TimeProvider>();
        ILogger logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(LogCategory);

        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();

        if (!IsOriginAllowed(context, options))
        {
            await CloseAsync(socket, WebSocketCloseCode.OriginRejected);
            return;
        }

        string remote = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        BanStore bans = services.GetRequiredService<BanStore>();
        CharacterSaver saver = services.GetRequiredService<CharacterSaver>();

        if (bans.Current.Matches(remote, BanFlags.All))
        {
            // check_ban(dnew->host, BAN_ALL) drops the connection before a descriptor exists.
            await CloseAsync(socket, WebSocketCloseCode.PolicyViolation);
            return;
        }

        ConnectionChannel channel = new();
        OutboundBuffer output = new();
        DescriptorData session = new(registry.NextId(), channel, output, remote);
        ICommandSink sink = services.GetRequiredService<ICommandSink>();
        session.MarkActivity(clock.GetUtcNow());

        registry.Add(session);

        using CancellationTokenSource linked =
            CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, session.Lifetime);

        MudWorld world = loop.World;
        world.EnqueueAction(() =>
        {
            loop.AddConnection(channel);
            login.Begin(session);
        });

        logger.LogInformation(
            "Connection {ConnectionId} opened from {RemoteAddress}.",
            session.Id,
            session.RemoteAddress);

        Task sendTask = SendLoopAsync(socket, session, linked.Token);

        try
        {
            await ReceiveLoopAsync(
                socket, world, sink, session, channel, clock, linked.Token);
        }
        catch (OperationCanceledException)
        {
            // Shutdown or a close requested by the pulse loop.
        }
        catch (WebSocketException)
        {
            // Peer vanished mid-frame.
        }
        finally
        {
            channel.Complete();
            output.Complete();
            registry.Remove(channel, out _);

            // The send loop is the outbound channel's only reader, and the teardown below
            // disposes the buffer, which drains that channel. Stop the loop first, so the two
            // can never read the same channel and hand one payload back to the pool twice.
            await DrainSendAsync(sendTask, linked);

            // The pulse thread owns the staging buffer, the world, and the character
            // list, so teardown is posted there rather than run on this thread.
            world.EnqueueAction(() =>
            {
                try
                {
                    loop.RemoveConnection(channel);
                    registry.UnbindCharacter(session);
                    DetachCharacter(world, sink, saver, session.Character);
                }
                finally
                {
                    session.Dispose();
                }
            });

            int closeCode = session.RequestedCloseCode == 0
                ? WebSocketCloseCode.Normal
                : session.RequestedCloseCode;

            await CloseAsync(socket, closeCode);

            logger.LogInformation(
                "Connection {ConnectionId} closed with {CloseCode}.",
                session.Id,
                closeCode);
        }
    }

    /// <summary>
    /// Snapshots the departing character, then takes them out of the world.
    /// </summary>
    /// <param name="world">World the character belongs to.</param>
    /// <param name="sink">Text sink the lost-link report is written through.</param>
    /// <param name="saver">Persistence queue for the farewell snapshot.</param>
    /// <param name="character">Character to release, or null before login finishes.</param>
    /// <remarks>
    /// <para>
    /// The snapshot is queued first, the way <c>quit</c> does it, because
    /// <see cref="CharacterDeparture.LeaveWorld"/> detaches the carried objects from the world
    /// index. A save after that point would describe a character who owns nothing.
    /// </para>
    /// <para>
    /// ROT 1.4 has no equivalent: a lost client link goes link-dead and stays in the world until
    /// <c>check_reconnect</c> collects it, so the source never loses a session's progress to a
    /// dropped socket. This port detaches immediately instead, which is why it owes a save here.
    /// A <c>quit</c> has already queued one, so this is a harmless second snapshot of the same
    /// state rather than a duplicate write worth avoiding.
    /// </para>
    /// </remarks>
    private static void DetachCharacter(
        MudWorld world,
        ICommandSink sink,
        CharacterSaver saver,
        Character? character)
    {
        if (character is null)
        {
            return;
        }

        saver.Save(character);

        // close_socket reports a playing descriptor going away on WIZ_LINKS. The source sends
        // it while the body is still in the room; the reader check excludes the departing
        // character itself either way.
        WiznetLines.NetDeath(world, sink, character);

        CharacterDeparture.LeaveWorld(world, character);
    }

    private static async Task DrainSendAsync(Task sendTask, CancellationTokenSource lifetime)
    {
        try
        {
            await sendTask.WaitAsync(SendDrainTimeout);
        }
        catch (TimeoutException)
        {
            // A peer that stopped reading can leave a send in flight. Abort it so the
            // session, and pooled buffers are released, but the second wait is bounded too: a
            // send stuck in a dead connection must not hold graceful shutdown open.
            CancelQuietly(lifetime);

            try
            {
                await sendTask.WaitAsync(SendDrainTimeout);
            }
            catch (TimeoutException)
            {
                // The buffer's disposal releases whatever is still queued, and the connection is
                // closed below either way.
            }
        }
    }

    private static void CancelQuietly(CancellationTokenSource lifetime)
    {
        try
        {
            lifetime.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        catch (AggregateException)
        {
        }
    }

    private static async Task ReceiveLoopAsync(
        WebSocket socket,
        MudWorld world,
        ICommandSink sink,
        DescriptorData session,
        ConnectionChannel channel,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(WebConstants.MaxFrameBytes);
        char[] chars = ArrayPool<char>.Shared.Rent(WebConstants.MaxFrameBytes);
        using PooledBufferWriter staging = new();

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                int total = 0;
                bool endOfMessage = false;
                WebSocketMessageType messageType = WebSocketMessageType.Text;

                while (!endOfMessage)
                {
                    int remaining = Math.Min(buffer.Length, WebConstants.MaxFrameBytes) - total;

                    if (remaining <= 0)
                    {
                        session.RequestClose(WebSocketCloseCode.PolicyViolation);
                        return;
                    }

                    ValueWebSocketReceiveResult result =
                        await socket.ReceiveAsync(buffer.AsMemory(total, remaining), cancellationToken);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    messageType = result.MessageType;
                    total += result.Count;
                    endOfMessage = result.EndOfMessage;
                }

                session.MarkActivity(clock.GetUtcNow());

                if (messageType == WebSocketMessageType.Binary)
                {
                    if (!HandleControlFrame(session, buffer.AsSpan(0, total), staging))
                    {
                        return;
                    }

                    continue;
                }

                if (!TryDecode(buffer.AsSpan(0, total), chars, out int charCount))
                {
                    session.RequestClose(WebSocketCloseCode.InvalidPayload);
                    return;
                }

                if (!HandleTextFrame(
                    world, sink, session, channel, chars.AsSpan(0, charCount), staging))
                {
                    return;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            ArrayPool<char>.Shared.Return(chars);
        }
    }

    private static bool HandleTextFrame(
        MudWorld world,
        ICommandSink sink,
        DescriptorData session,
        ConnectionChannel channel,
        ReadOnlySpan<char> text,
        PooledBufferWriter staging)
    {
        TextFrameLineReader reader = new(text);

        if (reader.ContainsNul)
        {
            session.RequestClose(WebSocketCloseCode.InvalidPayload);
            return false;
        }

        Span<char> scratch = stackalloc char[CommandInput.MaxInputLength];

        while (reader.TryReadLine(out ReadOnlySpan<char> rawLine))
        {
            if (reader.OverLineLimit)
            {
                session.RequestClose(WebSocketCloseCode.PolicyViolation);
                return false;
            }

            switch (session.Input.Canonicalize(rawLine, scratch, out int length))
            {
                case CommandInputResult.LineTooLong:
                    SendError(session, staging, "line-too-long", LineTooLongMessage);
                    continue;

                case CommandInputResult.RepeatWarning:
                    // The first warning is a log and a wiznet in the C server, so the
                    // player sees nothing yet.
                    QueueSpamReport(world, sink, session);
                    break;

                case CommandInputResult.RepeatLid:
                    SendText(session, staging, RepeatLidMessage);
                    QueueSpamReport(world, sink, session);
                    break;

                case CommandInputResult.ForcedQuit:
                    SendText(session, staging, RepeatQuitMessage);
                    break;

                default:
                    break;
            }

            if (!channel.TryEnqueue(new string(scratch[..length])))
            {
                // The mailbox is full, so a flooding client is already outrunning the
                // pulse loop. Drop the connection rather than serve stale input.
                session.RequestClose(WebSocketCloseCode.PolicyViolation);
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Posts the input-spam report to the pulse thread, <c>comm.c:1544</c> to <c>:1562</c>.
    /// </summary>
    /// <param name="world">World the broadcaster walks.</param>
    /// <param name="sink">Text sink the report is written through.</param>
    /// <param name="session">Session that repeated itself.</param>
    /// <remarks>
    /// <c>read_from_buffer</c> runs inside the game loop, so its <c>wiznet</c> call is safe
    /// there. This frame handler runs on the transport task and may not touch the character
    /// list, so the report is posted and reads the session's character when the pulse drains
    /// it. The repeated line is captured now, because the session's own copy moves on with the
    /// next line of the frame.
    /// </remarks>
    private static void QueueSpamReport(MudWorld world, ICommandSink sink, DescriptorData session)
    {
        string line = session.Input.LastCommand;

        world.EnqueueAction(() =>
        {
            if (session.Character is Character spammer)
            {
                WiznetLines.Spam(world, sink, spammer, line);
            }
        });
    }

    private static bool HandleControlFrame(DescriptorData session, ReadOnlySpan<byte> payload, PooledBufferWriter staging)
    {
        switch (ControlMessageReader.TryRead(payload, out ClientControlMessage message))
        {
            case ControlReadResult.TooLarge:
                session.RequestClose(WebSocketCloseCode.PolicyViolation);
                return false;

            case ControlReadResult.Malformed:
                SendError(session, staging, "bad-control-frame", BadControlMessage);
                return true;

            default:
                break;
        }

        switch (message.Kind)
        {
            case ClientControlKind.Hello:
                session.Client = new ClientInfo(
                    message.Protocol,
                    message.ClientName,
                    session.Client.Columns,
                    session.Client.Rows);

                if (message.Protocol != 0 && message.Protocol != WebConstants.ProtocolVersion)
                {
                    session.RequestClose(WebSocketCloseCode.ProtocolViolation);
                    return false;
                }

                break;

            case ClientControlKind.Resize:
                session.Client = session.Client with
                {
                    Columns = message.Columns,
                    Rows = message.Rows,
                };

                break;

            case ClientControlKind.Pong:
            default:
                break;
        }

        return true;
    }

    private static async Task SendLoopAsync(WebSocket socket, DescriptorData session, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                OutboundChunk chunk = await session.Output.ReadAsync(cancellationToken);

                try
                {
                    await socket.SendAsync(chunk.Memory, chunk.MessageType, endOfMessage: true, cancellationToken);
                }
                finally
                {
                    session.Output.Release(chunk);
                }
            }
        }
        catch (ChannelClosedException)
        {
            // Connection finished; queued payloads are discarded.
        }
        catch (OperationCanceledException)
        {
            // Shutdown.
        }
        catch (WebSocketException)
        {
            // Peer vanished.
        }
        catch (ObjectDisposedException)
        {
            // Socket already closed.
        }
    }

    private static void SendError(DescriptorData session, PooledBufferWriter staging, string code, string message)
    {
        staging.Reset();
        ControlMessageWriter.WriteError(staging, code, message);
        session.Output.TryCommitBinary(staging.WrittenSpan);
        staging.Reset();
    }

    private static void SendText(DescriptorData session, PooledBufferWriter staging, string text)
    {
        staging.Reset();

        // Transport notices are not game output, so they get their own leading break
        // instead of landing on the prompt line that is already on screen.
        Span<byte> lead = staging.GetSpan(2);
        lead[0] = (byte)'\r';
        lead[1] = (byte)'\n';
        staging.Advance(2);

        Span<byte> payload = staging.GetSpan(Encoding.UTF8.GetMaxByteCount(text.Length));
        staging.Advance(Encoding.UTF8.GetBytes(text, payload));

        Span<byte> terminator = staging.GetSpan(2);
        terminator[0] = (byte)'\r';
        terminator[1] = (byte)'\n';
        staging.Advance(2);

        session.Output.TryCommitText(staging.WrittenSpan);
        staging.Reset();
    }

    private static bool TryDecode(ReadOnlySpan<byte> utf8, char[] chars, out int count)
    {
        try
        {
            count = StrictUtf8.GetChars(utf8, chars);
            return true;
        }
        catch (DecoderFallbackException)
        {
            count = 0;
            return false;
        }
    }

    private static async Task CloseAsync(WebSocket socket, int closeCode)
    {
        if (socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }

        int code = closeCode == 0 ? WebSocketCloseCode.Normal : closeCode;

        try
        {
            // A peer that keeps the TCP connection open but never answers the close would
            // otherwise hold this request, and therefore Kestrel's graceful stop, open.
            using CancellationTokenSource closing = new(CloseHandshakeTimeout);

            await socket.CloseOutputAsync((WebSocketCloseStatus)code, null, closing.Token);
        }
        catch (WebSocketException)
        {
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static bool IsOriginAllowed(HttpContext context, ServerOptions options)
    {
        string? origin = context.Request.Headers.Origin;

        // Non-browser clients (probes, CLI tools) send no Origin header at all.
        if (string.IsNullOrEmpty(origin))
        {
            return true;
        }

        string[] allowed = options.AllowedOrigins;

        if (allowed.Length == 0)
        {
            string expected = $"{context.Request.Scheme}://{context.Request.Host}";
            return string.Equals(origin, expected, StringComparison.OrdinalIgnoreCase);
        }

        foreach (string candidate in allowed)
        {
            if (string.Equals(origin, candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
