using System.Net.WebSockets;
using RotMud.Server.Net;

namespace RotMud.TestKit;

/// <summary>
/// A scripted <see cref="IClientSocket"/>: queued receives, recorded sends, and optional blocks.
/// </summary>
/// <remarks>
/// A receive with an empty queue waits until the token is cancelled, which lets a test stop a loop
/// that has consumed every scripted frame. <see cref="BlockSend"/> and <see cref="BlockClose"/>
/// wait on the token they are given, so the connection loop's own deadlines decide when to give up.
/// </remarks>
public sealed class FakeClientSocket : IClientSocket
{
    private readonly Queue<Frame> _incoming = new();

    /// <summary>Every payload handed to the transport, in order.</summary>
    public List<(byte[] Payload, WebSocketMessageType Type)> Sent { get; } = [];

    /// <summary>Every close code the connection asked for, in order.</summary>
    public List<int> CloseCodes { get; } = [];

    /// <inheritdoc/>
    public WebSocketState State { get; private set; } = WebSocketState.Open;

    /// <summary>Whether a send waits until its token is cancelled.</summary>
    public bool BlockSend { get; set; }

    /// <summary>Whether the close handshake waits until its token is cancelled.</summary>
    public bool BlockClose { get; set; }

    /// <summary>Queues one receive result.</summary>
    /// <param name="payload">Frame bytes.</param>
    /// <param name="type">Text or binary.</param>
    /// <param name="endOfMessage">Whether the frame ends the message.</param>
    public void Receive(
        byte[] payload,
        WebSocketMessageType type = WebSocketMessageType.Text,
        bool endOfMessage = true) =>
        _incoming.Enqueue(new Frame(payload, type, endOfMessage));

    /// <summary>Queues a peer close.</summary>
    public void ReceiveClose() =>
        _incoming.Enqueue(new Frame([], WebSocketMessageType.Close, true));

    /// <inheritdoc/>
    public ValueTask<ValueWebSocketReceiveResult> ReceiveAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<ValueWebSocketReceiveResult>(cancellationToken);
        }

        if (_incoming.Count == 0)
        {
            return BlockUntilCancelled(cancellationToken);
        }

        Frame frame = _incoming.Dequeue();

        if (frame.Type != WebSocketMessageType.Close)
        {
            frame.Payload.CopyTo(buffer.Span);
        }

        return ValueTask.FromResult(
            new ValueWebSocketReceiveResult(frame.Payload.Length, frame.Type, frame.EndOfMessage));
    }

    /// <inheritdoc/>
    public ValueTask SendAsync(
        ReadOnlyMemory<byte> buffer,
        WebSocketMessageType messageType,
        bool endOfMessage,
        CancellationToken cancellationToken)
    {
        Sent.Add((buffer.ToArray(), messageType));

        return BlockSend
            ? new ValueTask(Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancellationToken))
            : ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask CloseOutputAsync(
        WebSocketCloseStatus status,
        string? description,
        CancellationToken cancellationToken)
    {
        CloseCodes.Add((int)status);
        State = WebSocketState.Closed;

        return BlockClose
            ? new ValueTask(Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancellationToken))
            : ValueTask.CompletedTask;
    }

    private static async ValueTask<ValueWebSocketReceiveResult> BlockUntilCancelled(
        CancellationToken cancellationToken)
    {
        await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("The cancellation should have surfaced.");
    }

    private readonly record struct Frame(byte[] Payload, WebSocketMessageType Type, bool EndOfMessage);
}
