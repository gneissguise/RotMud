using RotMud.Commands.Interp;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Lookup;

/// <summary>
/// The visibility and room-access predicates from <c>handler.c</c>:
/// <c>can_see</c>, <c>can_see_room</c>, <c>can_see_obj</c>, <c>room_is_dark</c>, and
/// <c>room_is_private</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Every clause of the four predicates is here. The source reads two globals the port cannot:
/// <c>number_percent</c>, which <see cref="CanSee"/> takes as an optional <see cref="Random"/>,
/// and <c>weather_info.sunlight</c>, which the darkness tests take as an optional
/// <see cref="MudWorld"/>. A missing world only changes the answer for an outdoor room, where the
/// sun phase is the one thing the room itself cannot report.
/// </para>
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
    /// <param name="world">
    /// World supplying the outdoor light phase, or null when the caller has none.
    /// </param>
    /// <returns><see langword="true"/> when the room needs a light source.</returns>
    /// <remarks>
    /// A lit object, a <c>ROOM_DARK</c> flag, and a roof are all the room's own business. Only
    /// the open sky needs the weather, so a null world leaves an outdoor room at dusk lit instead
    /// of dark, and nothing else changes.
    /// </remarks>
    public static bool RoomIsDark(Room room, MudWorld? world)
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

        return world is not null && world.Sunlight is Sunlight.Dusk or Sunlight.Dark;
    }

    /// <summary>
    /// Whether a room is private for the moving character, matching
    /// <c>room_is_private</c> (<c>handler.c:2713</c>).
    /// </summary>
    /// <param name="character">Character trying to enter.</param>
    /// <param name="room">Destination room.</param>
    /// <returns><see langword="true"/> when entry is refused.</returns>
    /// <remarks>
    /// An owned room is private to everybody, its owner included: the source returns before it
    /// looks at who is asking. That is why <c>is_room_owner</c> sits beside this function and is
    /// called by nobody.
    /// </remarks>
    public static bool RoomIsPrivate(Character character, Room room)
    {
        if (!string.IsNullOrEmpty(room.Prototype.Owner))
        {
            return true;
        }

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
    /// (<c>handler.c:2748</c>).
    /// </summary>
    /// <param name="character">Character trying to see the room.</param>
    /// <param name="room">Room to test.</param>
    /// <returns><see langword="false"/> when the room refuses the character.</returns>
    /// <remarks>
    /// The clan clause is the last one, so a mortal who is not in the hall's clan is refused even
    /// when every flag test passed. Immortals are exempt, and clan zero is not a clan.
    /// </remarks>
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

        if ((room.Flags & RoomFlags.NewbiesOnly) != 0 && character.Level > 9 && !IsHero(character))
        {
            return false;
        }

        return IsImmortal(character)
            || room.Prototype.Clan == 0
            || character.Clan == room.Prototype.Clan;
    }

    /// <summary>
    /// Whether one character can see another, matching <c>can_see</c>
    /// (<c>handler.c:2779</c>).
    /// </summary>
    /// <param name="viewer">Character doing the looking.</param>
    /// <param name="target">Character being looked at.</param>
    /// <param name="world">
    /// World supplying the outdoor light phase, or null when the caller has none.
    /// </param>
    /// <param name="random">
    /// Generator for the sneak roll; <see cref="GameplayRandom.Shared"/> when the caller has none.
    /// </param>
    /// <returns><see langword="true"/> when the target is visible.</returns>
    /// <remarks>
    /// The sneak roll comes before the hide test because a sneaker can also be hidden, and the
    /// two are checked separately. It is a percentage against the sneaker's skill plus half again
    /// their dexterity, less twice the viewer's intelligence and the level gap scaled by three
    /// halves. A sneaker who is fighting is not sneaking, which is the source's own guard.
    /// </remarks>
    public static bool CanSee(Character viewer, Character target, MudWorld? world, Random? random = null)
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

        if ((target.AffectedBy & AffectedBy.Sneak) != 0
            && (viewer.AffectedBy & AffectedBy.DetectHidden) == 0
            && target.Fighting is null)
        {
            int chance = CombatMath.SkillPercent(target, CombatSkills.Sneak);
            chance += target.GetCurrentStat(Stats.Dexterity) * 3 / 2;
            chance -= viewer.GetCurrentStat(Stats.Intelligence) * 2;
            chance -= viewer.Level - (target.Level * 3 / 2);

            if (Roll.Percent(random ?? GameplayRandom.Shared) < chance)
            {
                return false;
            }
        }

        return (target.AffectedBy & AffectedBy.Hide) == 0
            || (viewer.AffectedBy & AffectedBy.DetectHidden) != 0
            || target.Fighting is not null;
    }

    /// <summary>
    /// Whether a character can see an object, following <c>can_see_obj</c>
    /// (<c>handler.c:2835</c>).
    /// </summary>
    /// <param name="viewer">Character doing the looking.</param>
    /// <param name="item">Object to test.</param>
    /// <param name="world">
    /// World supplying the outdoor light phase, or null when the caller has none.
    /// </param>
    /// <returns><see langword="true"/> when the object is visible.</returns>
    /// <remarks>
    /// <para>
    /// The order is the source's, and two of the clauses exist only because of it. An exit object
    /// is invisible to everybody, holylight included, because it stands in for a direction rather
    /// than for something lying on the floor. Blindness spares a potion, which is the one thing a
    /// blind character is allowed to reach for.
    /// </para>
    /// <para>
    /// The tail is what makes a torch worth carrying: a lit <c>ITEM_LIGHT</c> is visible in the
    /// dark, a glowing object is visible to anyone, and everything else in an unlit room needs
    /// infravision or a detect hidden spell to be seen at all.
    /// </para>
    /// </remarks>
    public static bool CanSeeObject(Character viewer, GameObject item, MudWorld? world = null)
    {
        if (item.ItemType == ItemTypes.Exit)
        {
            return false;
        }

        if (!viewer.IsNpc && HasPlayerFlag(viewer, PlayerFlags.HolyLight))
        {
            return true;
        }

        ExtraFlags flags = item.ExtraFlags;

        if ((flags & ExtraFlags.VisDeath) != 0)
        {
            return false;
        }

        if ((viewer.AffectedBy & AffectedBy.Blind) != 0
            && item.ItemType != ItemTypes.Potion)
        {
            return false;
        }

        if (item.ItemType == ItemTypes.Light
            && item.Value.Length > 2
            && item.Value[2] != 0)
        {
            return true;
        }

        if ((flags & ExtraFlags.Invis) != 0 && (viewer.AffectedBy & AffectedBy.DetectInvis) == 0)
        {
            return false;
        }

        if ((flags & ExtraFlags.Glow) != 0)
        {
            return true;
        }

        if ((flags & ExtraFlags.Dark) != 0 && (viewer.AffectedBy & AffectedBy.DetectHidden) == 0)
        {
            return false;
        }

        return viewer.InRoom is not Room room
            || !RoomIsDark(room, world)
            || (viewer.AffectedBy & AffectedBy.Infrared) != 0;
    }

    /// <summary>Reads a player bit out of the shared <c>act</c> word.</summary>
    private static bool HasPlayerFlag(Character character, PlayerFlags flag) =>
        ((ulong)character.Act & (ulong)flag) != 0;
}
