// Ported from RoT 1.4 (ROT1_4Src/src/olc.c, ROT1_4Src/src/olc_act.c, and ROT1_4Src/src/comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>What happened to a line that reached the modal interpreter.</summary>
public enum OlcOutcome
{
    /// <summary>No editor is open, so the line belongs to the game interpreter.</summary>
    NotEditing,

    /// <summary>The editor took the line.</summary>
    Consumed,

    /// <summary>
    /// An editor is open but no command matched, so the line falls through to the game
    /// interpreter exactly as the source's <c>interpret(ch, arg)</c> call does.
    /// </summary>
    FallThrough,
}

/// <summary>Handles one editor command line.</summary>
/// <param name="context">Command context.</param>
/// <param name="session">Descriptor's editor state.</param>
/// <param name="argument">Text after the command word.</param>
/// <returns>Whether the edit changed the record, the source's <c>AREA_CHANGED</c> flag.</returns>
public delegate bool OlcCommandHandler(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument);

/// <summary>One row of an editor's command table, the source's <c>struct olc_cmd_type</c>.</summary>
/// <param name="Name">Word a builder types, matched by prefix.</param>
/// <param name="Handler">Handler for the row.</param>
public readonly record struct OlcCommandRow(string Name, OlcCommandHandler Handler);

/// <summary>
/// The per-editor command tables, the <c>aedit_table</c>, <c>redit_table</c>,
/// <c>oedit_table</c>, <c>medit_table</c>, and <c>mpedit_table</c> of <c>olc.c</c>.
/// </summary>
/// <remarks>
/// The source gives every editor the same three shared rows, and its interpreter compares
/// <c>done</c> before it reaches the table at all. Those are the rows this milestone can
/// serve, because the field and string editors behind the rest need the area writer the
/// editor milestones own: 4.7 to 4.9 and 5.7 add their own rows here, and <c>commands</c>
/// lists whatever is registered, so a builder is never told about a word that does nothing.
/// </remarks>
public static class OlcCommandTable
{
    private static readonly OlcCommandRow[] Shared =
    [
        new("commands", ModalInterpreters.ShowCommands),
        new("?", ModalInterpreters.ShowHelp),
        new("version", ModalInterpreters.ShowVersion),
    ];

    /// <summary>The rows an editor answers, in table order.</summary>
    /// <param name="state">Editor that is open.</param>
    /// <returns>Its command table.</returns>
    public static ReadOnlySpan<OlcCommandRow> For(OlcState state) =>
        state == OlcState.None ? ReadOnlySpan<OlcCommandRow>.Empty : Shared;
}

/// <summary>
/// The modal command interpreter: <c>run_olc_editor</c> and the five editor bodies of
/// <c>olc.c</c>, plus the <c>commands</c>, <c>?</c>, and <c>version</c> rows the source
/// shares between them.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The order is the one <c>read_from_buffer</c> applies: a waiting page, then a string
/// capture, then this, then the game interpreter. A line this consumes never reaches a game
/// command, which is what makes <c>1</c>, <c>name</c>, and <c>done</c> mean something else
/// inside an editor. A line it does not recognise is handed to the game interpreter, because
/// every editor body in the source ends with <c>interpret(ch, arg)</c>.
/// </para>
/// <para>
/// One difference from the source is deliberate: the record dump an empty line prints
/// (<c>redit_show</c> and its siblings) belongs to the editors that can print a record, so an
/// empty line falls through here and does nothing, which is what an empty line does outside
/// an editor too.
/// </para>
/// </remarks>
public static class ModalInterpreters
{
    /// <summary>Runs one line through the open editor, the <c>run_olc_editor</c> port.</summary>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="context">Command context.</param>
    /// <param name="line">Line as typed, before any interpreter rewrite.</param>
    /// <returns>Whether the line was consumed, ignored, or fell through.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public static OlcOutcome Run(OlcSession session, in CommandContext context, ReadOnlySpan<char> line)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (!session.IsEditing)
        {
            return OlcOutcome.NotEditing;
        }

        Area? area = AreaOf(session, context);

