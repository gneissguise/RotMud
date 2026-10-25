using System.Buffers;
using System.Net.WebSockets;
using System.Threading.Channels;

namespace RotMud.Server.Net;

/// <summary>
/// One queued outbound payload. Holds the pooled array so the send loop can
/// return it without a second lookup.
/// </summary>
public readonly struct OutboundChunk
{
    private readonly byte[]? _buffer;

    /// <summary>Wraps a pooled array.</summary>
    /// <param name="buffer">Array rented from the shared pool.</param>
    /// <param name="length">Number of valid bytes at the start of the array.</param>
    /// <param name="messageType">Whether the payload is game text or a control frame.</param>
    public OutboundChunk(byte[] buffer, int length, WebSocketMessageType messageType)
    {
        _buffer = buffer;
        Length = length;
        MessageType = messageType;
    }

    /// <summary>Number of valid bytes.</summary>
    public int Length { get; }

    /// <summary>Whether the payload is game text or a control frame.</summary>
    public WebSocketMessageType MessageType { get; }

    /// <summary>View over the valid bytes.</summary>
    public ReadOnlyMemory<byte> Memory => _buffer is null ? default : _buffer.AsMemory(0, Length);

    /// <summary>The pooled array, or null for the default value.</summary>
    internal byte[]? Buffer => _buffer;
}

/// <summary>
/// Per-connection outbound queue.
/// </summary>
/// <remarks>
/// <para>
/// Two threads produce output: the socket receive loop, for protocol errors, and
/// the pulse loop, for game text and prompts. <see cref="Channel{T}"/> supports
/// multiple writers with a single reader, which is why this is not a
/// <c>System.IO.Pipelines</c> writer: <c>PipeWriter</c> allows one writer only.
/// </para>
/// <para>
/// Payloads are copied into a rented array and released by the send loop, so the
/// pulse loop never awaits. <see cref="PendingBytes"/> covers both queued and
/// in-flight bytes; above <see cref="WebConstants.MaxOutboundBacklogBytes"/> the
/// connection is a slow consumer and is closed with
/// <see cref="WebSocketCloseCode.SlowConsumer"/>.
/// </para>
/// </remarks>
public sealed class OutboundBuffer : IDisposable
{
    private readonly Channel<OutboundChunk> _chunks = Channel.CreateUnbounded<OutboundChunk>(
        new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false,
        });

    private long _pendingBytes;

    /// <summary>Bytes queued but not yet sent.</summary>
    public long PendingBytes => Interlocked.Read(ref _pendingBytes);

    /// <summary>Whether anything is waiting to be sent.</summary>
    public bool HasPendingData => PendingBytes > 0;

    /// <summary>Whether the backlog exceeded <see cref="WebConstants.MaxOutboundBacklogBytes"/>.</summary>
    public bool OverBudget => PendingBytes > WebConstants.MaxOutboundBacklogBytes;

    /// <summary>Queues a game text payload for the send loop. Safe from any thread.</summary>
    /// <param name="bytes">Payload to queue.</param>
    /// <returns><see langword="false"/> when the buffer was already completed.</returns>
    public bool TryCommitText(ReadOnlySpan<byte> bytes) =>
        TryCommit(bytes, WebSocketMessageType.Text);

    /// <summary>Queues a JSON control payload for the send loop. Safe from any thread.</summary>
    /// <param name="bytes">Payload to queue.</param>
    /// <returns><see langword="false"/> when the buffer was already completed.</returns>
    public bool TryCommitBinary(ReadOnlySpan<byte> bytes) =>
        TryCommit(bytes, WebSocketMessageType.Binary);

    /// <summary>Queues a payload for the send loop. Safe from any thread.</summary>
    /// <param name="bytes">Payload to queue.</param>
    /// <param name="messageType">Whether the payload is game text or a control frame.</param>
    /// <returns><see langword="false"/> when the buffer was already completed.</returns>
    public bool TryCommit(ReadOnlySpan<byte> bytes, WebSocketMessageType messageType)
    {
        if (bytes.IsEmpty)
        {
            return true;
        }

        byte[] buffer = ArrayPool<byte>.Shared.Rent(bytes.Length);
        bytes.CopyTo(buffer);

        Interlocked.Add(ref _pendingBytes, bytes.Length);

        if (_chunks.Writer.TryWrite(new OutboundChunk(buffer, bytes.Length, messageType)))
        {
            return true;
        }

        Interlocked.Add(ref _pendingBytes, -bytes.Length);
        ArrayPool<byte>.Shared.Return(buffer);
        return false;
    }

    /// <summary>Takes the next payload for the send loop.</summary>
    /// <param name="cancellationToken">Stops the wait when the connection ends.</param>
    /// <returns>The next payload.</returns>
    public ValueTask<OutboundChunk> ReadAsync(CancellationToken cancellationToken) =>
        _chunks.Reader.ReadAsync(cancellationToken);

    /// <summary>Takes the next payload if one is ready. Used by tests and diagnostics.</summary>
    /// <param name="chunk">The next payload.</param>
    /// <returns>Whether a payload was available.</returns>
    public bool TryRead(out OutboundChunk chunk) => _chunks.Reader.TryRead(out chunk);

    /// <summary>Returns a payload to the pool once it has been sent.</summary>
    /// <param name="chunk">Payload taken from <see cref="ReadAsync"/>.</param>
    public void Release(in OutboundChunk chunk)
    {
        Interlocked.Add(ref _pendingBytes, -chunk.Length);

        if (chunk.Buffer is { } buffer)
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Stops accepting output. Queued payloads stay readable.</summary>
    public void Complete() => _chunks.Writer.TryComplete();

    /// <summary>Stops accepting output and returns every queued payload to the pool.</summary>
    public void Dispose()
    {
        Complete();

        while (_chunks.Reader.TryRead(out OutboundChunk chunk))
        {
            Release(chunk);
        }
    }
}
