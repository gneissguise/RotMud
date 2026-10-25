using System.Buffers;

namespace RotMud.Server.Net;

/// <summary>
/// A reusable, pool-backed <see cref="IBufferWriter{T}"/> used to build one
/// outbound payload before committing it to an <see cref="OutboundBuffer"/>.
/// </summary>
/// <remarks>
/// Not thread safe by design. The pulse loop uses the instance owned by
/// <see cref="DescriptorData"/>; the socket receive loop keeps its own local
/// instance, and both commit into the same thread-safe
/// <see cref="OutboundBuffer"/>.
/// </remarks>
public sealed class PooledBufferWriter : IBufferWriter<byte>, IDisposable
{
    private const int DefaultCapacity = 512;

    private byte[] _buffer;
    private int _written;

    /// <summary>Creates a writer with a pooled initial buffer.</summary>
    /// <param name="initialCapacity">Initial capacity in bytes.</param>
    public PooledBufferWriter(int initialCapacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(initialCapacity, 1);
        _buffer = ArrayPool<byte>.Shared.Rent(initialCapacity);
    }

    /// <summary>Bytes written since the last <see cref="Reset"/>.</summary>
    public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _written);

    /// <summary>Bytes written since the last <see cref="Reset"/>.</summary>
    public int WrittenCount => _written;

    /// <inheritdoc/>
    public void Advance(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, _buffer.Length - _written);
        _written += count;
    }

    /// <inheritdoc/>
    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        Ensure(sizeHint);
        return _buffer.AsMemory(_written);
    }

    /// <inheritdoc/>
    public Span<byte> GetSpan(int sizeHint = 0)
    {
        Ensure(sizeHint);
        return _buffer.AsSpan(_written);
    }

    /// <summary>Discards the written bytes so the buffer can be reused.</summary>
    public void Reset() => _written = 0;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_buffer.Length != 0)
        {
            ArrayPool<byte>.Shared.Return(_buffer);
            _buffer = [];
            _written = 0;
        }
    }

    private void Ensure(int sizeHint)
    {
        int required = sizeHint < 1 ? 1 : sizeHint;

        if (_buffer.Length - _written >= required)
        {
            return;
        }

        int capacity = Math.Max(_buffer.Length * 2, _written + required);
        byte[] replacement = ArrayPool<byte>.Shared.Rent(capacity);
        _buffer.AsSpan(0, _written).CopyTo(replacement);
        ArrayPool<byte>.Shared.Return(_buffer);
        _buffer = replacement;
    }
}
