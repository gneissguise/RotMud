using System.Globalization;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The small text helpers the verbs share when they build a line by hand.
/// </summary>
/// <remarks>
/// <para>
/// Several ports, <c>score</c>, <c>who</c>, <c>practice</c>, <c>train</c>, <c>skills</c>,
/// and <c>inventory</c>, assemble output with ordinary string concatenation because they
/// run once per typed command and readable source matters more there than saving an
/// allocation. They all need the same two things: invariant number formatting, so a
/// server on a comma-decimal locale prints what the C source prints, and the
/// <c>%-18s</c> and <c>%3d</c> column padding the skill listings use.
/// </para>
/// <para>
/// Nothing here writes to a character. Output still goes through
/// <see cref="SendToCharacter"/> and <see cref="Act"/> so no line can bypass the
/// recipient's colour handling.
/// </para>
/// </remarks>
public static class VerbText
{
    /// <summary>Formats an integer on the invariant culture.</summary>
    /// <param name="value">Value to format.</param>
    /// <returns>The decimal digits, with no padding.</returns>
    public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Formats a long on the invariant culture.</summary>
    /// <param name="value">Value to format.</param>
    /// <returns>The decimal digits, with no padding.</returns>
    public static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Left-aligns a name in a fixed column, the <c>%-18s</c> form.</summary>
    /// <param name="text">Text to pad.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The text, padded with spaces when it is shorter than the column.</returns>
    public static string Pad(ReadOnlySpan<char> text, int width)
    {
        string value = text.ToString();
        return value.Length >= width ? value : value.PadRight(width, ' ');
    }

    /// <summary>Right-aligns a number in a fixed column, the <c>%3d</c> form.</summary>
    /// <param name="value">Number to pad.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The digits, padded with spaces when narrower than the column.</returns>
    public static string PadNumber(int value, int width) =>
        Number(value).PadLeft(width, ' ');

    /// <summary>Upper-cases the first letter of a word, the <c>capitalize</c> port.</summary>
    /// <param name="text">Text to capitalise.</param>
    /// <returns>The text with its first character upper-cased, or empty for empty input.</returns>
    public static string Capitalise(ReadOnlySpan<char> text) =>
        text.IsEmpty ? "" : string.Concat(char.ToUpperInvariant(text[0]).ToString(), text[1..]);
}
