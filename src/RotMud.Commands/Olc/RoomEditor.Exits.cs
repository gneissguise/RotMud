// Ported from RoT 1.4 (rot14-src/src/olc_act.c and rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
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
    /// <summary>Runs one of the six direction rows, the <c>redit_north</c> family.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Door subcommand and its argument.</param>
    /// <param name="door">Standard direction slot, zero through five.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool ChangeExit(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument,
        int door) =>
        ChangeExitCore(context, session, argument, door);

    /// <summary>Writes the <c>ed</c> syntax block.</summary>
    /// <param name="context">Command context.</param>
    private static void WriteEditSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:  ed add [keyword]");
        SendToCharacter.WriteLine(context, "         ed edit [keyword]");
        SendToCharacter.WriteLine(context, "         ed delete [keyword]");
        SendToCharacter.WriteLine(context, "         ed format [keyword]");
    }

    /// <summary>The <c>change_exit</c> port, which every direction row funnels into.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Editor session that owns the room.</param>
    /// <param name="argument">Door subcommand and its argument.</param>
    /// <param name="door">Standard direction slot.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool ChangeExitCore(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument,
        int door)
    {
        if (context.Character.InRoom is not Room live)
        {
            return false;
        }

        // A bare flag word toggles that bit on both sides of the door.
        if (FlagTables.TryGetBit(FlagTable.Exit, argument.Trim(), out ulong bit))
        {
            if (live.Exits[door] is not Exit exit)
            {
                SendToCharacter.WriteLine(context, "That exit does not exist.");
                return false;
            }

            // This room: toggle the reset baseline, then re-derive the live state from it,
            // because players can move exit_info away from rs_flags by picking locks.
            exit.Prototype.ExitInfo ^= (ExitFlags)bit;
            exit.Flags = exit.Prototype.ExitInfo;

            int reverse = Directions.Reverse(door);

            // The far room: the source toggles both halves there instead.
            if (exit.ToRoom?.Exits[reverse] is Exit far)
            {
                far.Prototype.ExitInfo ^= (ExitFlags)bit;
                far.Flags ^= (ExitFlags)bit;
            }

            SendToCharacter.WriteLine(context, "Exit flag toggled.");
            return true;
        }

        ReadOnlySpan<char> command = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> word = ArgumentReader.Word(rest, out _);

        if (command.IsEmpty && rest.IsEmpty)
        {
            MovementCommands.Move(context, door, quiet: true, echoes: false);
            return false;
        }

        if (!command.IsEmpty && command[0] == '?')
        {
            HelpCommand.Execute(context, "EXIT");
            return false;
        }

        if (command.Equals("delete", StringComparison.OrdinalIgnoreCase))
        {
            return Unlink(context, live, door);
        }

        if (command.Equals("link", StringComparison.OrdinalIgnoreCase))
        {
            return Link(context, live, door, word);
        }

        if (command.Equals("dig", StringComparison.OrdinalIgnoreCase))
        {
            return Dig(context, live, door, word);
        }

        if (command.Equals("room", StringComparison.OrdinalIgnoreCase))
        {
            return OneWayLink(context, live, door, word);
        }

        if (command.Equals("key", StringComparison.OrdinalIgnoreCase))
        {
            return SetKey(context, live, door, word);
        }

        if (command.Equals("name", StringComparison.OrdinalIgnoreCase))
        {
            return SetKeywords(context, live, door, word);
        }

        if (command.StartsWith("description", StringComparison.OrdinalIgnoreCase))
        {
            if (!word.IsEmpty)
            {
                SendToCharacter.WriteLine(context, "Syntax:  [direction] desc");
                return false;
            }

            if (live.Exits[door] is not Exit exit)
            {
                SendToCharacter.WriteLine(context, "That exit does not exist.");
                return false;
            }

            StringEditorCommands.Append(
                session, context, exit.Prototype.Description,
                text => exit.Prototype.Description = text);
            return true;
        }

        return false;
    }

    /// <summary>Removes a door and the one facing it, the <c>delete</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool Unlink(in CommandContext context, Room live, int door)
    {
        if (live.Exits[door] is not Exit exit)
        {
            SendToCharacter.WriteLine(context, "REdit:  Cannot delete a null exit.");
            return false;
        }

        int reverse = Directions.Reverse(door);

        if (exit.ToRoom is Room far)
        {
            far.Exits[reverse] = null;
            far.Prototype.Exits[reverse] = null;
        }

        live.Exits[door] = null;
        live.Prototype.Exits[door] = null;

        SendToCharacter.WriteLine(context, "Exit unlinked.");
        return true;
    }

    /// <summary>Links two rooms to each other, the <c>link</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">Destination vnum.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool Link(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (!TryNumber(word, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax:  [direction] link [vnum]");
            return false;
        }

        if (context.World.GetRoom(vnum) is not Room target)
        {
            SendToCharacter.WriteLine(context, "REdit:  Cannot link to non-existant room.");
            return false;
        }

        if (target.Area is not Area area || !OlcEditors.IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, "REdit:  Cannot link to that area.");
            return false;
        }

        int reverse = Directions.Reverse(door);

        if (target.Exits[reverse] is not null)
        {
            SendToCharacter.WriteLine(context, "REdit:  Remote side's exit already exists.");
            return false;
        }

        Connect(live, door, target);
        Connect(target, reverse, live);

        SendToCharacter.WriteLine(context, "Two-way link established.");
        return true;
    }

    /// <summary>Creates a room and links to it, the <c>dig</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">Vnum to create.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool Dig(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (!TryNumber(word, out _))
        {
            SendToCharacter.WriteLine(context, "Syntax: [direction] dig <vnum>");
            return false;
        }

        if (CreateRoom(context, word) is not Room created)
        {
            return false;
        }

        if (created.Exits[Directions.Reverse(door)] is not null)
        {
            return true;
        }

        Connect(live, door, created);
        Connect(created, Directions.Reverse(door), live);

        SendToCharacter.WriteLine(context, "Two-way link established.");
        return true;
    }

    /// <summary>Links one way only, the <c>room</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">Destination vnum.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool OneWayLink(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (!TryNumber(word, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax:  [direction] room [vnum]");
            return false;
        }

        if (context.World.GetRoom(vnum) is not Room target)
        {
            SendToCharacter.WriteLine(context, "REdit:  Cannot link to non-existant room.");
            return false;
        }

        Connect(live, door, target);
        SendToCharacter.WriteLine(context, "One-way link established.");
        return true;
    }

    /// <summary>Sets the door's key object, the <c>key</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">Key vnum.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool SetKey(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (!TryNumber(word, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax:  [direction] key [vnum]");
            return false;
        }

        if (live.Exits[door] is not Exit exit)
        {
            SendToCharacter.WriteLine(context, "That exit does not exist.");
            return false;
        }

        if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype)
        {
            SendToCharacter.WriteLine(context, "REdit:  Item doesn't exist.");
            return false;
        }

        if (prototype.ItemType != ItemTypes.Key)
        {
            SendToCharacter.WriteLine(context, "REdit:  Key doesn't exist.");
            return false;
        }

        exit.Prototype.Key = vnum;
        SendToCharacter.WriteLine(context, "Exit key set.");
        return true;
    }

    /// <summary>Sets the door's keywords, the <c>name</c> branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="live">Room being edited.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="word">New keywords, or <c>none</c> to clear them.</param>
    /// <returns>Whether the record changed.</returns>
    private static bool SetKeywords(in CommandContext context, Room live, int door, ReadOnlySpan<char> word)
    {
        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  [direction] name [string]");
            SendToCharacter.WriteLine(context, "         [direction] name none");
            return false;
        }

        if (live.Exits[door] is not Exit exit)
        {
            SendToCharacter.WriteLine(context, "That exit does not exist.");
            return false;
        }

        exit.Prototype.Keywords = word.Equals("none", StringComparison.OrdinalIgnoreCase)
            ? ""
            : word.ToString();
        SendToCharacter.WriteLine(context, "Exit name set.");
        return true;
    }

    /// <summary>Points a door at a room, creating the exit when it is missing.</summary>
    /// <param name="from">Room the door belongs to.</param>
    /// <param name="door">Direction slot.</param>
    /// <param name="to">Destination room.</param>
    private static void Connect(Room from, int door, Room to)
    {
        DoorData? prototype = from.Prototype.Exits[door];

        if (prototype is null)
        {
            prototype = new DoorData
            {
                Direction = door,
                Keywords = "",
                Description = "",
            };

            from.Prototype.Exits[door] = prototype;
        }

        prototype.ToVnum = to.Vnum;
        from.Exits[door] = new Exit(prototype) { ToRoom = to };
    }

    /// <summary>Finds an extra description by keyword, the source's <c>is_name</c> loop.</summary>
    /// <param name="room">Room to search.</param>
    /// <param name="keyword">Keyword list typed by the builder.</param>
    /// <returns>The first matching entry, or null.</returns>
    private static ExtraDescription? FindExtra(RoomData room, ReadOnlySpan<char> keyword)
    {
        foreach (ExtraDescription entry in room.ExtraDescriptions)
        {
            if (KeywordResolver.IsName(keyword, entry.Keywords))
            {
                return entry;
            }
        }

        return null;
    }
}