        if (area is null || !OlcEditors.IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, OlcNames.InsufficientSecurity(session.State));
            session.Close();
            return OlcOutcome.Consumed;
        }

        ReadOnlySpan<char> text = SmashTilde(line);
        ReadOnlySpan<char> argument = text;
        ReadOnlySpan<char> command = ArgumentReader.Word(text, out argument);

        if (command.Equals("done", StringComparison.OrdinalIgnoreCase))
        {
            session.Close();
            return OlcOutcome.Consumed;
        }

        if (command.IsEmpty)
        {
            return OlcOutcome.FallThrough;
        }

        foreach (OlcCommandRow row in OlcCommandTable.For(session.State))
        {
            if (command.StartsWith(row.Name, StringComparison.OrdinalIgnoreCase))
            {
                row.Handler(context, session, argument);
                return OlcOutcome.Consumed;
            }
        }

        return OlcOutcome.FallThrough;
    }

    /// <summary>Lists the words the open editor answers, the <c>show_commands</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool ShowCommands(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        StringBuilder text = new();
        int column = 0;

        foreach (OlcCommandRow row in OlcCommandTable.For(session.State))
        {
            Cell(text, row.Name, 15, 15, ref column, 5);
        }

        SendToCharacter.Write(context, Finish(text, column, 5));
        return false;
    }

    /// <summary>Prints the OLC banner, the <c>show_version</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    /// <remarks>
    /// The text is the source's own, kept verbatim because its authors ask for it to stay:
    /// it names every coder whose work the editors are built on.
    /// </remarks>
    public static bool ShowVersion(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        SendToCharacter.Write(context, VersionBanner);
        return false;
    }

    /// <summary>Lists the values a word can take, the <c>show_help</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Table word, and for <c>spells</c> a target filter.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool ShowHelp(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> rest = OlcText.FirstArgument(argument, out ReadOnlySpan<char> word);
        OlcText.FirstArgument(rest, out ReadOnlySpan<char> filter);

        if (!word.IsEmpty)
        {
            foreach (HelpRow row in HelpRows)
            {
                if (word[0] != row.Command[0]
                    || !row.Command.AsSpan().StartsWith(word, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ListRow(context, row, filter);
                return false;
            }
        }

        ShowHelpSyntax(context);
        return false;
    }

    /// <summary>Prints the syntax block and the table of words, the restart of <c>show_help</c>.</summary>
    /// <param name="context">Command context.</param>
    private static void ShowHelpSyntax(in CommandContext context)
    {
        StringBuilder text = new();
        text.Append("Syntax:  ? [command]\n\r\n\r");
        text.Append("[command]  [description]\n\r");

        foreach (HelpRow row in HelpRows)
        {
            AppendCell(text, Capitalise(row.Command), 10, 10);
            text.Append(" -").Append(row.Description).Append('\n').Append('\r');
        }

        SendToCharacter.Write(context, text.ToString());
    }

    /// <summary>Prints whatever one help row stands for.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="row">Row the builder named.</param>
    /// <param name="filter">Target word for the <c>spells</c> row.</param>
    private static void ListRow(in CommandContext context, HelpRow row, ReadOnlySpan<char> filter)
    {
        switch (row.Listing)
        {
            case OlcListing.Specials:
                SendToCharacter.Write(context, "Preceed special functions with 'spec_'\n\r\n\r");
                SendToCharacter.Write(context, SpecNames());
                return;

            case OlcListing.Liquids:
                SendToCharacter.Write(context, LiquidList());
                return;

            case OlcListing.Weapons:
                SendToCharacter.Write(context, WeaponList());
                return;

            case OlcListing.Spells:
                SpellList(context, filter);
                return;

            case OlcListing.Unavailable:
                ShowHelpSyntax(context);
                return;

            default:
                SendToCharacter.Write(context, FlagNames(row.Flags));
                return;
        }
    }

    /// <summary>Prints the spell names a target filter selects, the <c>show_skill_cmds</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="filter">Target word, or empty for the syntax line.</param>
    private static void SpellList(in CommandContext context, ReadOnlySpan<char> filter)
    {
        if (filter.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  ? spells [ignore/attack/defend/self/object/all]");
            return;
        }

        int target;

        if (filter.StartsWith("all", StringComparison.OrdinalIgnoreCase))
        {
            target = -1;
        }
        else if (filter.StartsWith("ignore", StringComparison.OrdinalIgnoreCase))
        {
            target = SpellTargets.Ignore;
        }
        else if (filter.StartsWith("attack", StringComparison.OrdinalIgnoreCase))
        {
            target = SpellTargets.CharOffensive;
        }
        else if (filter.StartsWith("defend", StringComparison.OrdinalIgnoreCase))
        {
            target = SpellTargets.CharDefensive;
        }
        else if (filter.StartsWith("self", StringComparison.OrdinalIgnoreCase))
        {
            target = SpellTargets.CharSelf;
        }
        else if (filter.StartsWith("object", StringComparison.OrdinalIgnoreCase))
        {
            target = SpellTargets.ObjectInventory;
        }
        else
        {
            SendToCharacter.WriteLine(context, "Syntax:  ? spell [ignore/attack/defend/self/object/all]");
            return;
        }

        StringBuilder names = new();
        int column = 0;

        for (int slot = 0; slot < SkillTable.Count; slot++)
        {
            ReadOnlySpan<char> name = SkillTable.NameOf(slot);

            if (!SkillTable.IsSpell(slot) || name.SequenceEqual("reserved"))
            {
                continue;
            }

            if (target == -1 || SkillTable.TargetOf(slot) == target)
            {
                Cell(names, name, 19, 18, ref column, 4);
            }
        }

        SendToCharacter.Write(context, Finish(names, column, 4));
    }

    /// <summary>Formats the <c>spec_table</c> names without their prefix, the <c>show_spec_cmds</c> port.</summary>
    /// <returns>The four-column listing.</returns>
    private static string SpecNames()
    {
        StringBuilder names = new();
        int column = 0;

        foreach (string name in SpecFuns.All)
        {
            Cell(names, name.AsSpan(5), 19, 18, ref column, 4);
        }

        return Finish(names, column, 4);
    }

    /// <summary>Formats the liquid table, the <c>show_liqlist</c> port.</summary>
    /// <returns>The table, with its header repeated every twenty-one rows.</returns>
    private static string LiquidList()
    {
        StringBuilder text = new();

        for (int liquid = 0; liquid < Liquids.Count; liquid++)
        {
            if (liquid % 21 == 0)
            {
                text.Append("Name                 Color          Proof Full Thirst Food Ssize\n\r");
            }

            LiquidData row = Liquids.Get(liquid);
            AppendCell(text, row.Name, 20, int.MaxValue);
            text.Append(' ');
            AppendCell(text, row.Colour, 14, int.MaxValue);
            text.Append(' ').Append(row.Proof.ToString().PadLeft(5));
            text.Append(' ').Append(row.Full.ToString().PadLeft(4));
            text.Append(' ').Append(row.Thirst.ToString().PadLeft(6));
            text.Append(' ').Append(row.Food.ToString().PadLeft(4));
            text.Append(' ').Append(row.SipSize.ToString().PadLeft(5));
            text.Append('\n').Append('\r');
        }

        return text.ToString();
    }

    /// <summary>Formats the attack table, the <c>show_damlist</c> port.</summary>
    /// <returns>The table, with its header repeated every twenty-one rows.</returns>
    private static string WeaponList()
    {
        StringBuilder text = new();

        for (int attack = 0; attack < AttackTable.Rows; attack++)
        {
            ReadOnlySpan<char> name = AttackTable.NameOf(attack);

            if (name.IsEmpty)
            {
                break;
            }

            if (attack % 21 == 0)
            {
                text.Append("Name                 Noun\n\r");
            }

            AppendCell(text, name, 20, int.MaxValue);
            text.Append(' ');
            AppendCell(text, AttackTable.NounOf(attack), 20, int.MaxValue);
            text.Append('\n').Append('\r');
        }

        return text.ToString();
    }

    /// <summary>Formats the settable names of one flag table, the <c>show_flag_cmds</c> port.</summary>
    /// <param name="table">Flag table to list.</param>
    /// <returns>The four-column listing.</returns>
    private static string FlagNames(FlagTable table)
    {
        StringBuilder names = new();
        int column = 0;

        foreach (FlagEntry entry in FlagTables.EntriesOf(table))
        {
            if (entry.Settable)
            {
                Cell(names, entry.Name, 19, 18, ref column, 4);
            }
        }

        return Finish(names, column, 4);
    }

    /// <summary>Appends one cell and breaks the row when it is full.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="name">Cell text.</param>
    /// <param name="width">Cell width.</param>
    /// <param name="maximum">Characters kept from <paramref name="name"/>.</param>
    /// <param name="column">Cells written so far, advanced by this call.</param>
    /// <param name="perRow">Cells per row.</param>
    private static void Cell(
        StringBuilder text,
        ReadOnlySpan<char> name,
        int width,
        int maximum,
        ref int column,
        int perRow)
    {
        AppendCell(text, name, width, maximum);

        if (++column % perRow == 0)
        {
            text.Append('\n').Append('\r');
        }
    }

    /// <summary>Closes the last row of a listing, the trailing <c>if (col % 4)</c> break.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="column">Cells written.</param>
    /// <param name="perRow">Cells per row.</param>
    /// <returns>The listing.</returns>
    private static string Finish(StringBuilder text, int column, int perRow)
    {
        if (column % perRow != 0)
        {
            text.Append('\n').Append('\r');
        }

        return text.ToString();
    }

    /// <summary>Appends one padded cell, the source's <c>%-width.maxs</c>.</summary>
    /// <param name="text">Builder to append to.</param>
    /// <param name="name">Cell text.</param>
    /// <param name="width">Minimum width; the cell is padded to it.</param>
    /// <param name="maximum">Characters kept from <paramref name="name"/>.</param>
    private static void AppendCell(StringBuilder text, ReadOnlySpan<char> name, int width, int maximum)
    {
        ReadOnlySpan<char> kept = name.Length > maximum ? name[..maximum] : name;
        text.Append(kept);

        if (kept.Length < width)
        {
            text.Append(' ', width - kept.Length);
        }
    }

    /// <summary>Upper-cases the first letter of a word, the <c>capitalize</c> port.</summary>
    /// <param name="word">Word to capitalise.</param>
    /// <returns>The word with its first letter upper-cased.</returns>
    private static string Capitalise(string word)
    {
        if (word.Length == 0)
        {
            return word;
        }

        return string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1));
    }

    /// <summary>Finds the area an open editor belongs to, the <c>EDIT_*</c> macros.</summary>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="context">Command context.</param>
    /// <returns>The owning area, or null when the record has gone.</returns>
    private static Area? AreaOf(OlcSession session, in CommandContext context) => session.State switch
    {
        OlcState.Area => OlcEditors.FindAreaByVnum(context.World, session.TargetVnum),
        OlcState.Room => context.Character.InRoom?.Area,
        OlcState.None => null,
        _ => context.World.GetAreaForVnum(session.TargetVnum),
    };

    /// <summary>Replaces a tilde with a hyphen, the <c>smash_tilde</c> at the head of every editor.</summary>
    /// <param name="line">Line to clean.</param>
    /// <returns>The line, unchanged when it carries no tilde.</returns>
    private static ReadOnlySpan<char> SmashTilde(ReadOnlySpan<char> line)
    {
        if (line.IndexOf('~') < 0)
        {
            return line;
        }

        char[] buffer = line.ToArray();

        for (int index = 0; index < buffer.Length; index++)
        {
            if (buffer[index] == '~')
            {
                buffer[index] = '-';
            }
        }

        return buffer;
    }

    /// <summary>The source's <c>show_version</c> text, which its authors ask callers to keep.</summary>
    private const string VersionBanner =
        "ILAB Online Creation [Beta 1.0, ROM 2.3 modified]\n\r"
        + "     Port a ROM 2.4 v1.00\n\r\n\r"
        + "     By Jason(jdinkel@mines.colorado.edu)\n\r"
        + "     Modified for use with ROM 2.3\n\r"
        + "     By Hans Birkeland (hansbi@ifi.uio.no)\n\r"
        + "     Modificado para uso en ROM 2.4b4a\n\r"
        + "     Por Birdie (itoledo@ramses.centic.utem.cl)\n\r\n\r"
        + "     (Apr. 7, 1995 - ROM mod, Apr 16, 1995)\n\r"
        + "     (Port a ROM 2.4 - Nov 2, 1996)\n\r"
        + "     Version actual : 1.5a - Mar 9, 1997\n\r\n\r"
        + "     Original by Surreality(cxw197@psu.edu) and Locke(locke@lm.com)\n\r";

    /// <summary>Which of the source's listing shapes a help row uses.</summary>
    private enum OlcListing
    {
        /// <summary>A <c>flag_type</c> table, printed as settable names.</summary>
        Flags,

        /// <summary><c>spec_table</c>.</summary>
        Specials,

        /// <summary><c>liq_table</c>.</summary>
        Liquids,

        /// <summary><c>attack_table</c>.</summary>
        Weapons,

        /// <summary><c>skill_table</c>, filtered by target.</summary>
        Spells,

        /// <summary>A table the source declares and never defines.</summary>
        Unavailable,
    }

    /// <summary>One row of the source's <c>help_table</c>, in its order.</summary>
    /// <param name="Command">Word a builder types after <c>?</c>.</param>
    /// <param name="Description">Right-hand column of the syntax listing.</param>
    /// <param name="Flags">Flag table the row lists, or a placeholder for the other shapes.</param>
    /// <param name="Listing">Which printer the row uses.</param>
    private readonly record struct HelpRow(
        string Command,
        string Description,
        FlagTable Flags,
        OlcListing Listing);

    /// <summary>The source's <c>help_table</c> (<c>olc_act.c:69</c>), in its order.</summary>
    /// <remarks>
    /// <c>apptype</c> names <c>apply_types</c>, which <c>tables.h</c> declares and nothing in
    /// the tree defines, so the row is kept for the listing and answers the syntax restart
    /// when a builder asks for it.
    /// </remarks>
    private static readonly HelpRow[] HelpRows =
    [
        new("area", "Area attributes.", FlagTable.Area, OlcListing.Flags),
        new("room", "Room attributes.", FlagTable.Room, OlcListing.Flags),
        new("sector", "Sector types, terrain.", FlagTable.Sector, OlcListing.Flags),
        new("exit", "Exit types.", FlagTable.Exit, OlcListing.Flags),
        new("type", "Types of objects.", FlagTable.ItemType, OlcListing.Flags),
        new("extra", "Object attributes.", FlagTable.RoomExtra, OlcListing.Flags),
        new("wear", "Where to wear object.", FlagTable.RoomWear, OlcListing.Flags),
        new("spec", "Available special programs.", FlagTable.Act, OlcListing.Specials),
        new("sex", "Sexes.", FlagTable.Sex, OlcListing.Flags),
        new("act", "Mobile attributes.", FlagTable.Act, OlcListing.Flags),
        new("affect", "Mobile affects.", FlagTable.Affect, OlcListing.Flags),
        new("shield", "Mobile shields.", FlagTable.Shield, OlcListing.Flags),
        new("wear-loc", "Where mobile wears object.", FlagTable.WearLocation, OlcListing.Flags),
        new("spells", "Names of current spells.", FlagTable.Act, OlcListing.Spells),
        new("container", "Container status.", FlagTable.Container, OlcListing.Flags),
        new("armor", "Ac for different attacks.", FlagTable.ArmorClass, OlcListing.Flags),
        new("apply", "Apply flags", FlagTable.Apply, OlcListing.Flags),
        new("form", "Mobile body form.", FlagTable.Form, OlcListing.Flags),
        new("part", "Mobile body parts.", FlagTable.Part, OlcListing.Flags),
        new("imm", "Mobile immunity.", FlagTable.Immunity, OlcListing.Flags),
        new("res", "Mobile resistance.", FlagTable.Resistance, OlcListing.Flags),
        new("vuln", "Mobile vulnerability.", FlagTable.Vulnerability, OlcListing.Flags),
        new("off", "Mobile offensive behaviour.", FlagTable.Offense, OlcListing.Flags),
        new("size", "Mobile size.", FlagTable.Size, OlcListing.Flags),
        new("position", "Mobile positions.", FlagTable.Position, OlcListing.Flags),
        new("wclass", "Weapon class.", FlagTable.WeaponClass, OlcListing.Flags),
        new("wtype", "Special weapon type.", FlagTable.WeaponFlag, OlcListing.Flags),
        new("portal", "Portal types.", FlagTable.Portal, OlcListing.Flags),
        new("furniture", "Furniture types.", FlagTable.Furniture, OlcListing.Flags),
        new("liquid", "Liquid types.", FlagTable.Act, OlcListing.Liquids),
        new("apptype", "Apply types.", FlagTable.Act, OlcListing.Unavailable),
        new("weapon", "Weapon types.", FlagTable.Act, OlcListing.Weapons),
        new("mprog", "MobProgram flags.", FlagTable.MobProg, OlcListing.Flags),
    ];
}
