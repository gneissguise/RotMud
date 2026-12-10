using System.Globalization;

namespace RotMud.Commands.Combat;

/// <summary>
/// A stack buffer that builds a short phrase, so a combat message costs no allocation.
/// </summary>
/// <remarks>
/// <para>
/// The damage messages are assembled from a verb, a noun, and a punctuation mark, which is
/// exactly the shape a string concatenation would allocate for on every swing. A fixed
/// buffer and an append cursor keep the hot path allocation free; the buffer is sized for
/// the longest message the engine sends.
/// </para>
/// <para>
/// Every append mutates this builder in place and returns nothing. A fluent version would
/// have to return the struct by value, and a chained call would then write into a copy and
/// silently drop everything after the first segment.
/// </para>
/// </remarks>
internal ref struct PhraseBuilder
{
    private readonly Span<char> _buffer;
    private int _length;

    /// <summary>Wraps a caller-owned stack buffer.</summary>
    /// <param name="buffer">Storage for the phrase.</param>
    public PhraseBuilder(Span<char> buffer)
    {
        _buffer = buffer;
        _length = 0;
    }

    /// <summary>Characters written so far.</summary>
    public readonly int Length => _length;

    /// <summary>The phrase built so far.</summary>
    public readonly ReadOnlySpan<char> Text => _buffer[.._length];

    /// <summary>Discards the phrase so the buffer can be reused.</summary>
    public void Clear() => _length = 0;

    /// <summary>Appends literal text, truncating rather than throwing if the buffer fills.</summary>
    /// <param name="text">Text to append.</param>
    public void Append(ReadOnlySpan<char> text)
    {
        int room = _buffer.Length - _length;

        if (room <= 0)
        {
            return;
        }

        int count = Math.Min(text.Length, room);
        text[..count].CopyTo(_buffer[_length..]);
        _length += count;
    }

    /// <summary>Appends two segments in order.</summary>
    /// <param name="first">First segment.</param>
    /// <param name="second">Second segment.</param>
    public void Append(ReadOnlySpan<char> first, ReadOnlySpan<char> second)
    {
        Append(first);
        Append(second);
    }

    /// <summary>Appends three segments in order.</summary>
    /// <param name="first">First segment.</param>
    /// <param name="second">Second segment.</param>
    /// <param name="third">Third segment.</param>
    public void Append(ReadOnlySpan<char> first, ReadOnlySpan<char> second, ReadOnlySpan<char> third)
    {
        Append(first);
        Append(second);
        Append(third);
    }

    /// <summary>Appends four segments in order.</summary>
    /// <param name="first">First segment.</param>
    /// <param name="second">Second segment.</param>
    /// <param name="third">Third segment.</param>
    /// <param name="fourth">Fourth segment.</param>
    public void Append(
        ReadOnlySpan<char> first,
        ReadOnlySpan<char> second,
        ReadOnlySpan<char> third,
        ReadOnlySpan<char> fourth)
    {
        Append(first);
        Append(second);
        Append(third);
        Append(fourth);
    }

    /// <summary>Appends five segments in order.</summary>
    /// <param name="first">First segment.</param>
    /// <param name="second">Second segment.</param>
    /// <param name="third">Third segment.</param>
    /// <param name="fourth">Fourth segment.</param>
    /// <param name="fifth">Fifth segment.</param>
    public void Append(
        ReadOnlySpan<char> first,
        ReadOnlySpan<char> second,
        ReadOnlySpan<char> third,
        ReadOnlySpan<char> fourth,
        ReadOnlySpan<char> fifth)
    {
        Append(first);
        Append(second);
        Append(third);
        Append(fourth);
        Append(fifth);
    }

    /// <summary>Appends one character.</summary>
    /// <param name="value">Character to append.</param>
    public void Append(char value)
    {
        if (_length < _buffer.Length)
        {
            _buffer[_length++] = value;
        }
    }

    /// <summary>Appends a decimal number.</summary>
    /// <param name="value">Number to append.</param>
    public void Append(int value)
    {
        if (value.TryFormat(_buffer[_length..], out int written, provider: CultureInfo.InvariantCulture))
        {
            _length += written;
        }
    }
}
