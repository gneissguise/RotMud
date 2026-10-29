// Ported from RoT 1.4 (ROT1_4Src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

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
/// Deferred: the pet half of <c>stop_follower</c>, which clears <c>ACT_PET</c> and starts a decay
/// timer, because the port has no pets yet.
/// </para>
/// </remarks>
public static class Followers
{
    /// <summary>
    /// Starts one character following another, the <c>add_follower</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="ch">Character that will follow.</param>
    /// <param name="master">Character being followed.</param>
    public static void Add(in CommandContext context, Character ch, Character master)
    {
        if (ch.Master is not null)
        {
            return;
        }

        ch.Master = master;
        ch.Leader = null;

        if (Visibility.CanSee(master, ch, context.World))
        {
            Act.Write(context.For(ch), "$n now follows you.", ActTarget.ToVictim, master);
        }

        Act.Write(context.For(ch), "You now follow $N.", ActTarget.ToChar, master);
    }

    /// <summary>
    /// Ends one character's following, the <c>stop_follower</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="ch">Character that stops following.</param>
    /// <remarks>
    /// A charmed follower loses the charm on the way out, which is what makes a
    /// <c>charm person</c> end when the master releases it rather than leaving the affect behind.
    /// </remarks>
    public static void Stop(in CommandContext context, Character ch)
    {
        if (ch.Master is not Character master)
        {
            return;
        }

        if ((ch.AffectedBy & AffectedBy.Charm) != 0)
        {
            ch.AffectedBy &= ~AffectedBy.Charm;
            AffectEngine.Strip(ch, SpellSlots.CharmPerson);
        }

        if (Visibility.CanSee(master, ch, context.World) && ch.InRoom is not null)
        {
            Act.Write(context.For(ch), "$n stops following you.", ActTarget.ToVictim, master);
            Act.Write(context.For(ch), "You stop following $N.", ActTarget.ToChar, master);
        }

        ch.Master = null;
        ch.Leader = null;
    }

    /// <summary>
    /// Releases everyone attached to a character, the <c>die_follower</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="ch">Character leaving play, dying, or refusing followers.</param>
    /// <remarks>
    /// Every character in the world is checked, because a follower can be in another room and
    /// still point at this character. A member of the character's group becomes its own leader,
    /// which is what the source's <c>fch-&gt;leader = fch</c> means: the group keeps its members
    /// but loses its head.
    /// </remarks>
    public static void Die(in CommandContext context, Character ch)
    {
        ArgumentNullException.ThrowIfNull(ch);

        if (ch.Master is not null)
        {
            Stop(context, ch);
        }

        ch.Leader = null;

        foreach (Character other in context.World.Characters)
        {
            if (ReferenceEquals(other.Master, ch))
            {
                Stop(context, other);
            }

            if (ReferenceEquals(other.Leader, ch))
            {
                other.Leader = other;
            }
        }
    }
}
