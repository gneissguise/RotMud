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
    /// <summary>Lists the area's rooms, the <c>redit_rlist</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool ListRooms(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (AreaOf(context) is not Area area)
        {
            return false;
        }

        StringBuilder text = new();
        int column = 0;

        for (int vnum = area.MinVnum; vnum <= area.MaxVnum; vnum++)
        {
            if (context.World.GetRoom(vnum) is Room room)
            {
                Cell(text, vnum, Capitalise(room.Prototype.Name), ref column);
            }
        }

        if (column == 0)
        {
            SendToCharacter.WriteLine(context, "Room(s) not found in this area.");
            return false;
        }

        Finish(text, column);
        context.Sink.Page(context.Character, text.ToString());
        return false;
    }

    /// <summary>Lists the area's mobiles, the <c>redit_mlist</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">A name to match, or <c>all</c>.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool ListMobiles(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (AreaOf(context) is not Area area)
        {
            return false;
        }

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  mlist <all/name>");
            return false;
        }

        bool all = argument.Equals("all", StringComparison.OrdinalIgnoreCase);
        StringBuilder text = new();
        int column = 0;

        for (int vnum = area.MinVnum; vnum <= area.MaxVnum; vnum++)
        {
            if (context.World.GetMobilePrototype(vnum) is not MobileData mobile)
            {
                continue;
            }

            if (all || KeywordResolver.IsName(argument, mobile.PlayerName))
            {
                Cell(text, mobile.Vnum, Capitalise(mobile.ShortDescription), ref column);
            }
        }

        if (column == 0)
        {
            SendToCharacter.WriteLine(context, "Mobile(s) not found in this area.");
            return false;
        }

        Finish(text, column);
        context.Sink.Page(context.Character, text.ToString());
        return false;
    }

    /// <summary>Lists the area's objects, the <c>redit_olist</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">A name, an item type word, or <c>all</c>.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool ListObjects(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (AreaOf(context) is not Area area)
        {
            return false;
        }

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  olist <all/name/item_type>");
            return false;
        }

        bool all = argument.Equals("all", StringComparison.OrdinalIgnoreCase);
        bool byType = FlagTables.TryGetBit(FlagTable.ItemType, argument.Trim(), out ulong type);
        StringBuilder text = new();
        int column = 0;

        for (int vnum = area.MinVnum; vnum <= area.MaxVnum; vnum++)
        {
            if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype)
            {
                continue;
            }

            if (all
                || KeywordResolver.IsName(argument, prototype.Name)
                || (byType && (ulong)prototype.ItemType == type))
            {
                Cell(text, prototype.Vnum, Capitalise(prototype.ShortDescription), ref column);
            }
        }

        if (column == 0)
        {
            SendToCharacter.WriteLine(context, "Object(s) not found in this area.");
            return false;
        }

        Finish(text, column);
        context.Sink.Page(context.Character, text.ToString());
        return false;
    }

    /// <summary>Appends the <c>Characters:</c> line, the source's first <c>fcnt</c> block.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="live">Room being shown.</param>
    private static void AppendOccupants(StringBuilder text, Room live)
    {
        text.Append("Characters: [");
        bool found = false;

        for (Character? occupant = live.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            text.Append(FirstWord(occupant.Name)).Append(' ');
            found = true;
        }

        CloseKeywordList(text, found);
    }

    /// <summary>Appends the <c>Objects:</c> line, the source's second <c>fcnt</c> block.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="live">Room being shown.</param>
    private static void AppendContents(StringBuilder text, Room live)
    {
        text.Append("Objects:    [");
        bool found = false;

        for (GameObject? item = live.Contents; item is not null; item = item.NextContent)
        {
            text.Append(FirstWord(item.Prototype.Name)).Append(' ');
            found = true;
        }

        CloseKeywordList(text, found);
    }

    /// <summary>Appends one block per door, the source's <c>pexit</c> loop.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="live">Room being shown.</param>
    /// <remarks>
    /// A door whose live flags drifted from its reset baseline prints the extra bits in
    /// upper case, which is how the source shows a door a player has picked or forced open.
    /// </remarks>
    private static void AppendExits(StringBuilder text, Room live)
    {
        for (int door = 0; door < Directions.Count; door++)
        {
            if (live.Exits[door] is not Exit exit)
            {
                continue;
            }

            text.Append('-').Append(PadRight(Capitalise(Directions.Name(door)), 5));
            text.Append(" to [").Append(Pad(exit.ToRoom?.Vnum ?? 0, VnumColumn)).Append(']');
            text.Append(" Key: [").Append(Pad(exit.Key, VnumColumn)).Append("] ");

            string baseline = FlagTables.Format(FlagTable.Exit, (ulong)exit.Prototype.ExitInfo);
            ReadOnlySpan<char> remaining = FlagTables.Format(FlagTable.Exit, (ulong)exit.Flags);

            text.Append(" Exit flags: [");

            while (true)
            {
                ReadOnlySpan<char> word = ArgumentReader.Word(remaining, out remaining);

                if (word.IsEmpty)
                {
                    break;
                }

                if (!baseline.Contains(word, StringComparison.OrdinalIgnoreCase))
                {
                    text.Append(word.ToString().ToUpperInvariant()).Append(' ');
                    continue;
                }

                text.Append(word).Append(' ');
            }

            // The source appends a space after every word and then overwrites the last one
            // with the closing bracket.
            text.Length--;
            text.Append("]\n\r");

            if (exit.Prototype.Keywords.Length > 0)
            {
                text.Append("Kwds: [").Append(exit.Prototype.Keywords).Append("]\n\r");
            }

            if (exit.Prototype.Description.Length > 0)
            {
                text.Append(exit.Prototype.Description);
            }
        }
    }

    /// <summary>Closes a name list, collapsing the trailing space into the bracket.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="found">Whether any name was written.</param>
    private static void CloseKeywordList(StringBuilder text, bool found)
    {
        if (!found)
        {
            text.Append("none]\n\r");
            return;
        }

        text.Length--;
        text.Append("]\n\r");
    }

    /// <summary>Appends one vnum and name cell, breaking the row when it is full.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="vnum">Vnum to print.</param>
    /// <param name="name">Name to print.</param>
    /// <param name="column">Cells written so far, advanced by this call.</param>
    private static void Cell(StringBuilder text, int vnum, string name, ref int column)
    {
        text.Append('[').Append(Pad(vnum, VnumColumn)).Append("] ");
        text.Append(name.Length > NameLimit ? name.AsSpan(0, NameLimit) : name);

        if (name.Length < NameColumn)
        {
            text.Append(' ', NameColumn - name.Length);
        }

        if (++column % ListingColumns == 0)
        {
            text.Append('\n').Append('\r');
        }
    }

    /// <summary>Closes the last listing row, the source's trailing <c>if (col % 3)</c>.</summary>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="column">Cells written.</param>
    private static void Finish(StringBuilder text, int column)
    {
        if (column % ListingColumns != 0)
        {
            text.Append('\n').Append('\r');
        }
    }
}
