// Ported from RoT 1.4 (rot14-src/src/olc_act.c and rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobCmds;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>
/// The mobile editor's commands, the <c>medit_table</c> rows of <c>olc_act.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The record being edited is the session's target vnum, not the room the builder stands in,
/// because <c>EDIT_MOB</c> reads <c>ch-&gt;desc-&gt;pEdit</c> where the room editor reads
/// <c>ch-&gt;in_room</c>. A builder can therefore keep editing one mobile while walking around,
/// which is what makes <c>goto</c> from inside the editor safe here and not in <c>redit</c>.
/// </para>
/// <para>
/// Two rows are not registered. <c>addmprog</c> and <c>delmprog</c> bind and unbind a
/// <c>#MOBPROGS</c> program, and binding is the data half of the MobProg engine in Phase 5;
/// the rows land with <c>mpedit</c>, which is what makes a program worth binding.
/// </para>
/// <para>
/// One source function has no row and is deliberately not ported: <c>medit_shield</c> exists in
/// <c>olc_act.c</c> and toggles <c>shielded_by</c>, but <c>medit_table</c> never names it, so a
/// builder can read the shield column in <c>show</c> and cannot edit it. <c>flag mob &lt;x&gt;
/// shd</c> is the row that does.
/// </para>
/// </remarks>
public static partial class MobileEditor
{
    /// <summary>Width of a vnum column in the record dump, the source's <c>%5d</c>.</summary>
    private const int VnumColumn = 5;

    /// <summary>
    /// Columns per row in the race list, the source's <c>race % 3</c>.
    /// </summary>
    private const int RaceColumns = 3;

    /// <summary>Width of a race cell, the source's <c>%-15s</c>.</summary>
    private const int RaceColumn = 15;

    /// <summary>Creates an empty prototype, the <c>medit_create</c> body.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Vnum to create.</param>
    /// <returns>The new prototype, or null when the vnum was refused.</returns>
    private static MobileData? CreateMobile(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument)
    {
        if (!TryNumber(argument, out int vnum) || vnum == 0)
        {
            SendToCharacter.WriteLine(context, "Syntax:  medit create [vnum]");
            return null;
        }

        if (context.World.GetAreaForVnum(vnum) is not Area area)
        {
            SendToCharacter.WriteLine(context, "MEdit:  That vnum is not assigned an area.");
            return null;
        }

        if (!OlcEditors.IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, "MEdit:  Vnum in an area you cannot build in.");
            return null;
        }

        if (context.World.GetMobilePrototype(vnum) is not null)
        {
            SendToCharacter.WriteLine(context, "MEdit:  Mobile vnum already exists.");
            return null;
        }

        MobileData prototype = new()
        {
            Vnum = vnum,
            PlayerName = "new mobile",
            ShortDescription = "a new mobile",
            LongDescription = "A new mobile stands here.\n\r",
            Description = "A new mobile.\n\r",
            Act = ActFlags.IsNpc,
        };

        if (context.World.AddMobile(area, prototype) is not MobileData created)
        {
            SendToCharacter.WriteLine(context, "MEdit:  Mobile vnum already exists.");
            return null;
        }

