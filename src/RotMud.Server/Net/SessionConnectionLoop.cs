using System.Buffers;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Diagnostics;
using RotMud.Server.Loop;
using RotMud.Server.Persistence;

namespace RotMud.Server.Net;

/// <summary>The two drain and close deadlines a connection uses.</summary>
/// <remarks>
/// Settable so a test can prove the timeout paths in milliseconds rather than seconds.
/// </remarks>
public sealed class SessionConnectionTimeouts
{
    /// <summary>The production deadlines: two seconds to drain a send, five to close.</summary>
    public static SessionConnectionTimeouts Default { get; } = new();

    /// <summary>How long the send loop may take to finish before it is cancelled.</summary>
    public TimeSpan SendDrain { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>How long the close handshake may take before the socket is abandoned.</summary>
    public TimeSpan CloseHandshake { get; init; } = TimeSpan.FromSeconds(5);
}

/// <summary>
/// One accepted connection: the receive loop, the send loop, frame routing, and teardown.
/// </summary>
/// <remarks>
/// <para>
/// The receive loop never touches world state. Text frames are canonicalised with
/// <see cref="CommandInput"/> and queued on the connection's <see cref="ConnectionChannel"/>;
/// the pulse loop drains at most one line per pulse. Binary frames are parsed as control
/// messages. Membership in the pulse loop's connection list changes only through
/// <c>MudWorld.EnqueueAction</c>.
/// </para>
/// <para>
/// The receive loop owns a local <see cref="PooledBufferWriter"/> for protocol errors and repeat
/// warnings, because <see cref="DescriptorData.Staging"/> belongs to the pulse thread. Both feed
/// the same thread-safe <see cref="OutboundBuffer"/>.
/// </para>
/// <para>
/// The socket is an <see cref="IClientSocket"/>, so a test can drive fragment assembly, the line
/// and frame limits, the control frames, both drain timeouts, and the close handshake without
/// opening a port.
/// </para>
/// </remarks>
public sealed class SessionConnectionLoop
{
    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private static readonly string LineTooLongMessage = "Input exceeds 254 characters";
    private static readonly string RepeatLidMessage = "*** PUT A LID ON IT!!! ***";
    private static readonly string RepeatQuitMessage = "*** I WARNED YOU!!! ***";
    private static readonly string BadControlMessage = "Control frame is not valid JSON";

    private const string LogCategory = "RotMud.Server.Net";

    private readonly IClientSocket _socket;
    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly DescriptorData _session;
    private readonly ConnectionChannel _channel;
    private readonly TimeProvider _clock;
    private readonly SessionRegistry _registry;
    private readonly GameLoop _loop;
    private readonly CharacterSaver _saver;
    private readonly ILogger _logger;
    private readonly SessionConnectionTimeouts _timeouts;
    private readonly RotMudTelemetry? _telemetry;

    /// <summary>Creates the loop for one accepted connection.</summary>
    /// <param name="socket">Accepted socket.</param>
    /// <param name="world">World the session belongs to.</param>
    /// <param name="sink">Text sink used by the spam and lost-link lines.</param>
    /// <param name="session">Descriptor for this connection.</param>
    /// <param name="channel">Inbound mailbox.</param>
    /// <param name="clock">Clock for the activity stamp.</param>
    /// <param name="registry">Session registry.</param>
    /// <param name="loop">Pulse loop the connection is registered with.</param>
    /// <param name="saver">Persistence queue for the farewell snapshot.</param>
    /// <param name="logger">Server log.</param>
    /// <param name="timeouts">Deadlines, or null for the production values.</param>
    /// <param name="telemetry">Meter and activity source, or null when the connection is not instrumented.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public SessionConnectionLoop(
        IClientSocket socket,
        MudWorld world,
        ICommandSink sink,
        DescriptorData session,
        ConnectionChannel channel,
        TimeProvider clock,
        SessionRegistry registry,
        GameLoop loop,
        CharacterSaver saver,
        ILogger logger,
        SessionConnectionTimeouts? timeouts = null,
        RotMudTelemetry? telemetry = null)
    {
        ArgumentNullException.ThrowIfNull(socket);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(logger);

        _socket = socket;
        _world = world;
        _sink = sink;
        _session = session;
        _channel = channel;
        _clock = clock;
        _registry = registry;
        _loop = loop;
        _saver = saver;
        _logger = logger;
        _timeouts = timeouts ?? SessionConnectionTimeouts.Default;
        _telemetry = telemetry;
    }

