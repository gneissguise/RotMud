using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Core.Resets;

/// <summary>
/// The <c>area_update</c> port from <c>db.c:1566</c>: the age counter that decides when an
/// area is repopulated.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The rule is the source's: an area is never reset in its first two ticks; after that it
/// resets when nobody is in it, when its age reaches 15 with somebody in it, or
/// unconditionally at 31. The school and clan areas repopulate faster, because a new player
/// should not find an empty Mud School.
/// </para>
/// <para>
/// The <c>has just been reset</c> notice is the caller's, through <c>onReset</c>: Core has no
/// sink, so <c>area_update</c>'s <c>wiznet</c> line is written where the world meets the
/// transport.
/// </para>
/// </remarks>
public static class AreaUpdate
{
    /// <summary><c>ROOM_VNUM_CLANS</c>: the clan hall, which repopulates every 11 ticks.</summary>
    public const int ClanRoomVnum = 20000;

    private const int MinimumAge = 3;
    private const int NormalAge = 15;
    private const int ForcedAge = 31;

    /// <summary>
    /// Ages every area and resets the ones that are due.
    /// </summary>
    /// <param name="world">World whose areas are ticked.</param>
    /// <param name="random">Gameplay generator, seeded in tests.</param>
    /// <param name="onReset">
    /// Called with each area the moment it is repopulated, or null when nobody is listening.
    /// This is where <c>area_update</c> sends its <c>has just been reset</c> line, which the
    /// core cannot write itself because it has no sink.
    /// </param>
    /// <returns>How many areas were reset.</returns>
    /// <exception cref="ArgumentNullException">The world or the generator is null.</exception>
    public static int Tick(MudWorld world, Random random, Action<Area>? onReset = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(random);

        int resets = 0;

        foreach (Area area in world.Areas)
        {
            if (Tick(world, area, random, onReset))
            {
                resets++;
            }
        }

        return resets;
    }

    /// <summary>Ages one area and resets it when it is due.</summary>
    /// <param name="world">World holding the prototypes and the instance lists.</param>
    /// <param name="area">Area to age.</param>
    /// <param name="random">Gameplay generator, seeded in tests.</param>
    /// <param name="onReset">Called when the area is repopulated, or null.</param>
    /// <returns>Whether the area was reset.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static bool Tick(MudWorld world, Area area, Random random, Action<Area>? onReset = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(random);

        if (++area.Age < MinimumAge)
        {
            return false;
        }

        bool due = (!area.IsEmpty && (area.PlayerCount == 0 || area.Age >= NormalAge))
            || area.Age >= ForcedAge;

        if (!due)
        {
            return false;
        }

        AreaReset.ResetArea(world, area, random);
        onReset?.Invoke(area);
        area.Age = Roll.Range(random, 0, 3);

        if (world.TryGetRoom(NewbieEquipment.SchoolRoomVnum, out Room school)
            && ReferenceEquals(school.Area, area))
        {
            area.Age = NormalAge - 2;
            return true;
        }

        if (world.TryGetRoom(ClanRoomVnum, out Room clans) && ReferenceEquals(clans.Area, area))
        {
            area.Age = NormalAge - 4;
            return true;
        }

        if (area.PlayerCount == 0)
        {
            area.IsEmpty = true;
        }

        return true;
    }
}