        session.Open(OlcState.Mobile, created.Vnum);
        SendToCharacter.WriteLine(context, "Mobile Created.");
        return created;
    }

    /// <summary>Shared body of the three flag togglers that own one vector each.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Flag words.</param>
    /// <param name="table">Flag table to read the words from.</param>
    /// <param name="message">Line printed on success.</param>
    /// <param name="name">Row word, used in both the syntax line and the hint.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool Toggle(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument,
        FlagTable table,
        string message,
        string name)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (argument.Trim().IsEmpty
            || !FlagTables.TryParse(table, argument, out ulong bits)
            || bits == 0)
        {
            SendToCharacter.WriteLine(context, $"Syntax: {name} [flags]");
            SendToCharacter.WriteLine(context, $"Type '? {name}' for a list of flags.");
            return false;
        }

        switch (table)
        {
            case FlagTable.Form:
                mobile.Form = (FormFlags)((ulong)mobile.Form ^ bits);
                break;
            case FlagTable.Part:
                mobile.Parts = (PartFlags)((ulong)mobile.Parts ^ bits);
                break;
            case FlagTable.Immunity:
                mobile.Immunity = (ImmunityFlags)((ulong)mobile.Immunity ^ bits);
                break;
            case FlagTable.Resistance:
                mobile.Resistance = (ResistanceFlags)((ulong)mobile.Resistance ^ bits);
                break;
            case FlagTable.Vulnerability:
                mobile.Vulnerability = (VulnerabilityFlags)((ulong)mobile.Vulnerability ^ bits);
                break;
            case FlagTable.Offense:
                mobile.Offense = (OffenseFlags)((ulong)mobile.Offense ^ bits);
                break;
            default:
                return false;
        }

        SendToCharacter.WriteLine(context, message);
        return true;
    }

    /// <summary>Shared body of the three dice setters.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Dice expression.</param>
    /// <param name="word">Row word, used in the syntax line.</param>
    /// <param name="message">Line printed on success.</param>
    /// <param name="store">Setter for the chosen pool.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool SetDice(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument,
        string word,
        string message,
        Action<MobileData, DiceRoll> store)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (!TryDice(argument, out DiceRoll dice))
        {
            SendToCharacter.WriteLine(context, $"Syntax:  {word} <number> d <type> + <bonus>");
            return false;
        }

        store(mobile, dice);
        SendToCharacter.WriteLine(context, message);
        return true;
    }

    /// <summary>
    /// Reads <c>&lt;number&gt; d &lt;type&gt; + &lt;bonus&gt;</c> the way the source's digit
    /// scanner does: three runs of digits with anything between them ignored.
    /// </summary>
    /// <param name="argument">Text to read.</param>
    /// <param name="dice">Parsed dice.</param>
    /// <returns>Whether three usable numbers were found.</returns>
    private static bool TryDice(ReadOnlySpan<char> argument, out DiceRoll dice)
    {
        dice = default;

        if (!TryRun(argument, out int count, out ReadOnlySpan<char> rest)
            || !TryRun(rest, out int sides, out rest)
            || !TryRun(rest, out int bonus, out _))
        {
            return false;
        }

        if (count < 1 || sides < 1 || bonus < 0)
        {
            return false;
        }

        dice = new DiceRoll(count, sides, bonus);
        return true;
    }

    /// <summary>Reads one run of digits, skipping whatever precedes it.</summary>
    /// <param name="text">Text to read.</param>
    /// <param name="value">The number found.</param>
    /// <param name="rest">Text after the run.</param>
    /// <returns>Whether a run of digits was found.</returns>
    private static bool TryRun(ReadOnlySpan<char> text, out int value, out ReadOnlySpan<char> rest)
    {
        value = 0;
        int index = 0;

        while (index < text.Length && !char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        int start = index;

        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        rest = text[index..];

        if (index == start)
        {
            return false;
        }

        return int.TryParse(text[start..index], out value);
    }

    /// <summary>The prototype the session is editing, the <c>EDIT_MOB</c> macro.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <returns>The prototype, or null when the target is gone.</returns>
    private static MobileData? Editing(in CommandContext context, OlcSession session) =>
        session.State == OlcState.Mobile
            ? context.World.GetMobilePrototype(session.TargetVnum)
            : null;

    /// <summary>Prints a sex index, the source's four-way choice.</summary>
    /// <param name="sex">Sex index.</param>
    /// <returns>The word.</returns>
    private static ReadOnlySpan<char> SexName(int sex) => sex switch
    {
        1 => "male",
        2 => "female",
        3 => "random",
        _ => "neutral",
    };

    /// <summary>Upper-cases the first character of a string, the <c>capitalize</c> port.</summary>
    /// <param name="word">Text to capitalise.</param>
    /// <returns>The text with its first character upper-cased.</returns>
    private static string Capitalise(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1));

    /// <summary>Right-aligns a number to a column, the source's <c>%5d</c>.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string Pad(int value, int width)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
    }

    /// <summary>Right-aligns a long to a column, the source's <c>%5ld</c>.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string PadLong(long value, int width)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
    }

    /// <summary>Right-aligns a number, the source's <c>%2d</c> style columns.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string PadSpace(int value, int width) => Pad(value, width);

    /// <summary>Left-aligns text to a column, the source's <c>%-3d</c> and <c>%-15s</c>.</summary>
    /// <param name="text">Text to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded text.</returns>
    private static string PadRight(string text, int width) =>
        text.Length >= width ? text : text + new string(' ', width - text.Length);

    /// <summary>Right-aligns text to a column, the source's <c>%7s</c>.</summary>
    /// <param name="text">Text to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded text.</returns>
    private static string PadLeft(ReadOnlySpan<char> text, int width) =>
        text.Length >= width ? text.ToString() : new string(' ', width - text.Length) + text.ToString();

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