    /// <summary>Runs the send and receive loops, then tears the connection down.</summary>
    /// <param name="requestAborted">Request abort token, linked to the session's lifetime.</param>
    /// <returns>A task that completes after the close handshake and teardown.</returns>
    public async Task RunAsync(CancellationToken requestAborted)
    {
        Activity? activity = _telemetry?.StartSession();

        try
        {
            await RunCoreAsync(requestAborted).ConfigureAwait(false);
        }
        finally
        {
            _telemetry?.RecordSession(activity, _session.RequestedCloseCode);
        }
    }

    private async Task RunCoreAsync(CancellationToken requestAborted)
    {
        using CancellationTokenSource linked =
            CancellationTokenSource.CreateLinkedTokenSource(requestAborted, _session.Lifetime);

        // The send loop must outlive a requested close long enough to drain the farewell.
        // Complete the output channel in the finally block to end it; only a host shutdown
        // cancels requestAborted.
        Task sendTask = SendLoopAsync(requestAborted);

        try
        {
            await ReceiveLoopAsync(linked.Token).ConfigureAwait(false);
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
            _channel.Complete();
            _session.Output.Complete();
            _registry.Remove(_channel, out _);

            // The send loop is the outbound channel's only reader, and the teardown below
            // disposes the buffer, which drains that channel. Stop the loop first, so the two
            // can never read the same channel and hand one payload back to the pool twice.
            await DrainSendAsync(sendTask, linked).ConfigureAwait(false);

            // The pulse thread owns the staging buffer, the world, and the character list, so
            // teardown is posted there rather than run on this thread.
            _world.EnqueueAction(() =>
            {
                try
                {
                    _loop.RemoveConnection(_channel);
                    _registry.UnbindCharacter(_session);
                    DetachCharacter(_world, _sink, _saver, _session.Character);
                }
                finally
                {
                    _session.Dispose();
                }
            });

            int closeCode = _session.RequestedCloseCode == 0
                ? WebSocketCloseCode.Normal
                : _session.RequestedCloseCode;

            await CloseAsync(closeCode).ConfigureAwait(false);

            _logger.LogInformation(
                "Connection {ConnectionId} closed with {CloseCode}.",
                _session.Id,
                closeCode);
        }
    }

    /// <summary>Snapshots the departing character, then takes them out of the world.</summary>
    /// <param name="world">World the character belongs to.</param>
    /// <param name="sink">Text sink the lost-link report is written through.</param>
    /// <param name="saver">Persistence queue for the farewell snapshot.</param>
    /// <param name="character">Character to release, or null before login finishes.</param>
    /// <remarks>
    /// The snapshot is queued first, the way <c>quit</c> does it, because
    /// <see cref="CharacterDeparture.LeaveWorld"/> detaches the carried objects from the world
    /// index. A save after that point would describe a character who owns nothing.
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

