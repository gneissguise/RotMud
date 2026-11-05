namespace RotMud.Commands.Lookup;

/// <summary>
/// Span-based ports of the argument helpers in <c>interp.c</c>: <c>one_argument</c>
/// and <c>number_argument</c>.
/// </summary>
/// <remarks>
/// The C versions copy the word into a caller buffer and lowercase it as they go.
/// The port returns a slice instead, because every comparison it feeds is already
/// case-insensitive. Nothing here allocates.
/// </remarks>
public static class ArgumentReader
{
    /// <summary>
    /// Reads the next whitespace-delimited word and advances past it, matching
    /// <c>one_argument</c> (<c>interp.c:815</c>). A leading <c>'</c> or <c>"</c>
    /// switches the terminator to that quote, which is consumed and dropped.
    /// </summary>
    /// <param name="argument">Remaining argument text.</param>
    /// <param name="remainder">Text after the word, with whitespace trimmed.</param>
    /// <returns>The word, or an empty span when no word is left.</returns>
    public static ReadOnlySpan<char> Word(ReadOnlySpan<char> argument, out ReadOnlySpan<char> remainder)
    {
        ReadOnlySpan<char> text = argument.TrimStart();

        if (text.IsEmpty)
        {
            remainder = default;
            return default;
        }

        char terminator = ' ';
        if (text[0] is '\'' or '"')
        {
            terminator = text[0];
            text = text[1..];
        }

        int length = 0;
        if (terminator == ' ')
        {
            while (length < text.Length && !char.IsWhiteSpace(text[length]))
            {
                length++;
            }
        }
        else
        {
            while (length < text.Length && text[length] != terminator)
            {
                length++;
            }
        }

        ReadOnlySpan<char> word = text[..length];
        remainder = length < text.Length ? text[(length + 1)..].TrimStart() : default;
        return word;
    }

    /// <summary>
    /// Splits a <c>count.name</c> argument, matching <c>number_argument</c>
    /// (<c>interp.c:750</c>). The prefix is parsed the way <c>atoi</c> does, so a
    /// missing or non-numeric prefix yields zero and the count never matches.
    /// </summary>
    /// <param name="argument">Argument to split at the first period.</param>
    /// <param name="name">Text after the period, or the whole argument when there is none.</param>
    /// <returns>The requested occurrence, or 1 when the argument has no period.</returns>
    public static int NumberArgument(ReadOnlySpan<char> argument, out ReadOnlySpan<char> name)
    {
        int separator = argument.IndexOf('.');
        if (separator < 0)
        {
            name = argument;
            return 1;
        }

        name = argument[(separator + 1)..];
        return ParseLeadingNumber(argument[..separator]);
    }

    /// <summary>
    /// Splits a <c>count*name</c> argument, matching <c>mult_argument</c> (<c>interp.c</c>).
    /// </summary>
    /// <param name="argument">Argument to split at the first asterisk.</param>
    /// <param name="name">Text after the asterisk, or the whole argument when there is none.</param>
    /// <returns>The count, or 1 when the argument carries no asterisk.</returns>
    /// <remarks>
    /// Only the asterisk form carries a count. <c>buy 3 sword</c> asks for an item named
    /// <c>3 sword</c>, which is why the source can reject a negative count at all: a player has
    /// to write <c>buy -1*sword</c> to reach that branch.
    /// </remarks>
    public static int MultArgument(ReadOnlySpan<char> argument, out ReadOnlySpan<char> name)
    {
        int separator = argument.IndexOf('*');

        if (separator < 0)
        {
            name = argument;
            return 1;
        }

        name = argument[(separator + 1)..];
        return ParseLeadingNumber(argument[..separator]);
    }

    /// <summary>Parses a leading integer the way <c>atoi</c> does, returning 0 when there are no digits.</summary>
    /// <remarks>
    /// <c>atoi</c> overflow is undefined in C. Here the accumulator is a <see cref="long"/> and the
    /// result saturates at the <see cref="int"/> range, so a long digit run cannot wrap into a
    /// negative count that a caller then treats as free.
    /// </remarks>
    private static int ParseLeadingNumber(ReadOnlySpan<char> text)
    {
        int index = 0;
        bool negative = false;

        if (!text.IsEmpty && text[0] is '-' or '+')
        {
            negative = text[0] == '-';
            index++;
        }

        long value = 0;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            value = (value * 10) + (text[index] - '0');
            index++;

            if (value > int.MaxValue)
            {
                return negative ? int.MinValue : int.MaxValue;
            }
        }

        return (int)(negative ? -value : value);
    }
}
