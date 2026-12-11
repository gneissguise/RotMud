using System.Buffers;
using RotMud.Core.Flags;

namespace RotMud.IO.Lexing;

/// <summary>
/// Character cursor over legacy ROT 1.4 area text. Mirrors the <c>fread_*</c>
/// primitives in <c>rot14-src/src/db.c</c> without allocating on the token path.
/// </summary>
/// <remarks>
/// <para>
/// The C reader is a <c>FILE *</c> cursor with a one-character <c>ungetc</c>
/// pushback cell that callers rely on across calls: the record loops push a
/// letter back that the outer loop later reads with <c>fread_letter</c>. The
/// same pushback is modelled here.
/// </para>
/// <para>
/// Deviations from C, all deliberate: malformed input raises
/// <see cref="AreaFormatException"/> with a line and column instead of calling
/// <c>exit(1)</c>; end of input is the <see cref="Eof"/> sentinel instead of the
/// byte <c>0xFF</c>; <see cref="ReadFlag"/> accumulates into <see cref="ulong"/>
/// so bits 31 to 51 survive (ROT stores flags in a 32-bit <c>int</c> and cannot
/// read <c>PLR_LONER</c> back); and <see cref="ReadToEol"/> stops at end of
/// input instead of looping forever.
/// </para>
/// <para>
/// Spans returned by <see cref="ReadWordSpan"/>, <see cref="ReadTildeString"/>,
/// and <see cref="ReadLineSpan"/> point either into the caller's source buffer
/// or, for multi-line strings, into a string created inside the call. Both stay
/// valid only while the source buffer is alive.
/// </para>
/// </remarks>
public ref struct AreaSpanLexer
{
    /// <summary>Value returned by <see cref="ReadLetter"/> and <see cref="Peek"/> at end of input.</summary>
    public const char Eof = '\uFFFF';

    // MAX_INPUT_LENGTH is 256 bytes, one of which held the C terminator.
    private const int MaxWordLength = 255;

    // isspace() in the "C" locale.
    private static readonly SearchValues<char> Whitespace = SearchValues.Create(" \t\n\v\f\r");

    private static readonly SearchValues<char> LineBreaks = SearchValues.Create("\r\n");

    private readonly ReadOnlySpan<char> _source;
    private readonly string? _sourceName;

    private int _pos;
    private int _line;
    private int _lineStart;
    private bool _hasPushback;
    private char _pushed;

    /// <summary>Creates a cursor at the first character of <paramref name="source"/>.</summary>
    /// <param name="source">Whole area file text; the cursor never copies it.</param>
    /// <param name="sourceName">
    /// File name reported in diagnostics and exceptions, or null when the caller has none.
    /// </param>
    public AreaSpanLexer(ReadOnlySpan<char> source, string? sourceName = null)
    {
        _source = source;
        _sourceName = sourceName;
        _pos = 0;
        _line = 1;
        _lineStart = 0;
        _hasPushback = false;
        _pushed = Eof;
    }

    /// <summary>Index into the source of the next unread character.</summary>
    public readonly int Position => _pos;

    /// <summary>1-based line of the cursor.</summary>
    public readonly int Line => _line;

    /// <summary>1-based column of the cursor.</summary>
    public readonly int Column => _pos - _lineStart + 1;

    /// <summary>True when no character and no pushback remain.</summary>
    public readonly bool IsAtEnd => !_hasPushback && _pos >= _source.Length;

    /// <summary>
    /// Returns the next character without consuming it. Returns <see cref="Eof"/>
    /// at end of input.
    /// </summary>
    public char Peek()
    {
        char c = NextChar();
        PushBack(c);
        return c;
    }

    /// <summary>
    /// <c>fread_letter</c>: skips whitespace and returns the next character.
    /// Returns <see cref="Eof"/> at end of input; the caller decides whether that
    /// is an error.
    /// </summary>
    public char ReadLetter()
    {
        SkipWhitespace();
        return NextChar();
    }

    /// <summary>
    /// <c>fread_number</c>: optional single <c>+</c> or <c>-</c>, then decimal
    /// digits, then optional <c>|</c> chains whose values are added. A literal
    /// space terminator is consumed; any other terminator is pushed back. The
    /// sign applies to the leading term only, as in <c>db.c</c>, so <c>-1|2</c>
    /// is <c>1</c> and <c>1|-2</c> is <c>-1</c>.
    /// </summary>
    /// <exception cref="AreaFormatException">No decimal digit followed the optional sign.</exception>
    public int ReadNumber()
    {
        int number = 0;

        while (true)
        {
            SkipWhitespace();

            char c = NextChar();
            bool negative = false;

            if (c == '+')
            {
                c = NextChar();
            }
            else if (c == '-')
            {
                negative = true;
                c = NextChar();
            }

            if (!IsDigit(c))
            {
                throw Error($"Expected a decimal digit but found {Describe(c)}.");
            }

            int term = 0;
            while (IsDigit(c))
            {
                term = unchecked((term * 10) + (c - '0'));
                c = NextChar();
            }

            // db.c negates each term before adding the '|' chain.
            if (negative)
            {
                term = unchecked(-term);
            }

            number = unchecked(number + term);

            if (c == '|')
            {
                continue;
            }

            if (c != ' ')
            {
                PushBack(c);
            }

            return number;
        }
    }

    /// <summary>
    /// <c>fread_flag</c>: optional <c>-</c> before a term, then ASCII letter
    /// bits (<c>A</c> to <c>Z</c> are bits 0 to 25, <c>a</c> to <c>z</c> are bits
    /// 26 to 51), then decimal digits, then optional <c>|</c> chains whose
    /// values are added. A <c>-</c> negates the remainder of its chain, so
    /// nested signs toggle the sign of later terms. A literal space terminator
    /// is consumed; any other terminator is pushed back. Characters outside the
    /// letter and digit ranges end the token rather than raising an error.
    /// </summary>
    public ulong ReadFlag()
    {
        ulong value = 0;
        bool flipped = false;

        while (true)
        {
            SkipWhitespace();

            char c = NextChar();
            if (c == '-')
            {
                flipped = !flipped;
                c = NextChar();
            }

            ulong term = 0;

            if (!IsDigit(c))
            {
                while (IsLetter(c))
                {
                    term += FlagParser.LetterBit(c);
                    c = NextChar();
                }
            }

            while (IsDigit(c))
            {
                term = unchecked((term * 10) + (ulong)(c - '0'));
                c = NextChar();
            }

            // A leading '-' negates the rest of that chain, so each later term
            // inherits the sign parity seen so far.
            value = unchecked(value + (flipped ? unchecked(0UL - term) : term));

            if (c == '|')
            {
                continue;
            }

            if (c != ' ')
            {
                PushBack(c);
            }

            return value;
        }
    }

    /// <summary>
    /// <c>fread_word</c>: one whitespace-delimited token, or the contents of a
    /// <c>'...'</c> or <c>"..."</c> quoted token with the quotes stripped. An
    /// unquoted token pushes its whitespace terminator back; a closing quote is
    /// consumed. Tokens longer than 255 characters are rejected rather than
    /// truncated.
    /// </summary>
    /// <exception cref="AreaFormatException">The token is unterminated, overlong, or absent.</exception>
    public ReadOnlySpan<char> ReadWordSpan()
    {
        SkipWhitespace();

        char first = NextChar();
        if (first == Eof)
        {
            throw Error("Unexpected end of input while reading a word.");
        }

        if (first is '\'' or '"')
        {
            int quotedStart = _pos;
            int relative = _source[quotedStart..].IndexOf(first);
            if (relative < 0)
            {
                throw Error($"Quoted word is missing its closing {first}.");
            }

            if (relative > MaxWordLength)
            {
                throw Error($"Quoted word exceeds {MaxWordLength} characters.");
            }

            ReadOnlySpan<char> quoted = _source.Slice(quotedStart, relative);
            Advance(quotedStart, relative + 1);
            return quoted;
        }

        // NextChar() consumed the first character, so it sits at _pos - 1 whether
        // it came from the source or from the pushback cell.
        int start = _pos - 1;
        int terminator = _source[_pos..].IndexOfAny(Whitespace);
        int end = terminator < 0 ? _source.Length : _pos + terminator;

        int length = end - start;
        if (length > MaxWordLength)
        {
            throw Error($"Word exceeds {MaxWordLength} characters.");
        }

        ReadOnlySpan<char> word = _source.Slice(start, length);
        Advance(start, length);

        if (terminator >= 0)
        {
            PushBack(NextChar());
        }

        return word;
    }

    /// <summary>
    /// <c>fread_string</c>: skips leading whitespace, then reads up to the closing
    /// <c>~</c>. Bare carriage returns are dropped and every line feed is followed
    /// by a carriage return (so any newline becomes <c>\n\r</c>). A leading
    /// <c>~</c> yields the empty string, and a <c>#</c> has no special meaning.
    /// </summary>
    /// <remarks>
    /// A value without line breaks is returned as a slice of the source with no
    /// allocation. A value containing line breaks needs the newline rewrite, so
    /// one string is allocated and the returned span points into it.
    /// </remarks>
    /// <exception cref="AreaFormatException">The closing <c>~</c> is missing, or input ends first.</exception>
    public ReadOnlySpan<char> ReadTildeString()
    {
        SkipWhitespace();

        char first = NextChar();
        if (first == Eof)
        {
            throw Error("Unexpected end of input while reading a tilde-terminated string.");
        }

        if (first == '~')
        {
            return ReadOnlySpan<char>.Empty;
        }

        int contentStart = _pos - 1;
        int tilde = _source[contentStart..].IndexOf('~');
        if (tilde < 0)
        {
            throw Error("Tilde-terminated string is missing its closing '~'.");
        }

        ReadOnlySpan<char> raw = _source.Slice(contentStart, tilde);
        Advance(contentStart, tilde + 1);

        if (raw.IndexOfAny(LineBreaks) < 0)
        {
            return raw;
        }

        int written = raw.Length + raw.Count('\n') - raw.Count('\r');
        char[] buffer = ArrayPool<char>.Shared.Rent(written);
        try
        {
            int index = 0;
            foreach (char c in raw)
            {
                if (c == '\r')
                {
                    continue;
                }

                buffer[index++] = c;
                if (c == '\n')
                {
                    buffer[index++] = '\r';
                }
            }

            return new string(buffer, 0, index).AsSpan();
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// <c>fread_to_eol</c>: consumes through the first line break, then skips any
    /// following blank lines and pushes back the first character of the next
    /// non-blank line. Stops at end of input instead of looping as the C version
    /// does.
    /// </summary>
    public void ReadToEol()
    {
        while (true)
        {
            char c = NextChar();
            if (c == Eof)
            {
                return;
            }

            if (c is '\n' or '\r')
            {
                break;
            }
        }

        while (true)
        {
            char c = NextChar();
            if (c == Eof)
            {
                return;
            }

            if (c is not '\n' and not '\r')
            {
                PushBack(c);
                return;
            }
        }
    }

    /// <summary><c>getc()</c>: pushback first, then the source, then <see cref="Eof"/>.</summary>
    private char NextChar()
    {
        if (_hasPushback)
        {
            _hasPushback = false;
            return _pushed;
        }

        if (_pos >= _source.Length)
        {
            return Eof;
        }

        int start = _pos;
        Advance(start, 1);
        return _source[start];
    }

    /// <summary>
    /// <c>ungetc</c>: pushes one character back so the next read returns it.
    /// The character must be one just read from this cursor, which is how the
    /// record loops use it. Pushing <see cref="Eof"/> is a no-op, as in C.
    /// </summary>
    /// <exception cref="InvalidOperationException">Nothing has been read from the cursor yet.</exception>
    public void PushBack(char c)
    {
        if (c == Eof)
        {
            return;
        }

        if (_pos == 0)
        {
            throw new InvalidOperationException("PushBack requires a character already read from the lexer.");
        }

        _hasPushback = true;
        _pushed = c;
    }

    /// <summary>
    /// <c>fread_string_eol</c>: skips whitespace, then returns the rest of the
    /// line without its terminator. The line break is consumed, including the
    /// second half of a <c>\r\n</c> or <c>\n\r</c> pair.
    /// </summary>
    public ReadOnlySpan<char> ReadLineSpan()
    {
        SkipWhitespace();

        char first = NextChar();
        if (first == Eof)
        {
            return ReadOnlySpan<char>.Empty;
        }

        int start = _pos - 1;
        int length = _source[start..].IndexOfAny(LineBreaks);
        if (length < 0)
        {
            _pos = _source.Length;
            return _source[start..];
        }

        ReadOnlySpan<char> line = _source.Slice(start, length);
        Advance(start, length);

        char terminator = NextChar();
        char next = Peek();
        if ((terminator == '\r' && next == '\n') || (terminator == '\n' && next == '\r'))
        {
            NextChar();
        }

        return line;
    }

    private void SkipWhitespace()
    {
        if (_hasPushback)
        {
            if (!Whitespace.Contains(_pushed))
            {
                return;
            }

            _hasPushback = false;
        }

        int start = _pos;
        if (start >= _source.Length)
        {
            return;
        }

        int length = _source[start..].IndexOfAnyExcept(Whitespace);
        if (length < 0)
        {
            length = _source.Length - start;
        }

        Advance(start, length);
    }

    /// <summary>Moves the cursor to <paramref name="start"/> + <paramref name="count"/>, tracking lines.</summary>
    private void Advance(int start, int count)
    {
        if (count <= 0)
        {
            _pos = start;
            return;
        }

        ReadOnlySpan<char> slice = _source.Slice(start, count);
        int newlines = slice.Count('\n');
        if (newlines > 0)
        {
            _line += newlines;
            _lineStart = start + slice.LastIndexOf('\n') + 1;
        }

        _pos = start + count;
    }

    private readonly AreaFormatException Error(string message)
        => new(message, _sourceName, _line, _pos - _lineStart + 1);

    private static string Describe(char c) => c == Eof ? "end of input" : $"'{c}'";

    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    private static bool IsLetter(char c) => c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');
}
