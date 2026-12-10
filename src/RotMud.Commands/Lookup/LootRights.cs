// Ported from RoT 1.4 (rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Lookup;

/// <summary>
/// The <c>can_loot</c> port from <c>act_obj.c:74</c>: who may open a player's corpse.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A corpse remembers the name of the player whose body it was and, for a clan kill, the name
/// of the killer. Both are text rather than references because either player may be offline
/// when the body is searched, and the rules are about the names on the body rather than about
/// who is connected.
/// </para>
/// <para>
/// The order of the exemptions is the source's: an immortal may always loot, a body with no
/// owner is free, then the owner, then the killer, then the owner's own loot flag, then the
/// owner's group.
/// </para>
/// </remarks>
public static class LootRights
{
    /// <summary>Whether a character may take from a container or corpse.</summary>
    /// <param name="actor">Character reaching in.</param>
    /// <param name="item">Corpse or container being searched.</param>
    /// <param name="world">World used to find the owner and killer by name.</param>
    /// <returns>Whether the take is allowed.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static bool CanLoot(Character actor, GameObject item, MudWorld world)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(world);

        if (actor.IsImmortal)
        {
            return true;
        }

        if (item.Owner.Length == 0)
        {
            return true;
        }

        Character? owner = FindByName(world, item.Owner);
        Character? killer = item.Killer.Length == 0 ? null : FindByName(world, item.Killer);

        if (owner is null)
        {
            return true;
        }

        if (string.Equals(actor.Name, owner.Name, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (killer is not null
            && string.Equals(actor.Name, killer.Name, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!owner.IsNpc && ((ulong)owner.Act & (ulong)PlayerFlags.CanLoot) != 0)
        {
            return true;
        }

        return CombatMath.IsSameGroup(actor, owner);
    }

    /// <summary>
    /// The <c>can_quest</c> port from <c>act_obj.c:4052</c>: whether a character may pick up
    /// another quest item.
    /// </summary>
    /// <param name="actor">Character reaching for the item.</param>
    /// <returns>Whether the take is allowed.</returns>
    /// <remarks>
    /// <para>
    /// One quest item at a time is the rule, and it is enforced by looking at what the character
    /// already carries rather than by a counter, so an item dropped and picked up again is still
    /// the same quest.
    /// </para>
    /// <para>
    /// The source's first test is <c>ch-&gt;desc == NULL</c>, which passes a mobile forced to run
    /// <c>get</c>. The port has no descriptor on the character, and every player command arrives
    /// down a session, so a mobile is the only case that can reach it.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    public static bool CanQuest(Character actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.IsNpc || actor.Level > Levels.Hero)
        {
            return true;
        }

        for (GameObject? item = actor.Carrying; item is not null; item = item.NextContent)
        {
            if ((item.ExtraFlags & ExtraFlags.Quest) != 0)
            {
                return false;
            }
        }

        return true;
    }

    private static Character? FindByName(MudWorld world, string name)
    {
        foreach (Character character in world.Characters)
        {
            if (string.Equals(character.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return character;
            }
        }

        return null;
    }
}
