// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Serialization;

namespace RotMud.Commands.Comm;

/// <summary>
/// The follower plumbing behind <c>follow</c>, <c>order</c>, and <c>nofollow</c>: the
/// <c>add_follower</c>, <c>stop_follower</c>, and <c>die_follower</c> ports from
/// <c>act_comm.c:2734</c>.
/// </summary>
/// <remarks>
/// <para>
/// A follower points at its master through <see cref="Character.Master"/>; a group member points
/// at its leader through <see cref="Character.Leader"/>. They are different links, which is why
/// following somebody does not put you in their group and joining a group does not make you
/// follow them. ROT combines the two only in that <c>group</c> demands you are not following
/// anyone else first.
/// </para>
/// <para>
/// The pet half of <c>stop_follower</c> lives here too, with <c>nuke_pets</c> and the record
/// that rebuilds a pet on the next login.
/// </para>
/// </remarks>
public static class Followers
{
    /// <summary>
    /// Starts one character following another, the <c>add_follower</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character that will follow.</param>
    /// <param name="master">Character being followed.</param>
    public static void Add(in CommandContext context, Character actor, Character master)
    {
        if (actor.Master is not null)
        {
            return;
        }

        actor.Master = master;
        actor.Leader = null;

        if (Visibility.CanSee(master, actor, context.World))
        {
            Act.Write(context.For(actor), "$n now follows you.", ActTarget.ToVictim, master);
        }

        Act.Write(context.For(actor), "You now follow $N.", ActTarget.ToChar, master);
    }

    /// <summary>
    /// Ends one character's following, the <c>stop_follower</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character that stops following.</param>
    /// <remarks>
    /// <para>
    /// A charmed follower loses the charm on the way out, which is what makes a
    /// <c>charm person</c> end when the master releases it rather than leaving the affect behind.
    /// </para>
    /// <para>
    /// A pet loses <c>ACT_PET</c> instead, and is stamped with the dust timer from 2.76, so an
    /// abandoned pet fades away over the next few hours rather than standing in the world for
    /// ever.
    /// </para>
    /// </remarks>
    public static void Stop(in CommandContext context, Character actor)
    {
        if (actor.Master is not Character master)
        {
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0)
        {
            actor.AffectedBy &= ~AffectedBy.Charm;
            AffectEngine.Strip(actor, SpellSlots.CharmPerson);
        }

        if (actor.IsNpc && (actor.Act & ActFlags.Pet) != 0)
        {
            actor.Act &= ~ActFlags.Pet;
            actor.Timer = 0;
            actor.Hastimer = true;
        }

        if (Visibility.CanSee(master, actor, context.World) && actor.InRoom is not null)
        {
            Act.Write(context.For(actor), "$n stops following you.", ActTarget.ToVictim, master);
            Act.Write(context.For(actor), "You stop following $N.", ActTarget.ToChar, master);
        }

        if (ReferenceEquals(master.Pet, actor))
        {
            master.Pet = null;
        }

        actor.Master = null;
        actor.Leader = null;
    }

    /// <summary>
    /// Destroys a character's pet, the <c>nuke_pets</c> port from <c>act_comm.c:2775</c>.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character whose pet is destroyed.</param>
    /// <remarks>
    /// The source calls this from <c>extract_char</c>, so a pet dies with its owner at logout,
    /// and from <c>remove_obj</c> when a demon stone comes off. It is a no-op for a character
    /// with no pet, which is why both call sites run it unconditionally.
    /// </remarks>
    public static void NukePet(in CommandContext context, Character actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.Pet is not Character pet)
        {
            return;
        }

        Stop(context.For(pet), pet);

        if (pet.InRoom is not null)
        {
            Act.Write(context.For(actor), "$N slowly fades away.", ActTarget.ToNotVictim, pet);
        }

        Extract(context, pet);
        actor.Pet = null;
    }

    /// <summary>
    /// Rebuilds a pet from a save document, the <c>fread_pet</c> section.
    /// </summary>
    /// <param name="context">Command context of the owner.</param>
    /// <param name="owner">Character the pet belongs to.</param>
    /// <param name="vnum">Mobile prototype to clone.</param>
    /// <param name="saved">The pet's stored body.</param>
    /// <returns>The restored pet, or null when the prototype is gone.</returns>
    /// <remarks>
    /// ROT 1.4 writes the record but never reads it back into the world: <c>fread_pet</c>
    /// creates the mobile and leaves it in no room, pointing at nothing. The port completes
    /// the intent, because a pet that silently evaporates on every login is a bug rather than
    /// a rule. Two details are the source's own: the position is coerced out of the fighting
    /// slot, which is what <c>fwrite_pet</c>'s always-true assignment effectively does, and a
    /// prototype the world no longer loads costs the player the pet rather than the login.
    /// </remarks>
    public static Character? RestorePet(
        in CommandContext context,
        Character owner,
        int vnum,
        CharacterSaveData saved)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(saved);

        if (context.World.GetMobilePrototype(vnum) is not MobileData prototype
            || owner.InRoom is not Room room)
        {
            return null;
        }

        Character pet = Character.FromPrototype(prototype, context.World.NewCharacterId(), context.Generator);

        saved.ApplyTo(pet);
        pet.Act |= ActFlags.Pet;
        pet.AffectedBy |= AffectedBy.Charm;

        if (pet.Position == Positions.Fighting)
        {
            pet.Position = Positions.Standing;
        }

        context.World.AddCharacter(pet);
        room.AddCharacter(pet);

        Followers.Add(context.For(pet), pet, owner);
        pet.Leader = owner;
        owner.Pet = pet;

        return pet;
    }

    /// <summary>Removes a pet from the world with everything it carried.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="pet">Pet to remove.</param>
    private static void Extract(in CommandContext context, Character pet)
    {
        pet.LeaveRoom();
        context.World.RemoveCharacter(pet);

        while (pet.Carrying is GameObject item)
        {
            pet.RemoveCarried(item);
            item.Detach();
            context.World.RemoveGameObject(item);
        }
    }

    /// <summary>
    /// Releases everyone attached to a character, the <c>die_follower</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character leaving play, dying, or refusing followers.</param>
    /// <remarks>
    /// Every character in the world is checked, because a follower can be in another room and
    /// still point at this character. A member of the character's group becomes its own leader,
    /// which is what the source's <c>fch-&gt;leader = fch</c> means: the group keeps its members
    /// but loses its head.
    /// </remarks>
    public static void Die(in CommandContext context, Character actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.Master is not null)
        {
            Stop(context, actor);
        }

        actor.Leader = null;

        foreach (Character other in context.World.Characters)
        {
            if (ReferenceEquals(other.Master, actor))
            {
                Stop(context, other);
            }

            if (ReferenceEquals(other.Leader, actor))
            {
                other.Leader = other;
            }
        }
    }
}
