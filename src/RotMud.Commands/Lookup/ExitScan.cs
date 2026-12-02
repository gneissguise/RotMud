// Ported from RoT 1.4 (rot14-src/src/act_info.c, rot14-src/src/comm.c, and rot14-src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Lookup;

/// <summary>
/// The six-slot exit scan shared by <c>do_exits</c> (<c>act_info.c:1572</c>) and the
/// <c>%e</c> prompt token in <c>bust_a_prompt</c> (<c>comm.c:1767</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Both callers walk the same six slots in the same order, and both need three answers per slot:
/// which of the two exit arrays to read, whether the exit behind the door is walkable and visible,
/// and whether a portal object is standing in for the missing exit. They differ in exactly one
/// place, which is why the infrared flag is a parameter: <c>bust_a_prompt</c> lets a far-sighted
/// character see a room that <c>can_see_room</c> refuses, and <c>do_exits</c> does not.
/// </para>
/// <para>
/// The gate lookup is here because both callers need it and because <c>get_obj_exit</c> takes no
/// character. An <c>ITEM_EXIT</c> object is invisible to everybody, which is what keeps a chain
/// gate out of the room's object list while still naming a direction.
/// </para>
/// </remarks>
public static class ExitScan
{
    /// <summary>Standard exit slots, the source's <c>door &lt; 6</c> loop bound.</summary>
    public const int DirectionCount = 6;

    /// <summary>Offset from a standard slot to its evil-aligned underground copy.</summary>
    private const int UndergroundOffset = 6;

    /// <summary>
    /// The exit slot to read for a standard direction, preferring the underground copy.
    /// </summary>
    /// <param name="character">Character reading the exits.</param>
    /// <param name="room">Room being read.</param>
    /// <param name="door">Standard slot, zero through five.</param>
    /// <returns>
    /// <paramref name="door"/> plus six when the character is evil and the room has an
    /// underground exit there, otherwise <paramref name="door"/> itself.
    /// </returns>
    /// <remarks>
    /// The preference is keyed on a negative alignment, not on the sector, and it is the same test
    /// <c>find_door</c> and <c>move_char</c> make.
    /// </remarks>
    public static int OutletOf(Character character, Room room, int door)
    {
        int underground = door + UndergroundOffset;

        return character.Alignment < 0 && room.Exits[underground] is not null ? underground : door;
    }

    /// <summary>Whether the exit in a slot is open and leads somewhere the character may see.</summary>
    /// <param name="character">Character reading the exits.</param>
    /// <param name="room">Room being read.</param>
    /// <param name="outlet">Slot returned by <see cref="OutletOf"/>.</param>
    /// <param name="infraRed">
    /// Whether the <c>bust_a_prompt</c> fallback applies: a far-sighted, sighted character sees
    /// the destination even when <c>can_see_room</c> refuses it.
    /// </param>
    /// <returns><see langword="true"/> when the exit counts as an exit.</returns>
    public static bool IsVisibleExit(Character character, Room room, int outlet, bool infraRed = false)
    {
        Exit? exit = room.Exits[outlet];

        if (exit?.ToRoom is not Room destination || (exit.Flags & ExitFlags.Closed) != 0)
        {
            return false;
        }

        if (Visibility.CanSeeRoom(character, destination))
        {
            return true;
        }

        return infraRed
            && (character.AffectedBy & AffectedBy.Infrared) != 0
            && (character.AffectedBy & AffectedBy.Blind) == 0;
    }

    /// <summary>Finds an <c>ITEM_EXIT</c> object named for a direction, the <c>get_obj_exit</c> port.</summary>
    /// <param name="room">Room to search.</param>
    /// <param name="door">Standard slot, zero through five.</param>
    /// <returns>The gate object, or null.</returns>
    public static GameObject? FindGate(Room room, int door)
    {
        string direction = Directions.Name(door);

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            if (item.ItemType == ItemTypes.Exit
                && KeywordResolver.IsName(direction, item.Keywords))
            {
                return item;
            }
        }

        return null;
    }
}
