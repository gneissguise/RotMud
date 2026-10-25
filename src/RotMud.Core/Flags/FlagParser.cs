namespace RotMud.Core.Flags;

/// <summary>
/// Parses ROT flag expressions exactly as <c>fread_flag</c> in
/// <c>ROT1_4Src/src/db.c</c> does, but from a complete span instead of a file
/// cursor.
/// </summary>
/// <remarks>
/// <para>
/// Grammar: an optional leading <c>-</c>, then either a run of ASCII letters
/// (<c>A</c> to <c>Z</c> are bits 0 to 25, <c>a</c> to <c>z</c> are bits 26 to
/// 51) or decimal digits, then an optional <c>|</c> followed by another
/// expression. Values are added, not OR-ed, because <c>fread_flag</c> uses
/// <c>+=</c>; for disjoint bits the two are identical, while <c>A|A</c> is 2.
/// A leading <c>-</c> negates the whole expression through two's complement
/// (<c>0UL - value</c>), matching C sign extension.
/// </para>
/// <para>
/// Accumulation is 64-bit and unchecked, so duplicate bits and long digit runs
/// wrap rather than fail. Area files never approach the limit; the port avoids
/// the C reader's 32-bit truncation.
/// </para>
/// <para>
/// Unlike the C reader, which pushes an unexpected character back to the file
/// and returns, <see cref="TryParse"/> requires the whole span to be consumed.
/// That makes it suitable for command arguments and tests. The file cursor in
/// <c>AreaSpanLexer.ReadFlag</c> keeps the pushback behavior.
/// </para>
/// <para>
/// Parsing allocates nothing. <see cref="Parse"/> allocates only for its
/// exception message.
/// </para>
/// </remarks>
public static class FlagParser
{
    /// <summary>Parses <paramref name="text"/> into a 64-bit flag mask.</summary>
    /// <exception cref="FormatException"><paramref name="text"/> is not a flag expression.</exception>
    public static ulong Parse(ReadOnlySpan<char> text)
    {
        if (!TryParse(text, out ulong flags))
        {
            throw new FormatException($"'{text.ToString()}' is not a flag expression.");
        }

        return flags;
    }

    /// <summary>Attempts to parse <paramref name="text"/> without throwing.</summary>
    /// <param name="text">Text such as <c>AB</c>, <c>g</c>, <c>100|A</c>, or <c>-AB</c>.</param>
    /// <param name="flags">The parsed mask, or zero on failure.</param>
    /// <returns><see langword="true"/> when parsing succeeded.</returns>
    public static bool TryParse(ReadOnlySpan<char> text, out ulong flags)
    {
        flags = 0;

        ReadOnlySpan<char> remaining = text.Trim();
        ulong value = 0;

        // fread_flag returns sign * (term + rest), so every term is multiplied
        // by the product of all signs seen so far. Track that product as a
        // toggle rather than recursing once per pipe.
        bool negate = false;

        while (true)
        {
            if (remaining.IsEmpty)
            {
                return false;
            }

            if (remaining[0] == '-')
            {
                negate = !negate;
                remaining = remaining[1..];
                if (remaining.IsEmpty)
                {
                    return false;
                }
            }

            ulong term = 0;
            int index = 0;

            // fread_flag only consumes letters when the term does not start
            // with a digit, so "AB12" is 312 and "12AB" is invalid.
            if (!IsDigit(remaining[0]))
            {
                while (index < remaining.Length && IsLetter(remaining[index]))
                {
                    term = unchecked(term + LetterBit(remaining[index]));
                    index++;
                }
            }

            while (index < remaining.Length && IsDigit(remaining[index]))
            {
                term = unchecked((term * 10) + (ulong)(remaining[index] - '0'));
                index++;
            }

            if (negate)
            {
                term = unchecked(0UL - term);
            }

            value = unchecked(value + term);

            if (index == remaining.Length)
            {
                flags = value;
                return true;
            }

            if (remaining[index] != '|')
            {
                return false;
            }

            remaining = remaining[(index + 1)..].TrimStart();
        }
    }

    /// <summary>
    /// Maps a letter to its bit: <c>A</c> to <c>Z</c> are bits 0 to 25 and
    /// <c>a</c> to <c>z</c> are bits 26 to 51. Any other character yields zero,
    /// mirroring <c>flag_convert</c> in <c>db.c</c>.
    /// </summary>
    public static ulong LetterBit(char letter) => letter switch
    {
        >= 'A' and <= 'Z' => 1UL << (letter - 'A'),
        >= 'a' and <= 'z' => 1UL << (26 + (letter - 'a')),
        _ => 0UL,
    };

    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    private static bool IsLetter(char c) => c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');
}
