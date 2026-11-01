// Ported from RoT 1.4 (ROT1_4Src/src/act_info.c and ROT1_4Src/src/scan.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The two verbs that describe what is around the character: <c>do_exits</c>
/// (<c>act_info.c:1572</c>) and <c>do_scan</c> (<c>scan.c:54</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Both walk the same six slots and both apply the evil-aligned preference for the underground
/// exit that <c>find_door</c> and <c>move_char</c> also apply, which is why the two live together.
/// `exits` reports where the doors go; `scan` reports who is standing behind them, three rooms
/// deep.
/// </para>
/// <para>
/// `exits` has two voices. The bare command lists each direction with the destination room's
/// name, and an immortal also sees the vnum. The <c>auto</c> form is the single
/// <c>[Exits: north east]</c> line that <c>look</c> appends when the player has the flag set, and
/// it is the same call the source makes from <c>do_look</c>.
/// </para>
/// <para>
/// Two source quirks are kept. A portal object standing in a direction the room has no exit for
/// counts as an exit, which is how a builder fakes a door. And the direction form of `scan` builds
/// its <c>Looking north you see:</c> header into a buffer it never sends, so the port does not
/// print it either.
/// </para>
/// </remarks>
public static class RoomInfoCommands
{
    /// <summary>Width of the direction column in the <c>exits</c> listing, the source's <c>%-5s</c>.</summary>
    private const int DirectionColumn = 5;

    /// <summary>Message a dark destination prints instead of its name.</summary>
    private const string TooDark = "Too dark to tell";

    /// <summary>Runs <c>exits</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument"><c>auto</c> for the prompt form, anything else for the listing.</param>
    public static void Exits(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (ch.InRoom is not Room room || !LookCommand.CheckBlind(context))
        {
            return;
        }

        bool auto = argument.Equals("auto", StringComparison.OrdinalIgnoreCase);
        StringBuilder text = new();

        if (auto)
        {
            text.Append("[Exits:");
        }
        else if (Visibility.IsImmortal(ch))
        {
            text.Append("Obvious exits from room ").Append(VerbText.Number(room.Vnum)).Append(':');
            text.Append('\n');
        }
        else
        {
            text.Append("Obvious exits:");
            text.Append('\n');
        }

        bool found = false;

        for (int door = 0; door < 6; door++)
        {
            int outlet = door;

            if (ch.Alignment < 0 && room.Exits[door + 6] is not null)
            {
                outlet = door + 6;
            }

            Exit? exit = room.Exits[outlet];

            if (exit?.ToRoom is not null
                && Visibility.CanSeeRoom(ch, exit.ToRoom)
                && (exit.Flags & ExitFlags.Closed) == 0)
            {
                found = true;
                AppendEast(context, text, auto, outlet, exit.ToRoom);
                continue;
            }

            // A portal object named for the direction stands in for a missing exit.
            if (FindExitObject(room, Directions.Name(door)) is not GameObject portal)
            {
                continue;
            }

            found = true;

            if (auto)
            {
                text.Append(' ').Append(Directions.Name(door));
                continue;
            }

            Room? destination = context.World.GetRoom(portal.Value[0]);

            AppendDestination(context, text, door, destination);
        }

        if (!found)
        {
            text.Append(auto ? " none" : "None.\n");
        }

        if (auto)
        {
            text.Append("]\n");
        }

        SendToCharacter.Write(context, text.ToString());
    }

    /// <summary>Runs <c>scan</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Empty to look around, or a direction to peer down.</param>
    public static void Scan(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (ch.InRoom is not Room room)
        {
            return;
        }

        if ((ch.AffectedBy & AffectedBy.Blind) != 0)
        {
            SendToCharacter.WriteLine(context, "Maybe it would help if you could see?");
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            Act.Write(context, "$n looks all around.", ActTarget.ToRoom);
            SendToCharacter.WriteLine(context, "Looking around you see:");

            ScanList(context, room, depth: 0, door: -1);

            for (int door = 0; door < 6; door++)
            {
                int outlet = PreferUnderground(ch, room, door);

                if (room.Exits[outlet]?.ToRoom is Room ahead)
                {
                    ScanList(context, ahead, depth: 1, outlet);
                }
            }

            return;
        }

        int direction = DirectionSlot(word);

        if (direction < 0)
        {
            SendToCharacter.WriteLine(context, "Which way do you want to scan?");
            return;
        }

        string name = Directions.Name(direction);

        Act.Write(context, "You peer intently $T.", ActTarget.ToChar, text: name);
        Act.Write(context, "$n peers intently $T.", ActTarget.ToRoom, text: name);

        // The source formats "Looking <dir> you see:" here and never sends it.
        Room cursor = room;

        for (int depth = 1; depth < 4; depth++)
        {
            int outlet = PreferUnderground(ch, cursor, direction);

            if (cursor.Exits[outlet]?.ToRoom is not Room ahead)
            {
                continue;
            }

            cursor = ahead;
            ScanList(context, ahead, depth, outlet);
        }
    }

