namespace RotMud.Server.Net;

/// <summary>
/// Splits one WebSocket text frame into input lines.
/// </summary>
/// <remarks>
/// <para>
/// Lines end at <c>\n</c>, <c>\r</c>, or <c>\r\n</c>. Consecutive terminators are
/// consumed as a single break, matching the protocol contract in
/// <c>docs/protocol/websocket.md</c> rather than the C <c>read_from_buffer</c>
/// byte cursor, which relies on the caller to resubmit leftovers.
/// </para>
/// <para>
/// A frame made only of terminators still yields one empty line so that pressing
/// Enter produces a blank command. Trailing terminators produce no extra line.
/// </para>
/// <para>
/// <see cref="OverLineLimit"/> reports that the frame carried more than
/// <see cref="WebConstants.MaxLinesPerFrame"/> lines; the caller closes with
/// <see cref="WebSocketCloseCode.PolicyViolation"/>. <see cref="ContainsNul"/>
/// is computed once for the whole frame; the caller closes with
/// <see cref="WebSocketCloseCode.InvalidPayload"/>.
/// </para>
/// </remarks>
public ref struct TextFrameLineReader
{
    private readonly ReadOnlySpan<char> _text;
    private int _position;
    private int _lines;

    /// <summary>Creates a reader over one decoded text frame.</summary>
    /// <param name="text">Decoded frame contents.</param>
    public TextFrameLineReader(ReadOnlySpan<char> text)
    {
        _text = text;
        _position = 0;
        _lines = 0;
        ContainsNul = text.Contains('\0');
    }

    /// <summary>Whether the frame contains a NUL character.</summary>
    public bool ContainsNul { get; }

    /// <summary>Lines read so far.</summary>
    public readonly int LinesRead => _lines;

    /// <summary>Whether more than <see cref="WebConstants.MaxLinesPerFrame"/> lines were present.</summary>
    public readonly bool OverLineLimit => _lines > WebConstants.MaxLinesPerFrame;

    /// <summary>Reads the next line.</summary>
    /// <param name="line">The line, without its terminator.</param>
    /// <returns>Whether a line was available.</returns>
    public bool TryReadLine(out ReadOnlySpan<char> line)
    {
        line = default;

        if (_position >= _text.Length)
        {
            return false;
        }

        int start = _position;
        while (start < _text.Length && IsTerminator(_text[start]))
        {
            start++;
        }

        if (start >= _text.Length)
        {
            _position = _text.Length;
            if (_lines == 0)
            {
                _lines = 1;
                return true;
            }

            return false;
        }

        int end = start;
        while (end < _text.Length && !IsTerminator(_text[end]))
        {
            end++;
        }

        _position = end;
        _lines++;
        line = _text[start..end];
        return true;
    }

    private static bool IsTerminator(char value) => value is '\n' or '\r';
}
