// Ported from RoT 1.4 (rot14-src/src/olc.c, rot14-src/src/olc_act.c, and rot14-src/src/comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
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
/// <c>done</c> before it reaches the table at all. The room table is complete here; the field
/// and string editors behind the rest need the area writer and the record printers that
/// 4.8 and 4.9 own, so those editors still answer the shared rows only. <c>commands</c> lists
/// whatever is registered, so a builder is never told about a word that does nothing.
/// </remarks>
public static class OlcCommandTable
{
    private static readonly OlcCommandRow[] Shared =
    [
        new("commands", ModalInterpreters.ShowCommands),
        new("?", ModalInterpreters.ShowHelp),
        new("version", ModalInterpreters.ShowVersion),
    ];

    private static readonly OlcCommandRow[] Room =
    [
        new("commands", ModalInterpreters.ShowCommands),
        new("create", RoomEditor.Create),
        new("desc", RoomEditor.Description),
        new("ed", RoomEditor.Edit),
        new("format", RoomEditor.Format),
        new("name", RoomEditor.Name),
        new("show", RoomEditor.Show),
        new("heal", RoomEditor.Heal),
        new("mana", RoomEditor.Mana),
        new("clan", RoomEditor.Clan),
        new("north", North),
        new("south", South),
        new("east", East),
        new("west", West),
        new("up", Up),
        new("down", Down),
        new("mreset", RoomEditor.ResetMobile),
        new("oreset", RoomEditor.ResetObject),
        new("mlist", RoomEditor.ListMobiles),
        new("rlist", RoomEditor.ListRooms),
        new("olist", RoomEditor.ListObjects),
        new("mshow", MobileEditor.Inspect),
        new("oshow", ObjectEditor.Inspect),
        new("owner", RoomEditor.Owner),
        new("?", ModalInterpreters.ShowHelp),
        new("version", ModalInterpreters.ShowVersion),
    ];

    private static readonly OlcCommandRow[] Mobile =
    [
        new("alignment", MobileEditor.Alignment),
        new("addmprog", MobileEditor.AddMobProg),
        new("commands", ModalInterpreters.ShowCommands),
        new("create", MobileEditor.Create),
        new("delmprog", MobileEditor.DeleteMobProg),
        new("desc", MobileEditor.Description),
        new("level", MobileEditor.Level),
        new("long", MobileEditor.Long),
        new("name", MobileEditor.Name),
        new("shop", MobileEditor.Shop),
        new("short", MobileEditor.Short),
        new("show", MobileEditor.Show),
        new("spec", MobileEditor.Spec),
        new("sex", MobileEditor.Sex),
        new("act", MobileEditor.Act),
        new("affect", MobileEditor.Affect),
        new("armor", MobileEditor.ArmorClass),
        new("form", MobileEditor.Form),
        new("part", MobileEditor.Part),
        new("imm", MobileEditor.Immunity),
        new("res", MobileEditor.Resistance),
        new("vuln", MobileEditor.Vulnerability),
        new("material", MobileEditor.Material),
        new("off", MobileEditor.Offense),
        new("size", MobileEditor.Size),
        new("hitdice", MobileEditor.HitDice),
        new("manadice", MobileEditor.ManaDice),
        new("damdice", MobileEditor.DamageDice),
        new("race", MobileEditor.Race),
        new("position", MobileEditor.Position),
        new("wealth", MobileEditor.Wealth),
        new("hitroll", MobileEditor.HitRoll),
        new("damtype", MobileEditor.DamageType),
        new("group", MobileEditor.Group),
        new("?", ModalInterpreters.ShowHelp),
        new("version", ModalInterpreters.ShowVersion),
    ];

