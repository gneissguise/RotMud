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
    /// <summary>Sets the room title, the <c>redit_name</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New title.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Name(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  name [name]");
            return false;
        }

        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        room.Name = argument.ToString();
        SendToCharacter.WriteLine(context, "Name set.");
        return true;
    }

    /// <summary>Captures the long description, the <c>redit_desc</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Must be empty.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Description(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        if (!argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  desc");
            return false;
        }

        StringEditorCommands.Append(session, context, room.Description, text => room.Description = text);
        return true;
    }

    /// <summary>Rewraps the description, the <c>redit_format</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Format(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        room.Description = OlcText.Format(room.Description);
        SendToCharacter.WriteLine(context, "String formatted.");
        return true;
    }

    /// <summary>Edits the extra descriptions, the <c>redit_ed</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Verb and keyword.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// <c>ed add</c> puts the new description at the head of the list, which is where the
    /// source's linked insert puts it, so the newest keyword prints first in <c>show</c>.
    /// </remarks>
    public static bool Edit(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        ReadOnlySpan<char> command = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> keyword = ArgumentReader.Word(rest, out _);

        if (command.IsEmpty || keyword.IsEmpty)
        {
            WriteEditSyntax(context);
            return false;
        }

        if (command.Equals("add", StringComparison.OrdinalIgnoreCase))
        {
            ExtraDescription entry = new() { Keywords = keyword.ToString(), Description = "" };
            room.ExtraDescriptions.Insert(0, entry);
            StringEditorCommands.Append(session, context, "", text => entry.Description = text);
            return true;
        }

        if (command.Equals("edit", StringComparison.OrdinalIgnoreCase))
        {
            if (FindExtra(room, keyword) is not ExtraDescription entry)
            {
                SendToCharacter.WriteLine(context, "REdit:  Extra description keyword not found.");
                return false;
            }

            StringEditorCommands.Append(session, context, entry.Description, text => entry.Description = text);
            return true;
        }

        if (command.Equals("delete", StringComparison.OrdinalIgnoreCase))
        {
            if (FindExtra(room, keyword) is not ExtraDescription entry)
            {
                SendToCharacter.WriteLine(context, "REdit:  Extra description keyword not found.");
                return false;
            }

            room.ExtraDescriptions.Remove(entry);
            SendToCharacter.WriteLine(context, "Extra description deleted.");
            return true;
        }

        if (command.Equals("format", StringComparison.OrdinalIgnoreCase))
        {
            if (FindExtra(room, keyword) is not ExtraDescription entry)
            {
                SendToCharacter.WriteLine(context, "REdit:  Extra description keyword not found.");
                return false;
            }

            entry.Description = OlcText.Format(entry.Description);
            SendToCharacter.WriteLine(context, "Extra description formatted.");
            return true;
        }

        WriteEditSyntax(context);
        return false;
    }

    /// <summary>Prints the room record, the <c>redit_show</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool Show(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (context.Character.InRoom is not Room live)
        {
            return false;
        }

        RoomData room = live.Prototype;
        StringBuilder text = new();

        text.Append("Description:\n\r").Append(room.Description);
        text.Append("Name:       [").Append(room.Name).Append("]\n\r");
        text.Append("Area:       [").Append(Pad(live.Area?.Vnum ?? 0, VnumColumn))
            .Append("] ").Append(live.Area?.Name ?? "").Append('\n').Append('\r');
        text.Append("Vnum:       [").Append(Pad(room.Vnum, VnumColumn)).Append("]\n\r");
        text.Append("Sector:     [").Append(FlagTables.Format(FlagTable.Sector, (ulong)room.SectorType))
            .Append("]\n\r");
        text.Append("Room flags: [").Append(FlagTables.Format(FlagTable.Room, (ulong)room.Flags))
            .Append("]\n\r");
        text.Append("Health recovery:[").Append(room.HealRate).Append("]\n\r");
        text.Append("Mana recovery  :[").Append(room.ManaRate).Append("]\n\r");
        text.Append("Clan : [").Append(room.Clan).Append("] ")
            .Append(room.Clan > 0 ? ClanTable.NameOf(room.Clan).ToString() : "none")
            .Append('\n').Append('\r');
        text.Append("Owner     : [").Append(room.Owner).Append("]\n\r");

        if (room.ExtraDescriptions.Count > 0)
        {
            text.Append("Desc Kwds:  [");

            for (int index = 0; index < room.ExtraDescriptions.Count; index++)
            {
                text.Append(room.ExtraDescriptions[index].Keywords);

                if (index < room.ExtraDescriptions.Count - 1)
                {
                    text.Append(' ');
                }
            }

            text.Append("]\n\r");
        }

        AppendOccupants(text, live);
        AppendContents(text, live);
        AppendExits(text, live);

        SendToCharacter.Write(context, text.ToString());
        return false;
    }

    /// <summary>Sets the healing rate, the <c>redit_heal</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New rate.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Heal(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        if (!TryNumber(argument, out int rate))
        {
            SendToCharacter.WriteLine(context, "Syntax : heal <#xnumber>");
            return false;
        }

        room.HealRate = rate;
        SendToCharacter.WriteLine(context, "Heal rate set.");
        return true;
    }

    /// <summary>Sets the mana rate, the <c>redit_mana</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New rate.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Mana(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        if (!TryNumber(argument, out int rate))
        {
            SendToCharacter.WriteLine(context, "Syntax : mana <#xnumber>");
            return false;
        }

        room.ManaRate = rate;
        SendToCharacter.WriteLine(context, "Mana rate set.");
        return true;
    }

    /// <summary>Sets the clan, the <c>redit_clan</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Clan name.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// <c>clan_lookup</c> answers zero for a name it does not know, so a typo clears the
    /// clan rather than refusing, which is the source's own behaviour.
    /// </remarks>
    public static bool Clan(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        room.Clan = ClanTable.Lookup(argument.Trim());
        SendToCharacter.WriteLine(context, "Clan set.");
        return true;
    }

    /// <summary>Sets the owner, the <c>redit_owner</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Owner name.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Owner(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (RoomOf(context) is not RoomData room)
        {
            return false;
        }

        room.Owner = OlcText.Proper(OlcText.Unpad(argument.ToString()));
        SendToCharacter.WriteLine(context, "Owner set.");
        return true;
    }

    /// <summary>Creates a room, the <c>redit_create</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Vnum to create.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Create(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument) =>
        CreateRoom(context, argument) is not null;

    /// <summary>Creates an empty room, the <c>redit_create</c> body.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Vnum to create.</param>
    /// <returns>The new room, or null when the vnum was refused.</returns>
    /// <remarks>
    /// This mirrors <c>redit_create</c>, which only builds the record. Moving the builder into
    /// the new room belongs to <c>do_redit</c>'s own <c>create</c> branch, so the caller does it.
    /// </remarks>
    private static Room? CreateRoom(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (!TryNumber(argument, out int vnum) || vnum <= 0)
        {
            SendToCharacter.WriteLine(context, "Syntax:  create [vnum > 0]");
            return null;
        }

        if (context.World.GetAreaForVnum(vnum) is not Area area)
        {
            SendToCharacter.WriteLine(context, "REdit:  That vnum is not assigned an area.");
            return null;
        }

        if (!OlcEditors.IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, "REdit:  Vnum in an area you cannot build in.");
            return null;
        }

        if (context.World.GetRoom(vnum) is not null)
        {
            SendToCharacter.WriteLine(context, "Redit:  Room vnum already exists.");
            return null;
        }

        RoomData prototype = new()
        {
            Vnum = vnum,
            Name = "New Room",
            Description = "",
        };

        if (context.World.AddRoom(area, prototype) is not Room created)
        {
            SendToCharacter.WriteLine(context, "Redit:  Room vnum already exists.");
            return null;
        }

        SendToCharacter.WriteLine(context, "Room created.");
        return created;
    }
}
