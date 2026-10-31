using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Lookup;

/// <summary>
/// The visibility and room-access predicates from <c>handler.c</c>:
/// <c>can_see</c>, <c>can_see_room</c>, <c>room_is_dark</c>, and
/// <c>room_is_private</c>.
/// </summary>
/// <remarks>
/// Deferred pieces, each of which needs a subsystem that does not exist yet: the
/// clan owner checks in <c>room_is_private</c> and <c>can_see_room</c> need
/// clans, and the <c>can_see</c> sneak branch needs skills and a dice roll.
/// </remarks>
public static class Visibility
{
    /// <summary><c>IS_IMMORTAL</c>: a player at or above <see cref="Levels.Immortal"/>.</summary>
    /// <param name="character">Character to test.</param>
    /// <returns><see langword="true"/> for an immortal player.</returns>
    public static bool IsImmortal(Character character) =>
        !character.IsNpc && character.Level >= Levels.Immortal;

    /// <summary><c>IS_HERO</c>: a player at or above <see cref="Levels.Hero"/>.</summary>
    /// <param name="character">Character to test.</param>
    /// <returns><see langword="true"/> for a hero or immortal player.</returns>
    public static bool IsHero(Character character) =>
        !character.IsNpc && character.Level >= Levels.Hero;

    /// <summary>
    /// Whether a room is dark, matching <c>room_is_dark</c> (<c>handler.c:2682</c>).
    /// </summary>
    /// <param name="room">Room to test.</param>
    /// <param name="world">World supplying the outdoor light phase.</param>
    /// <returns><see langword="true"/> when the room needs a light source.</returns>
    public static bool RoomIsDark(Room room, MudWorld world)
    {
        if (room.Light > 0)
        {
            return false;
        }

        if ((room.Flags & RoomFlags.Dark) != 0)
        {
            return true;
        }

        if (room.Prototype.SectorType is Sectors.Inside or Sectors.City)
        {
            return false;
        }

        return world.Sunlight is Sunlight.Dusk or Sunlight.Dark;
    }

    /// <summary>
    /// Whether a room is private for the moving character, matching
    /// <c>room_is_private</c> (<c>handler.c:2713</c>). The clan owner clause is
    /// skipped until clans exist.
    /// </summary>
    /// <param name="character">Character trying to enter.</param>
    /// <param name="room">Destination room.</param>
    /// <returns><see langword="true"/> when entry is refused.</returns>
    public static bool RoomIsPrivate(Character character, Room room)
    {
        int people = 0;
        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            if (!person.IsNpc)
            {
                people++;
            }
        }

        if ((room.Flags & RoomFlags.Locked) != 0
            && character.IsNpc
            && (character.Act & ActFlags.Key) == 0)
        {
            return true;
        }

        if ((room.Flags & RoomFlags.Private) != 0 && people >= 2)
        {
            return true;
        }

        if ((room.Flags & RoomFlags.Solitary) != 0 && people >= 1)
        {
            return true;
        }

        if ((room.Flags & RoomFlags.Locked) != 0 && !HasPlayerFlag(character, PlayerFlags.Key))
        {
            return true;
        }

