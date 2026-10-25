using System.Threading.Channels;

namespace RotMud.Server.Net;

/// <summary>
/// Per-connection inbound mailbox. The transport writes whole lines; the pulse
/// loop reads at most one line per pulse, which is the hold that
/// <c>read_from_descriptor</c> and <c>read_from_buffer</c> enforce through
/// <c>incomm</c> in <c>ROT1_4Src/src/comm.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// The channel is bounded and written with a non-blocking <c>TryWrite</c>, so a
/// client that floods input has surplus lines refused and counted instead of
/// growing an unbounded queue. The transport can disconnect once
/// <see cref="DroppedInput"/> moves.
/// </para>
/// <para>
/// <see cref="Channel"/> is created with single writer and single reader because
/// one socket reader task writes and the pulse loop reads. Do not share an
/// instance across readers.
/// </para>
/// </remarks>
public sealed class ConnectionChannel : IDisposable
{
    /// <summary>Default number of queued lines before input starts being dropped.</summary>
    public const int DefaultCapacity = 64;

    private readonly Channel<string> _inbound;

    /// <summary>Creates a mailbox.</summary>
    /// <param name="capacity">Queue depth; must be at least one.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is not positive.</exception>
    public ConnectionChannel(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _inbound = Channel.CreateBounded<string>(new BoundedChannelOptions(capacity)
        {
            SingleWriter = true,
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait,
        });
    }

    /// <summary>Number of lines dropped because the queue was full.</summary>
    public long DroppedInput { get; private set; }

    /// <summary>Whether any input has been dropped.</summary>
    public bool Overloaded => DroppedInput > 0;

    /// <summary>Number of lines waiting for the pulse loop.</summary>
    public int PendingCount => _inbound.Reader.Count;

    /// <summary>Whether a command is waiting to be dispatched.</summary>
    public bool HasPendingCommand => _inbound.Reader.Count > 0;

    /// <summary>Queues one line for the pulse loop. Called from the transport task only.</summary>
    /// <param name="line">Canonical command text.</param>
    /// <returns><see langword="false"/> when the queue was full and the line was dropped.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="line"/> is null.</exception>
    public bool TryEnqueue(string line)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (_inbound.Writer.TryWrite(line))
        {
            return true;
        }

        DroppedInput++;
        return false;
    }

    /// <summary>Takes at most one pending command for this pulse.</summary>
    /// <param name="command">The command text, or an empty string when none is pending.</param>
    /// <returns>Whether a command was taken.</returns>
    public bool TryDequeueCommand(out string command) => _inbound.Reader.TryRead(out command!);

    /// <summary>Stops accepting input. Already queued lines stay readable.</summary>
    public void Complete() => _inbound.Writer.TryComplete();

    /// <summary>Stops accepting input.</summary>
    public void Dispose() => Complete();
}
