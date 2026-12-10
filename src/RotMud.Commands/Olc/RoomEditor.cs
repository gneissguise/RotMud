// Ported from RoT 1.4 (rot14-src/src/olc_act.c and rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>
/// The room editor's commands, the <c>redit_table</c> rows of <c>olc_act.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The room being edited is always the one the builder stands in, because <c>EDIT_ROOM</c>
/// reads <c>ch-&gt;in_room</c> and ignores <c>pEdit</c>. That is why <c>goto</c> from inside
/// the editor changes the room being edited, and why every handler here starts from
/// <see cref="CommandContext.Character"/>'s room rather than from the session's target vnum.
/// </para>
/// <para>
/// <c>oreset</c> has the source's three branches: into the room an <c>O</c> record, into a
/// container a <c>P</c> record, and into a mobile's inventory or body a <c>G</c> or <c>E</c>
/// record with the shopkeeper stock ladder behind it. All three end with the room's
/// <c>$n has created $p!</c> line, which the two shorter branches used to omit.
/// </para>
/// </remarks>
public static partial class RoomEditor
{
    /// <summary>Width of a vnum column in the listings, the source's <c>[%5d]</c>.</summary>
    private const int VnumColumn = 5;

    /// <summary>Width of a name cell in the listings, the source's <c>%-17.16s</c>.</summary>
    private const int NameColumn = 17;

    /// <summary>Characters kept in a listing's name cell.</summary>
    private const int NameLimit = 16;

    /// <summary>Columns per row in the listings.</summary>
    private const int ListingColumns = 3;

    /// <summary>Default reset ceiling for <c>mreset</c>, the source's <c>MAX_MOB</c>.</summary>
    private const int MaxMob = 1;

    /// <summary>Returns the first keyword of a name list, the source's <c>one_argument</c>.</summary>
    /// <param name="name">Keyword list.</param>
    /// <returns>The first keyword, or an empty string.</returns>
    private static ReadOnlySpan<char> FirstWord(string name) =>
        ArgumentReader.Word(name.AsSpan(), out _);

    /// <summary>Left-aligns text to a column, the source's <c>%-5s</c>.</summary>
    /// <param name="word">Text to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded text.</returns>
    private static string PadRight(string word, int width) =>
        word.Length >= width ? word : word + new string(' ', width - word.Length);

    /// <summary>The room prototype the builder is editing, the <c>EDIT_ROOM</c> macro.</summary>
    /// <param name="context">Command context.</param>
    /// <returns>The prototype, or null when the builder is nowhere.</returns>
    private static RoomData? RoomOf(in CommandContext context) => context.Character.InRoom?.Prototype;

    /// <summary>The area the builder's room belongs to.</summary>
    /// <param name="context">Command context.</param>
    /// <returns>The area, or null when the builder is nowhere.</returns>
    private static Area? AreaOf(in CommandContext context) => context.Character.InRoom?.Area;

    /// <summary>Right-aligns a number to a column, the source's <c>%5d</c>.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string Pad(int value, int width)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
    }

    /// <summary>Upper-cases the first letter of a word, the <c>capitalize</c> port.</summary>
    /// <param name="word">Word to capitalise.</param>
    /// <returns>The word with its first letter upper-cased.</returns>
    private static string Capitalise(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1));

    /// <summary>Reads a whole argument as a number, the <c>is_number</c> plus <c>atoi</c> pair.</summary>
    /// <param name="word">Argument to read.</param>
    /// <param name="value">Parsed value.</param>
    /// <returns>Whether the argument is a number.</returns>
    private static bool TryNumber(ReadOnlySpan<char> word, out int value)
    {
        word = word.Trim();

        if (word.IsEmpty)
        {
            value = 0;
            return false;
        }

        return int.TryParse(word, out value);
    }
}