        return (room.Flags & RoomFlags.ImpOnly) != 0;
    }

    /// <summary>
    /// Whether a character is high enough in level to watch a hidden character move, the
    /// <c>rch-&gt;level &gt;= ch-&gt;invis_level &amp;&amp; rch-&gt;level &gt;= ch-&gt;ghost_level</c> gate that
    /// <c>goto</c>, <c>transfer</c>, <c>allpeace</c>, and the corpse messages each write by hand.
    /// </summary>
    /// <param name="traveller">Character who is moving or hiding.</param>
    /// <param name="observer">Character who would see them.</param>
    /// <returns><see langword="true"/> when the observer's level clears both levels.</returns>
    public static bool Sees(Character traveller, Character observer)
    {
        ArgumentNullException.ThrowIfNull(traveller);
        ArgumentNullException.ThrowIfNull(observer);

        return observer.Level >= traveller.InvisLevel && observer.Level >= traveller.GhostLevel;
    }

    /// <summary>
    /// Whether a character may enter a room, matching <c>can_see_room</c>
    /// (<c>handler.c:2748</c>). The clan clause is skipped until clans exist.
    /// </summary>
    /// <param name="character">Character trying to see the room.</param>
    /// <param name="room">Room to test.</param>
    /// <returns><see langword="false"/> when the room refuses the character.</returns>
    public static bool CanSeeRoom(Character character, Room room)
    {
        if ((room.Flags & RoomFlags.ImpOnly) != 0 && TrustResolver.Resolve(character) < Levels.MaxLevel)
        {
            return false;
        }

        if ((room.Flags & RoomFlags.GodsOnly) != 0 && !IsImmortal(character))
        {
            return false;
        }

        if ((room.Flags & RoomFlags.HeroesOnly) != 0 && !IsHero(character))
        {
            return false;
        }

        if ((room.Flags & RoomFlags.Locked) != 0 && !HasPlayerFlag(character, PlayerFlags.Key))
        {
            return false;
        }

        return (room.Flags & RoomFlags.NewbiesOnly) == 0
            || character.Level <= 9
            || IsHero(character);
    }

    /// <summary>
    /// Whether one character can see another, matching <c>can_see</c>
    /// (<c>handler.c:2779</c>). The sneak branch is deferred: it needs skills and
    /// a percentile roll.
    /// </summary>
    /// <param name="viewer">Character doing the looking.</param>
    /// <param name="target">Character being looked at.</param>
    /// <param name="world">World supplying the outdoor light phase.</param>
    /// <returns><see langword="true"/> when the target is visible.</returns>
    public static bool CanSee(Character viewer, Character target, MudWorld world)
    {
        if (ReferenceEquals(viewer, target))
        {
            return true;
        }

        int trust = TrustResolver.Resolve(viewer);

        if (trust < target.InvisLevel)
        {
            return false;
        }

        if (trust < target.IncogLevel && !ReferenceEquals(viewer.InRoom, target.InRoom))
        {
            return false;
        }

        if ((!target.IsNpc && HasPlayerFlag(viewer, PlayerFlags.HolyLight))
            || (target.IsNpc && IsImmortal(viewer)))
        {
            return true;
        }

        if ((viewer.AffectedBy & AffectedBy.Blind) != 0)
        {
            return false;
        }

        if (viewer.InRoom is Room room
            && RoomIsDark(room, world)
            && (viewer.AffectedBy & AffectedBy.Infrared) == 0)
        {
            return false;
        }

        if ((target.ShieldedBy & ShieldFlags.Invisible) != 0
            && (viewer.AffectedBy & AffectedBy.DetectInvis) == 0)
        {
            return false;
        }

        return (target.AffectedBy & AffectedBy.Hide) == 0
            || (viewer.AffectedBy & AffectedBy.DetectHidden) != 0
            || target.Fighting is not null;
    }

    /// <summary>
    /// Whether a character can see an object, following <c>can_see_obj</c>
    /// (<c>handler.c:2835</c>). The room-darkness tail is deferred until lighting
    /// is driven at runtime.
    /// </summary>
    /// <param name="viewer">Character doing the looking.</param>
    /// <param name="item">Object to test.</param>
    /// <returns><see langword="true"/> when the object is visible.</returns>
    public static bool CanSeeObject(Character viewer, GameObject item)
    {
        if (!viewer.IsNpc && HasPlayerFlag(viewer, PlayerFlags.HolyLight))
        {
            return true;
        }

        ExtraFlags flags = item.ExtraFlags;

        if ((flags & ExtraFlags.VisDeath) != 0)
        {
            return false;
        }

        if ((viewer.AffectedBy & AffectedBy.Blind) != 0)
        {
            return false;
        }

        if ((flags & ExtraFlags.Invis) != 0 && (viewer.AffectedBy & AffectedBy.DetectInvis) == 0)
        {
            return false;
        }

        if ((flags & ExtraFlags.Glow) != 0)
        {
            return true;
        }

        return (flags & ExtraFlags.Dark) == 0
            || (viewer.AffectedBy & AffectedBy.DetectHidden) != 0;
    }

    /// <summary>Reads a player bit out of the shared <c>act</c> word.</summary>
    private static bool HasPlayerFlag(Character character, PlayerFlags flag) =>
        ((ulong)character.Act & (ulong)flag) != 0;
}
