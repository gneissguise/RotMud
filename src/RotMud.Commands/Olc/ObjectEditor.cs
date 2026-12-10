// Ported from RoT 1.4 (rot14-src/src/olc_act.c and rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>
/// The object editor's commands, the <c>oedit_table</c> rows of <c>olc_act.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The record is the session's target vnum, the <c>EDIT_OBJ</c> macro, so a builder can keep
/// editing one object while walking around, the same way <c>medit</c> works.
/// </para>
/// <para>
/// The five <c>v0</c> to <c>v4</c> rows speak each item type's own vocabulary through
/// <see cref="ObjectValues"/>: a light's hours, a wand's charges and spell, a weapon's class and
/// dice and damage type, a container's capacity and key, a liquid's name, and so on. A row the
/// type does not use answers its help entry, and the record dump ends with the same worded block
/// a set prints afterwards.
/// </para>
/// </remarks>
public static partial class ObjectEditor
{
    /// <summary>Width of a vnum column in the record dump, the source's <c>%5d</c>.</summary>
    private const int VnumColumn = 5;

    /// <summary>Width of the affect number column, the source's <c>%4d</c>.</summary>
    private const int AffectColumn = 4;

    /// <summary>Width of the affect modifier column, the source's <c>%-8d</c>.</summary>
    private const int ModifierColumn = 8;

    /// <summary>The prototype the session is editing, the <c>EDIT_OBJ</c> macro.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <returns>The prototype, or null when the target is gone.</returns>
    private static ObjectData? Editing(in CommandContext context, OlcSession session) =>
        session.State == OlcState.Object
            ? context.World.GetObjectPrototype(session.TargetVnum)
            : null;

    /// <summary>Upper-cases the first character of a string, the <c>capitalize</c> port.</summary>
    /// <param name="word">Text to capitalise.</param>
    /// <returns>The text with its first character upper-cased.</returns>
    private static string Capitalise(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1));

    /// <summary>Lower-cases the first character of a string, the <c>LOWER</c> macro.</summary>
    /// <param name="word">Text to lower.</param>
    /// <returns>The text with its first character lower-cased.</returns>
    private static string Lower(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToLowerInvariant(word[0]).ToString(), word.AsSpan(1));

    /// <summary>Right-aligns a number to a column, the source's <c>%5d</c>.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string Pad(int value, int width)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
    }

    /// <summary>Left-aligns text to a column, the source's <c>%-8d</c>.</summary>
    /// <param name="text">Text to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded text.</returns>
    private static string PadRight(string text, int width) =>
        text.Length >= width ? text : text + new string(' ', width - text.Length);

    /// <summary>Parses a whole argument as a number, the <c>is_number</c> plus <c>atoi</c> pair.</summary>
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
