using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Core.Mobiles;

/// <summary>
/// The decision half of <c>mobile_update</c> (<c>update.c:465</c>): which door a mobile
/// wanders through, and what it picks up on the way.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The decisions live here, in the domain, and the movement itself happens in the command
/// layer's <c>move_char</c> port so mobiles and players take exactly the same path, echoes
/// included. A method that answers "no door" leaves the mobile where it is.
/// </para>
/// <para>
/// Deferred: special procedures, the shopkeeper's pocket money, charm-following, and the
/// aggressive scan, which needs the combat loop.
/// </para>
/// </remarks>
public static class MobileUpdate
{
    /// <summary>Doors a mobile may wander through: the six standard directions.</summary>
    private const int WanderDoors = 6;

    /// <summary>
    /// Whether this pulse should look at the mobile at all: mobiles only, standing, in a
    /// room, not charmed, and not in an area that has been marked empty unless it is flagged
    /// to update anyway.
    /// </summary>
    /// <param name="mobile">Character to test.</param>
    /// <returns>Whether the mobile takes a turn this pulse.</returns>
    public static bool IsActive(Character mobile)
    {
        ArgumentNullException.ThrowIfNull(mobile);

        if (!mobile.IsNpc || mobile.InRoom is null || (mobile.AffectedBy & AffectedBy.Charm) != 0)
        {
            return false;
        }

        Area? area = mobile.InRoom.Area;

        if (area is { IsEmpty: true } && (mobile.Act & ActFlags.UpdateAlways) == 0)
        {
            return false;
        }

        return mobile.Position == Positions.Standing;
    }

    /// <summary>
    /// Chooses a door to wander through, the source's wander block.
    /// </summary>
    /// <param name="mobile">Mobile to move.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <returns>An exit slot from 0 to 5, or -1 when the mobile stays put.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static int ChooseWanderDoor(Character mobile, Random random)
    {
        ArgumentNullException.ThrowIfNull(mobile);
        ArgumentNullException.ThrowIfNull(random);

        Room? room = mobile.InRoom;

        if (room is null
            || (mobile.Act & ActFlags.Sentinel) != 0
            || Roll.Bits(random, 3) != 0)
        {
            return -1;
        }

        int door = Roll.Bits(random, 5);

        if (door >= WanderDoors)
        {
            return -1;
        }

        Exit? exit = room.Exits[door];

        if (exit?.ToRoom is not Room destination
            || (exit.Flags & ExitFlags.Closed) != 0
            || (destination.Flags & RoomFlags.NoMob) != 0)
        {
            return -1;
        }

        if ((mobile.Act & ActFlags.StayArea) != 0 && !ReferenceEquals(destination.Area, room.Area))
        {
            return -1;
        }

        bool indoors = (destination.Flags & RoomFlags.Indoors) != 0;

        if ((mobile.Act & ActFlags.Outdoors) != 0 && indoors)
        {
            return -1;
        }

        if ((mobile.Act & ActFlags.Indoors) != 0 && !indoors)
        {
            return -1;
        }

        return door;
    }

    /// <summary>
    /// Chooses what a scavenger picks up, the source's scavenge block: the most valuable
    /// takeable thing on the floor, and only one time in sixty-four.
    /// </summary>
    /// <param name="mobile">Mobile to test.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <returns>The object to take, or null when the mobile takes nothing.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static GameObject? ChooseScavengeTarget(Character mobile, Random random)
    {
        ArgumentNullException.ThrowIfNull(mobile);
        ArgumentNullException.ThrowIfNull(random);

        Room? room = mobile.InRoom;

        if (room is null
            || (mobile.Act & ActFlags.Scavenger) == 0
            || room.Contents is null
            || Roll.Bits(random, 6) != 0)
        {
            return null;
        }

        GameObject? best = null;
        int value = 1;

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            if (item.IsTakeable && item.Cost > value && item.Cost > 0)
            {
                best = item;
                value = item.Cost;
            }
        }

        return best;
    }
}