    /// <summary>Lists the characters in one scanned room, the <c>scan_list</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="room">Room being scanned.</param>
    /// <param name="depth">How many rooms away it is, or zero for the character's own room.</param>
    /// <param name="door">Direction the scan travelled, or -1 for the room itself.</param>
    private static void ScanList(in CommandContext context, Room room, int depth, int door)
    {
        Character ch = context.Character;
        int trust = TrustResolver.Resolve(ch);

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other, ch) || other.InvisLevel > trust || other.GhostLevel > trust)
            {
                continue;
            }

            if (Visibility.CanSee(ch, other, context.World))
            {
                ScanCharacter(context, other, depth, door);
            }
        }
    }

    /// <summary>Writes one scanned character, the <c>scan_char</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="victim">Character seen.</param>
    /// <param name="depth">How many rooms away they are.</param>
    /// <param name="door">Direction the scan travelled.</param>
    private static void ScanCharacter(in CommandContext context, Character victim, int depth, int door)
    {
        Character ch = context.Character;
        StringBuilder text = new();

        if ((ch.AffectedBy & AffectedBy.FarSight) != 0 || depth == 0)
        {
            text.Append(SendToCharacter.Pers(victim)).Append(", ");
        }
        else
        {
            text.Append("Something is moving ");
        }

        text.Append(Distance(depth, Directions.Name(door)));
        SendToCharacter.WriteLine(context, text.ToString());
    }

    /// <summary>The <c>distance</c> table from <c>scan.c</c>.</summary>
    /// <param name="depth">Zero through three.</param>
    /// <param name="direction">Direction the scan travelled.</param>
    /// <returns>The phrase, with the direction spliced in where the row has a slot for it.</returns>
    private static string Distance(int depth, string direction) => depth switch
    {
        1 => $"nearby to the {direction}.",
        2 => $"not far {direction}.",
        3 => $"far to the {direction}.",
        _ => "right here.",
    };

    /// <summary>
    /// The evil-aligned preference for the underground exit slot, shared with movement and
    /// <c>find_door</c>.
    /// </summary>
    /// <param name="ch">Character scanning.</param>
    /// <param name="room">Room the exit is being read from.</param>
    /// <param name="door">Standard slot, zero through five.</param>
    /// <returns>The slot to read, six places later when the preference applies.</returns>
    private static int PreferUnderground(Character ch, Room room, int door) =>
        ch.Alignment < 0 && room.Exits[door + 6] is not null ? door + 6 : door;

    /// <summary>Appends one destination line for a real exit.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="auto">Whether the <c>auto</c> form is being built.</param>
    /// <param name="outlet">Exit slot the line describes.</param>
    /// <param name="destination">Room behind the door.</param>
    private static void AppendEast(
        in CommandContext context,
        StringBuilder text,
        bool auto,
        int outlet,
        Room destination)
    {
        if (auto)
        {
            text.Append(' ').Append(Directions.Name(outlet));
            return;
        }

        AppendDestination(context, text, outlet, destination);
    }

    /// <summary>Appends one <c>North - The Temple</c> line.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="text">Builder holding the listing.</param>
    /// <param name="door">Exit slot the line describes.</param>
    /// <param name="destination">Room behind the door, or null when a portal points nowhere.</param>
    private static void AppendDestination(
        in CommandContext context,
        StringBuilder text,
        int door,
        Room? destination)
    {
        Character ch = context.Character;
        string name = Capitalise(Directions.Name(door));

        text.Append(VerbText.Pad(name, DirectionColumn)).Append(" - ");

        if (destination is null)
        {
            // The source reads through this pointer without checking it, which would fault on a
            // portal whose destination vnum no longer exists. The port says so instead.
            text.Append("nowhere");
        }
        else
        {
            text.Append(Visibility.RoomIsDark(destination, context.World) ? TooDark : destination.Name);
        }

        if (Visibility.IsImmortal(ch))
        {
            text.Append(" (room ").Append(VerbText.Number(destination?.Vnum ?? 0)).Append(')');
        }

        text.Append('\n');
    }

    /// <summary>Finds an <c>ITEM_EXIT</c> object named for a direction, the <c>get_obj_exit</c> port.</summary>
    /// <param name="room">Room to search.</param>
    /// <param name="direction">Direction word to match.</param>
    /// <returns>The object, or null.</returns>
    /// <remarks>
    /// <c>get_obj_exit</c> takes no character, so it does not consult <c>can_see_obj</c>, and it
    /// could not: an exit object is invisible to everybody, which is what keeps a gate out of the
    /// room's object list while still naming a direction.
    /// </remarks>
    private static GameObject? FindExitObject(Room room, string direction)
    {
        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            if (item.Prototype.ItemType == ItemTypes.Exit
                && KeywordResolver.IsName(direction, item.Keywords))
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>Maps a direction word to its slot, the same six words <c>find_door</c> takes.</summary>
    /// <param name="word">Word the player typed.</param>
    /// <returns>The slot from 0 to 5, or -1 when the word is not a direction.</returns>
    private static int DirectionSlot(ReadOnlySpan<char> word)
    {
        if (word.Equals("n", StringComparison.OrdinalIgnoreCase)
            || word.Equals("north", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.North;
        }

        if (word.Equals("e", StringComparison.OrdinalIgnoreCase)
            || word.Equals("east", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.East;
        }

        if (word.Equals("s", StringComparison.OrdinalIgnoreCase)
            || word.Equals("south", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.South;
        }

        if (word.Equals("w", StringComparison.OrdinalIgnoreCase)
            || word.Equals("west", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.West;
        }

        if (word.Equals("u", StringComparison.OrdinalIgnoreCase)
            || word.Equals("up", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.Up;
        }

        if (word.Equals("d", StringComparison.OrdinalIgnoreCase)
            || word.Equals("down", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.Down;
        }

        return -1;
    }

    /// <summary>Upper-cases the first letter of a direction, the <c>capitalize</c> port.</summary>
    /// <param name="word">Lower-case direction word.</param>
    /// <returns>The word with its first letter capitalised.</returns>
    private static string Capitalise(string word) => VerbText.Capitalise(word);
}