    private static readonly OlcCommandRow[] Object =
    [
        new("addaffect", ObjectEditor.AddAffect),
        new("addapply", ObjectEditor.AddApply),
        new("commands", ModalInterpreters.ShowCommands),
        new("cost", ObjectEditor.Cost),
        new("create", ObjectEditor.Create),
        new("delaffect", ObjectEditor.DeleteAffect),
        new("ed", ObjectEditor.Edit),
        new("long", ObjectEditor.Long),
        new("name", ObjectEditor.Name),
        new("short", ObjectEditor.Short),
        new("show", ObjectEditor.Show),
        new("v0", Value0),
        new("v1", Value1),
        new("v2", Value2),
        new("v3", Value3),
        new("v4", Value4),
        new("weight", ObjectEditor.Weight),
        new("extra", ObjectEditor.ExtraFlags),
        new("wear", ObjectEditor.WearFlags),
        new("type", ObjectEditor.Type),
        new("material", ObjectEditor.Material),
        new("level", ObjectEditor.Level),
        new("condition", ObjectEditor.Condition),
        new("?", ModalInterpreters.ShowHelp),
        new("version", ModalInterpreters.ShowVersion),
    ];

    private static readonly OlcCommandRow[] Area =
    [
        new("age", AreaEditor.Age),
        new("builder", AreaEditor.Builder),
        new("commands", ModalInterpreters.ShowCommands),
        new("create", AreaEditor.Create),
        new("filename", AreaEditor.File),
        new("name", AreaEditor.Name),
        new("reset", AreaEditor.Reset),
        new("security", AreaEditor.Security),
        new("show", AreaEditor.Show),
        new("vnum", AreaEditor.Vnum),
        new("lvnum", AreaEditor.LowerVnum),
        new("uvnum", AreaEditor.UpperVnum),
        new("credits", AreaEditor.Credits),
        new("?", ModalInterpreters.ShowHelp),
        new("version", ModalInterpreters.ShowVersion),
    ];

    private static readonly OlcCommandRow[] MpCode =
    [
        new("commands", ModalInterpreters.ShowCommands),
        new("create", MpEditor.Create),
        new("code", MpEditor.Code),
        new("show", MpEditor.Show),
        new("?", ModalInterpreters.ShowHelp),
    ];

    /// <summary>The rows an editor answers, in table order.</summary>
    /// <param name="state">Editor that is open.</param>
    /// <returns>Its command table.</returns>
    /// <remarks>
    /// Row order is the source's, because the interpreter takes the first prefix match:
    /// <c>n</c> reaches <c>name</c> before <c>north</c> just as it does in <c>redit_table</c>.
    /// The shared rows appear where the source puts them in each table, which is why
    /// <c>commands</c> is first here and the other two are last.
    /// </remarks>
    public static ReadOnlySpan<OlcCommandRow> For(OlcState state) => state switch
    {
        OlcState.None => ReadOnlySpan<OlcCommandRow>.Empty,
        OlcState.Room => Room,
        OlcState.Mobile => Mobile,
        OlcState.Object => Object,
        OlcState.Area => Area,
        OlcState.MpCode => MpCode,
        _ => Shared,
    };

    /// <summary>
    /// Runs the work an editor body does before it reaches its command table, the top of
    /// <c>redit</c>.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="command">First word of the line.</param>
    /// <param name="argument">Text after the first word.</param>
    /// <returns>Whether the line was handled here.</returns>
    /// <remarks>
    /// <c>redit</c> prints the record on an empty line and toggles a room flag or sets a
    /// sector type from a bare word before it consults <c>redit_table</c>, so those three
    /// cases have to run ahead of the table or a builder could never type <c>dark</c>.
    /// <c>medit</c>, <c>oedit</c>, and <c>aedit</c> have only the empty line: every other word they
    /// answer is a table row, and the flag vectors they toggle are rows too, so there is nothing
    /// else to intercept.
    /// </remarks>
    public static bool TryBeforeTable(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> command,
        ReadOnlySpan<char> argument)
    {
        // Four editors have no pre-table flag words: their whole dispatcher is the empty-line
        // dump, then the table. Only redit intercepts a bare word, and only to toggle a flag.
        if (session.State is OlcState.Mobile or OlcState.Object or OlcState.Area or OlcState.MpCode)
        {
            if (!command.IsEmpty)
            {
                return false;
            }

            if (session.State == OlcState.Mobile)
            {
                MobileEditor.Show(context, session, argument);
            }
            else if (session.State == OlcState.Object)
            {
                ObjectEditor.Show(context, session, argument);
            }
            else if (session.State == OlcState.Area)
            {
                AreaEditor.Show(context, session, argument);
            }
            else
            {
                MpEditor.Show(context, session, argument);
            }

            return true;
        }

        if (session.State != OlcState.Room)
        {
            return false;
        }

        if (context.Character.InRoom is not Room live)
        {
            return false;
        }

        if (command.IsEmpty)
        {
            RoomEditor.Show(context, session, argument);
            return true;
        }

        if (FlagTables.TryGetBit(FlagTable.Room, command, out ulong roomBit))
        {
            live.Prototype.Flags ^= (RoomFlags)roomBit;
            MarkChanged(live);
            SendToCharacter.WriteLine(context, "Room flag toggled.");
            return true;
        }

        if (FlagTables.TryGetBit(FlagTable.Sector, command, out ulong sector))
        {
            live.Prototype.SectorType = (int)sector;
            MarkChanged(live);
            SendToCharacter.WriteLine(context, "Sector type set.");
            return true;
        }

        return false;
    }

