using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Core.Mobiles;

/// <summary>
/// The decision half of <c>mobile_update</c> (<c>update.c:465</c>): which door a mobile
/// wanders through, what it picks up on the way, and what a shopkeeper's purse is worth.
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
/// The source's first gate decides whether the mobile is examined at all, and the special
/// procedure runs on the strength of that gate alone: a sleeping dragon still breathes. The
/// standing test comes after the procedure and after the purse, where it guards the scavenge
/// and wander rolls, so the two are named separately here. The procedure itself belongs to the
/// command layer, which is why this type offers the gates rather than the call.
/// </para>
/// </remarks>
public static class MobileUpdate
{
    /// <summary>Doors a mobile may wander through: the six standard directions.</summary>
    private const int WanderDoors = 6;

    /// <summary>Divisor of the platinum half of a shopkeeper's top-up, from the source.</summary>
    private const long PlatinumDivisor = 5_000_000;

    /// <summary>Divisor of the gold half of a shopkeeper's top-up, from the source.</summary>
    private const long GoldDivisor = 50_000;

    /// <summary>
    /// Whether this pulse should look at the mobile at all: mobiles only, in a room, not
    /// charmed, and not in an area that has been marked empty unless it is flagged to update
    /// anyway. The source's special procedure runs on this gate, so a mobile that fails it is
    /// the only one that is skipped outright.
    /// </summary>
    /// <param name="mobile">Character to test.</param>
    /// <returns>Whether the mobile is examined this pulse.</returns>
    public static bool IsDue(Character mobile)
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

        return true;
    }

    /// <summary>
    /// Whether the mobile is also standing, the gate the source applies after the special
    /// procedure and before it scavenges or wanders.
    /// </summary>
    /// <param name="mobile">Character to test.</param>
    /// <returns>Whether the mobile may take a turn.</returns>
    public static bool IsActive(Character mobile) =>
        IsDue(mobile) && mobile.Position == Positions.Standing;

    /// <summary>
    /// Tops up a shopkeeper's purse from its prototype's wealth, the source's pocket money
    /// block (<c>update.c:483-491</c>).
    /// </summary>
    /// <param name="mobile">Mobile to pay.</param>
    /// <param name="world">World that holds the shop records.</param>
    /// <param name="random">Gameplay generator, drawn twice as the source does.</param>
    /// <returns>Whether any coin was added.</returns>
    /// <remarks>
    /// <para>
    /// The source asks <c>pIndexData-&gt;pShop</c> whether the mobile keeps a shop and then reads
    /// the purse limit from <c>pIndexData-&gt;wealth</c>, which is the prototype's own figure rather
    /// than anything on the shop record. The port asks the world's shop index for the prototype
    /// vnum, which is the same question.
    /// </para>
    /// <para>
    /// Both gains are integer divisions of wealth times a draw from one to twenty, so a modest
    /// keeper earns a few gold a pulse and only a rich one ever sees platinum. The branch runs on
    /// the first gate alone, before the standing test, which is why a keeper sitting behind a
    /// counter still gets his money: the source puts it above that test.
    /// </para>
    /// <para>
    /// The port adds the two halves through <see cref="Currency"/>, so a hundred gold arrives as a
    /// platinum and a purse past <see cref="Currency.MaxPlatinum"/> is clamped, where the source
    /// keeps its two fields raw and uncapped. The value handed over is the same either way.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static bool TopUpPurse(Character mobile, MudWorld world, Random random)
    {
        ArgumentNullException.ThrowIfNull(mobile);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(random);

        MobileData? prototype = mobile.Prototype;

        if (prototype is null || world.GetShop(prototype.Vnum) is null)
        {
            return false;
        }

        Currency purse = mobile.Currency;
        long wealth = prototype.Wealth;

        if ((purse.Platinum * 100) + purse.Gold >= wealth)
        {
            return false;
        }

        long platinum = wealth * Roll.Range(random, 1, 20) / PlatinumDivisor;
        long gold = wealth * Roll.Range(random, 1, 20) / GoldDivisor;

        mobile.Currency = purse + new Currency(platinum, gold, 0);

        return true;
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
