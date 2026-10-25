namespace RotMud.Core.Dice;

/// <summary>
/// Parses the compact dice notation used by port code, tests, and diagnostics:
/// <c>Count d Sides + Bonus</c>, for example <c>3d8+12</c>. The bonus and its
/// sign are optional, so <c>3d8</c> is also valid.
/// </summary>
/// <remarks>
/// <para>
/// Legacy <c>.are</c> files do not contain this notation. They store dice as
/// separate tokens (<c>3 d 8 + 12</c>) that the area loader reads one token at a
/// time. This parser exists for the in-memory form and never touches files.
/// </para>
/// <para>
/// Whitespace is allowed around the whole expression and around each token. The
/// separator is a lowercase <c>d</c>; uppercase is rejected because uppercase
/// letters are flag tokens elsewhere in the format. A leading <c>+</c> or
/// <c>-</c> on the bonus is accepted; negative bonuses are a port extension and
/// do not appear in the shipped corpus.
/// </para>
/// <para>
/// Parsing allocates nothing. <see cref="Parse"/> allocates only when building
/// its exception message.
/// </para>
/// </remarks>
public static class DiceRollParser
{
    /// <summary>Parses <paramref name="text"/> into a <see cref="DiceRoll"/>.</summary>
    /// <exception cref="FormatException">
    /// <paramref name="text"/> is not a dice expression such as <c>3d8+12</c>, or
    /// the largest possible result does not fit in an <see cref="int"/>.
    /// </exception>
    public static DiceRoll Parse(ReadOnlySpan<char> text)
    {
        if (!TryParse(text, out DiceRoll roll))
        {
            throw new FormatException(
                $"'{text.ToString()}' is not a dice expression such as '3d8+12'.");
        }

        return roll;
    }

    /// <summary>Attempts to parse <paramref name="text"/> without throwing.</summary>
    /// <param name="text">Text such as <c>18d9+100</c>.</param>
    /// <param name="roll">The parsed expression, or the default value on failure.</param>
    /// <returns><see langword="true"/> when parsing succeeded.</returns>
    public static bool TryParse(ReadOnlySpan<char> text, out DiceRoll roll)
    {
        roll = default;

        ReadOnlySpan<char> expression = text.Trim();
        int separator = expression.IndexOf('d');
        if (separator < 0)
        {
            return false;
        }

        ReadOnlySpan<char> tail = expression[(separator + 1)..];
        int signIndex = tail.IndexOfAny('+', '-');
        ReadOnlySpan<char> sidesText = signIndex < 0 ? tail : tail[..signIndex];
        ReadOnlySpan<char> bonusText = signIndex < 0 ? default : tail[signIndex..];

        if (!TryParseDigits(expression[..separator].Trim(), out int count)
            || !TryParseDigits(sidesText.Trim(), out int sides)
            || !TryParseBonus(bonusText, out int bonus))
        {
            return false;
        }

        long maximum = ((long)count * sides) + bonus;
        if (maximum is > int.MaxValue or < int.MinValue)
        {
            return false;
        }

        roll = new DiceRoll(count, sides, bonus);
        return true;
    }

    /// <summary>Parses an optional signed bonus.</summary>
    private static bool TryParseBonus(ReadOnlySpan<char> text, out int bonus)
    {
        bonus = 0;

        if (text.IsEmpty)
        {
            return true;
        }

        if (!TryParseDigits(text[1..].Trim(), out int magnitude))
        {
            return false;
        }

        bonus = text[0] == '-' ? -magnitude : magnitude;
        return true;
    }

    /// <summary>Parses a run of decimal digits, rejecting empty input and overflow.</summary>
    private static bool TryParseDigits(ReadOnlySpan<char> digits, out int value)
    {
        value = 0;

        if (digits.IsEmpty)
        {
            return false;
        }

        foreach (char c in digits)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }

            int digit = c - '0';
            if (value > (int.MaxValue - digit) / 10)
            {
                return false;
            }

            value = (value * 10) + digit;
        }

        return true;
    }
}