    /// <summary>Marks the room's area dirty, the source's <c>AREA_CHANGED</c>.</summary>
    /// <param name="room">Room that changed.</param>
    private static void MarkChanged(Room room)
    {
        if (room.Area is Area area)
        {
            area.Changed = true;
        }
    }

    private static bool Value0(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        ObjectEditor.Value(context, session, argument, 0);

    private static bool Value1(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        ObjectEditor.Value(context, session, argument, 1);

    private static bool Value2(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        ObjectEditor.Value(context, session, argument, 2);

    private static bool Value3(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        ObjectEditor.Value(context, session, argument, 3);

    private static bool Value4(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        ObjectEditor.Value(context, session, argument, 4);

    private static bool North(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        RoomEditor.ChangeExit(context, session, argument, Directions.North);

    private static bool South(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        RoomEditor.ChangeExit(context, session, argument, Directions.South);

    private static bool East(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        RoomEditor.ChangeExit(context, session, argument, Directions.East);

    private static bool West(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        RoomEditor.ChangeExit(context, session, argument, Directions.West);

    private static bool Up(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        RoomEditor.ChangeExit(context, session, argument, Directions.Up);

    private static bool Down(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        RoomEditor.ChangeExit(context, session, argument, Directions.Down);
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
/// belongs to an editor that can print a record. The room editor has one, so
/// <see cref="OlcCommandTable.TryBeforeTable"/> shows the room on an empty line; the other
/// editors fall through and do nothing, which is what an empty line does outside an editor too.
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

        if (OlcCommandTable.TryBeforeTable(context, session, command, argument))
        {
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
                if (row.Handler(context, session, argument))
                {
                    area.Changed = true;
                }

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
            text.Append(' ').Append(row.Proof.ToString(CultureInfo.InvariantCulture).PadLeft(5));
            text.Append(' ').Append(row.Full.ToString(CultureInfo.InvariantCulture).PadLeft(4));
            text.Append(' ').Append(row.Thirst.ToString(CultureInfo.InvariantCulture).PadLeft(6));
            text.Append(' ').Append(row.Food.ToString(CultureInfo.InvariantCulture).PadLeft(4));
            text.Append(' ').Append(row.SipSize.ToString(CultureInfo.InvariantCulture).PadLeft(5));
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
    /// <remarks>
    /// Three lines of the original credit block are Spanish, from the ROM OLC port it came from.
    /// They are translated here, because every line a player reads is English; the names,
    /// addresses, dates, and version numbers are untouched, so the attribution still reads as its
    /// authors wrote it.
    /// </remarks>
    private const string VersionBanner =
        "ILAB Online Creation [Beta 1.0, ROM 2.3 modified]\n\r"
        + "     Port a ROM 2.4 v1.00\n\r\n\r"
        + "     By Jason(jdinkel@mines.colorado.edu)\n\r"
        + "     Modified for use with ROM 2.3\n\r"
        + "     By Hans Birkeland (hansbi@ifi.uio.no)\n\r"
        + "     Modified for use with ROM 2.4b4a\n\r"
        + "     By Birdie (itoledo@ramses.centic.utem.cl)\n\r\n\r"
        + "     (Apr. 7, 1995 - ROM mod, Apr 16, 1995)\n\r"
        + "     (Port a ROM 2.4 - Nov 2, 1996)\n\r"
        + "     Current version : 1.5a - Mar 9, 1997\n\r\n\r"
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
