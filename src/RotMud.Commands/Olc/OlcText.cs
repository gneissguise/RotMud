// Ported from RoT 1.4 (ROT1_4Src/src/string.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;

namespace RotMud.Commands.Olc;

/// <summary>
/// The five string helpers of <c>string.c</c>: <c>format_string</c>,
/// <c>string_replace</c>, <c>first_arg</c>, <c>string_unpad</c>, and
/// <c>string_proper</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Every editor runs its captured description through <see cref="Format"/> before it stores
/// it, which is why the word wrapper lives here rather than in the room editor: it is the
/// one helper all four editors share. The C reads and writes a fixed
/// <c>MAX_STRING_LENGTH</c> stack buffer with index arithmetic that dips below zero on the
/// first character; the port keeps the same arithmetic but treats an out-of-range
/// look-behind as "not a space", so a description that starts with a space keeps it instead
/// of depending on whatever the C's stack held.
/// </para>
/// <para>
/// Only <see cref="Format"/>, <see cref="Replace"/>, <see cref="Unpad"/>, and
/// <see cref="Proper"/> allocate, because each returns the rewritten text. The editor
/// command parsed out by <see cref="FirstArgument"/> is a slice of the caller's line.
/// </para>
/// </remarks>
public static class OlcText
{
    /// <summary>The source's <c>MAX_STRING_LENGTH</c> (<c>merc.h:179</c>).</summary>
    public const int MaxStringLength = 4608;

    /// <summary>Column the wrapper breaks after, the source's <c>for (i = 0; i &lt; 77; i++)</c>.</summary>
    private const int WrapWidth = 77;

    /// <summary>Last column searched for a break once a line is already open.</summary>
    private const int WrapSearchOpen = 76;

    /// <summary>Last column searched for a break on the first line, which has no indent.</summary>
    private const int WrapSearchClosed = 73;

    /// <summary>Characters kept when a run has no space to break at, before the hyphen.</summary>
    private const int HyphenBreak = 75;

    /// <summary>
    /// Re-wraps and re-indents a description, the <c>format_string</c> port.
    /// </summary>
    /// <param name="text">Text as the builder typed it.</param>
    /// <returns>
    /// The text with runs of spaces collapsed, two spaces after a full stop, the first
    /// letter of each sentence capitalised, wrapped at 77 columns, and terminated with a
    /// <c>\n\r</c> break.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static string Format(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        char[] scratch = new char[MaxStringLength];
        int length = Collapse(scratch, text);