    private async Task DrainSendAsync(Task sendTask, CancellationTokenSource lifetime)
    {
        try
        {
            await sendTask.WaitAsync(_timeouts.SendDrain).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // A peer that stopped reading can leave a send in flight. Abort it so the session
            // and pooled buffers are released, but the second wait is bounded too: a send stuck
            // in a dead connection must not hold graceful shutdown open.
            CancelQuietly(lifetime);

            try
            {
                await sendTask.WaitAsync(_timeouts.SendDrain).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // The buffer's disposal releases whatever is still queued, and the connection
                // is closed below either way.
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

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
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
                        _session.RequestClose(WebSocketCloseCode.PolicyViolation);
                        return;
                    }

                    ValueWebSocketReceiveResult result =
                        await _socket.ReceiveAsync(buffer.AsMemory(total, remaining), cancellationToken)
                            .ConfigureAwait(false);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    messageType = result.MessageType;
                    total += result.Count;
                    endOfMessage = result.EndOfMessage;
                }

                _session.MarkActivity(_clock.GetUtcNow());

                if (messageType == WebSocketMessageType.Binary)
                {
                    if (!HandleControlFrame(_session, buffer.AsSpan(0, total), staging))
                    {
                        return;
                    }

                    continue;
                }

                if (!TryDecode(buffer.AsSpan(0, total), chars, out int charCount))
                {
                    _session.RequestClose(WebSocketCloseCode.InvalidPayload);
                    return;
                }

                if (!HandleTextFrame(chars.AsSpan(0, charCount), staging))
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

    private bool HandleTextFrame(ReadOnlySpan<char> text, PooledBufferWriter staging)
    {
        TextFrameLineReader reader = new(text);

        if (reader.ContainsNul)
        {
            _session.RequestClose(WebSocketCloseCode.InvalidPayload);
            return false;
        }

        Span<char> scratch = stackalloc char[CommandInput.MaxInputLength];

        while (reader.TryReadLine(out ReadOnlySpan<char> rawLine))
        {
            if (reader.OverLineLimit)
            {
                _session.RequestClose(WebSocketCloseCode.PolicyViolation);
                return false;
            }

            switch (_session.Input.Canonicalize(rawLine, scratch, out int length))
            {
                case CommandInputResult.LineTooLong:
                    SendError(staging, "line-too-long", LineTooLongMessage);
                    continue;

                case CommandInputResult.RepeatWarning:
                    // The first warning is a log and a wiznet in the C server, so the
                    // player sees nothing yet.
                    QueueSpamReport();
                    break;

                case CommandInputResult.RepeatLid:
                    SendText(staging, RepeatLidMessage);
                    QueueSpamReport();
                    break;

                case CommandInputResult.ForcedQuit:
                    SendText(staging, RepeatQuitMessage);
                    break;

                default:
                    break;
            }

            if (!_channel.TryEnqueue(new string(scratch[..length])))
            {
                // The mailbox is full, so a flooding client is already outrunning the pulse
                // loop. Drop the connection rather than serve stale input.
                _session.RequestClose(WebSocketCloseCode.PolicyViolation);
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Posts the input-spam report to the pulse thread, <c>comm.c:1544</c> to <c>:1562</c>.
    /// </summary>
    private void QueueSpamReport()
    {
        string line = _session.Input.LastCommand;

        _world.EnqueueAction(() =>
        {
            if (_session.Character is Character spammer)
            {
                WiznetLines.Spam(_world, _sink, spammer, line);
            }
        });
    }

    private bool HandleControlFrame(DescriptorData session, ReadOnlySpan<byte> payload, PooledBufferWriter staging)
    {
        switch (ControlMessageReader.TryRead(payload, out ClientControlMessage message))
        {
            case ControlReadResult.TooLarge:
                session.RequestClose(WebSocketCloseCode.PolicyViolation);
                return false;

            case ControlReadResult.Malformed:
                SendError(staging, "bad-control-frame", BadControlMessage);
                return true;

            default:
                break;
        }

        switch (message.Kind)
        {
            case ClientControlKind.Hello:

                // Only the version is worth keeping. The name and the reported geometry were
                // recorded per session and never read: the client lays out its own display and
                // the server's text is already wrapped, so nothing consumed them.
                if (message.Protocol != 0 && message.Protocol != WebConstants.ProtocolVersion)
                {
                    session.RequestClose(WebSocketCloseCode.ProtocolViolation);
                    return false;
                }

                break;

            case ClientControlKind.Resize:
            case ClientControlKind.Pong:
            default:
                break;
        }

        return true;
    }

    private async Task SendLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                OutboundChunk chunk = await _session.Output.ReadAsync(cancellationToken).ConfigureAwait(false);

                try
                {
                    await _socket.SendAsync(
                            chunk.Memory,
                            chunk.MessageType,
                            endOfMessage: true,
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                finally
                {
                    _session.Output.Release(chunk);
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

    private void SendError(PooledBufferWriter staging, string code, string message)
    {
        staging.Reset();
        ControlMessageWriter.WriteError(staging, code, message);
        _session.Output.TryCommitBinary(staging.WrittenSpan);
        staging.Reset();
    }

    private void SendText(PooledBufferWriter staging, string text)
    {
        staging.Reset();

        // Transport notices are not game output, so they get their own leading break instead of
        // landing on the prompt line that is already on screen.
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

        _session.Output.TryCommitText(staging.WrittenSpan);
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

    private async Task CloseAsync(int closeCode)
    {
        if (_socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }

        int code = closeCode == 0 ? WebSocketCloseCode.Normal : closeCode;

        try
        {
            // A peer that keeps the TCP connection open but never answers the close would
            // otherwise hold this request, and therefore Kestrel's graceful stop, open.
            using CancellationTokenSource closing = new(_timeouts.CloseHandshake);

            await _socket.CloseOutputAsync((WebSocketCloseStatus)code, null, closing.Token)
                .ConfigureAwait(false);
        }
        catch (WebSocketException)
        {
        }
        catch (OperationCanceledException)
        {
        }
    }
}