        return Wrap(scratch.AsSpan(0, length));
    }

    /// <summary>
    /// Substitutes the first occurrence of one substring, the <c>string_replace</c> port.
    /// </summary>
    /// <param name="text">Text to search.</param>
    /// <param name="oldText">Substring to find. Empty inserts the replacement at the front.</param>
    /// <param name="replacement">Text to put in its place.</param>
    /// <returns>The rewritten text, or the original when the substring is absent.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static string Replace(string text, ReadOnlySpan<char> oldText, ReadOnlySpan<char> replacement)
    {
        ArgumentNullException.ThrowIfNull(text);

        int at = text.AsSpan().IndexOf(oldText, StringComparison.Ordinal);

        if (at < 0)
        {
            return text;
        }

        StringBuilder builder = new(text.Length - oldText.Length + replacement.Length);
        builder.Append(text, 0, at);
        builder.Append(replacement);
        builder.Append(text, at + oldText.Length, text.Length - at - oldText.Length);

        return builder.ToString();
    }

    /// <summary>Trims the surrounding spaces, the <c>string_unpad</c> port.</summary>
    /// <param name="text">Text to trim.</param>
    /// <returns>The text without leading or trailing spaces.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static string Unpad(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.AsSpan().Trim(' ').ToString();
    }

    /// <summary>
    /// Capitalises the first letter of every word, the <c>string_proper</c> port.
    /// </summary>
    /// <param name="text">Text to rewrite.</param>
    /// <returns>The text with each word's first letter upper-cased.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static string Proper(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        char[] buffer = text.ToCharArray();
        bool atWordStart = true;

        for (int index = 0; index < buffer.Length; index++)
        {
            if (buffer[index] == ' ')
            {
                atWordStart = true;
                continue;
            }

            if (atWordStart)
            {
                buffer[index] = char.ToUpperInvariant(buffer[index]);
                atWordStart = false;
            }
        }

        return new string(buffer);
    }

    /// <summary>
    /// Picks one argument off the front of a line, the <c>first_arg</c> port.
    /// </summary>
    /// <param name="argument">Line to read.</param>
    /// <param name="word">The argument, without the delimiters the source strips.</param>
    /// <returns>The rest of the line, with the spaces after the argument skipped.</returns>
    /// <remarks>
    /// The source understands <c>'</c>, <c>"</c>, <c>%</c>, and <c>(</c> as opening
    /// delimiters, which is what lets <c>.r "old string" "new string"</c> carry spaces.
    /// The C's case-folding flag is unused by every caller, so the port leaves the case
    /// alone.
    /// </remarks>
    public static ReadOnlySpan<char> FirstArgument(ReadOnlySpan<char> argument, out ReadOnlySpan<char> word)
    {
        int start = 0;

        while (start < argument.Length && argument[start] == ' ')
        {
            start++;
        }

        char end = ' ';

        if (start < argument.Length && argument[start] is '\'' or '"' or '%' or '(')
        {
            end = argument[start] == '(' ? ')' : argument[start];
            start++;
        }

        int stop = start;

        while (stop < argument.Length && argument[stop] != end)
        {
            stop++;
        }

        word = argument[start..stop];

        int rest = stop < argument.Length ? stop + 1 : stop;

        while (rest < argument.Length && argument[rest] == ' ')
        {
            rest++;
        }

        return argument[rest..];
    }

    /// <summary>Collapses whitespace and fixes sentence spacing, the first half of <c>format_string</c>.</summary>
    /// <param name="output">Destination buffer, at least <see cref="MaxStringLength"/> long.</param>
    /// <param name="text">Text to rewrite.</param>
    /// <returns>How many characters were written.</returns>
    private static int Collapse(Span<char> output, ReadOnlySpan<char> text)
    {
        int length = 0;
        bool capitalise = true;

        for (int index = 0; index < text.Length; index++)
        {
            char current = text[index];

            switch (current)
            {
                case '\n':
                case ' ':
                    if (!IsSpace(output, length - 1))
                    {
                        output[length++] = ' ';
                    }

                    break;

                case '\r':
                    break;

                case ')':
                    if (IsSentenceGap(output, length))
                    {
                        output[length - 2] = ')';
                        output[length - 1] = ' ';
                        output[length++] = ' ';
                    }
                    else
                    {
                        output[length++] = ')';
                    }

                    break;

                case '.':
                case '?':
                case '!':
                    {
                        bool quoted = index + 1 < text.Length && text[index + 1] == '"';

                        if (IsSentenceGap(output, length))
                        {
                            output[length - 2] = current;

                            if (quoted)
                            {
                                output[length - 1] = '"';
                                output[length++] = ' ';
                                output[length++] = ' ';
                                index++;
                            }
                            else
                            {
                                output[length - 1] = ' ';
                                output[length++] = ' ';
                            }
                        }
                        else
                        {
                            output[length++] = current;

                            if (quoted)
                            {
                                output[length++] = '"';
                                output[length++] = ' ';
                                output[length++] = ' ';
                                index++;
                            }
                            else
                            {
                                output[length++] = ' ';
                                output[length++] = ' ';
                            }
                        }

                        capitalise = true;
                        break;
                    }

                default:
                    output[length++] = capitalise ? char.ToUpperInvariant(current) : current;
                    capitalise = false;
                    break;
            }
        }

        return length;
    }

    /// <summary>Breaks the collapsed text at column 77, the second half of <c>format_string</c>.</summary>
    /// <param name="text">Collapsed text.</param>
    /// <returns>The wrapped text, terminated with a break.</returns>
    private static string Wrap(ReadOnlySpan<char> text)
    {
        StringBuilder output = new(text.Length + 8);
        int start = 0;

        while (true)
        {
            int scanned = 0;

            while (scanned < WrapWidth && start + scanned < text.Length)
            {
                scanned++;
            }

            if (scanned < WrapWidth)
            {
                // Everything left fits, which is also the case for an empty description.
                output.Append(text[start..]);
                break;
            }

            int limit = output.Length > 0 ? WrapSearchOpen : WrapSearchClosed;
            int at = limit;

            for (; at > 0; at--)
            {
                if (text[start + at] == ' ')
                {
                    break;
                }
            }

            if (at > 0)
            {
                output.Append(text.Slice(start, at));
                output.Append("\n\r");
                start += at + 1;

                while (start < text.Length && text[start] == ' ')
                {
                    start++;
                }
            }
            else
            {
                output.Append(text.Slice(start, HyphenBreak));
                output.Append("-\n\r");
                start += HyphenBreak + 1;
            }
        }

        if (output.Length < 2 || output[^2] != '\n')
        {
            output.Append("\n\r");
        }

        return output.ToString();
    }

    /// <summary>Whether the character before <paramref name="length"/> is a space.</summary>
    /// <param name="buffer">Text written so far.</param>
    /// <param name="index">Index to test.</param>
    /// <returns>False for a negative index, which is the C's out-of-range look-behind.</returns>
    private static bool IsSpace(ReadOnlySpan<char> buffer, int index) =>
        index >= 0 && buffer[index] == ' ';

    /// <summary>
    /// Whether the three characters before <paramref name="length"/> are a sentence end
    /// padded by two spaces.
    /// </summary>
    /// <param name="buffer">Text written so far.</param>
    /// <param name="length">How much of it is written.</param>
    /// <returns>True when the gap between two sentences is being rebuilt.</returns>
    private static bool IsSentenceGap(ReadOnlySpan<char> buffer, int length) =>
        IsSpace(buffer, length - 1)
        && IsSpace(buffer, length - 2)
        && length >= 3
        && buffer[length - 3] is '.' or '?' or '!';
}
