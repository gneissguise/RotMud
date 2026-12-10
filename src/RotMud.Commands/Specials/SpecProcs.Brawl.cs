// Ported from RoT 1.4 (rot14-src/src/special.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using SpellBook = RotMud.Commands.Spells.Spells;
using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Specials;

/// <summary>
/// The twenty five mobile special procedures of <c>special.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A procedure is offered the mobile once per <c>PULSE_MOBILE</c>, after the charmed and
/// empty-area checks and before the scavenge and wander rolls, and answers whether the mobile
/// is done for the pulse. Returning true is what stops a dragon from wandering off mid-fight:
/// the breath itself does not touch the mobile's position.
/// </para>
/// <para>
/// The families are as the source wrote them. Six breed of dragon share one body
/// (<see cref="Dragon"/>) and five casters share one shape (pick a roll, pick a spell, mind the
/// level floor). The rest are one-off oddities: a mayor walking a hard-coded route, a dog
/// relieving itself, a troll and an ogre goading each other into a brawl.
/// </para>
/// </remarks>
public static partial class SpecProcs
{
    /// <summary>
    /// The <c>spec_boaz</c> routine: a shopping trip out of a bad situation comedy, which does
    /// nothing at all unless one of two rolls lands and only ever talks.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the hour was spent.</returns>
    private static bool Boaz(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (!IsFree(actor))
        {
            return false;
        }

        bool found = false;
        Character? victim = null;
        int count = 0;

        for (Character? other = actor.InRoom!.People; other is not null; other = other.NextInRoom)
        {
            if (!other.IsNpc)
            {
                found = true;
            }

            if (!other.IsNpc || ReferenceEquals(other, actor))
            {
                continue;
            }

            if (other.Prototype?.Vnum == ClaytonVnum)
            {
                if (Roll.Range(context.Random, 0, count) == 0)
                {
                    victim = other;
                }

                count++;
            }
        }

        if (!found || victim is null)
        {
            return false;
        }

        // The first switch assigns the word "blank" rather than a line, and its only effect is
        // to abandon the procedure on seven rolls out of ten. Kept as the gate it is.
        if (Roll.Range(context.Random, 0, 9) is not (2 or 5))
        {
            return false;
        }

        switch (Roll.Range(context.Random, 0, 9))
        {
            case 0:
                Act.Write(context.Commands, "$n yells '{aLeave me alone!{x'", ActTarget.ToAll, victim);
                break;

            case 1:
                Act.Write(context.Commands, "With a scream of rage, $n attacks $N.", ActTarget.ToAll, victim);
                break;

            case 2:
                Act.Write(context.Commands, "$n shouts '{aStop that! Stop that!{x' and attacks.", ActTarget.ToAll, victim);
                break;

            case 4:
                Act.Write(context.Commands, "$n snorts a line of cocaine.", ActTarget.ToAll, victim);
                break;

            case 5:
                Act.Write(context.Commands, "$n yells '{aGet out!{x'", ActTarget.ToAll, victim);
                break;

            case 6:
                Act.Write(context.Commands, "$n shouts '{aLeave mommy alone, you little shit!{x'", ActTarget.ToAll, victim);
                break;

            case 7:
                Act.Write(context.Commands, "$n lights up another cigarette.", ActTarget.ToAll, victim);
                break;

            default:
                break;
        }

        switch (Roll.Range(context.Random, 0, 8))
        {
            case 0:
                Act.Write(
                    context.Commands,
                    "$n yanks $N up by the arm and throws him through the door.",
                    ActTarget.ToAll,
                    victim);
                break;

            case 1:
                Act.Write(context.Commands, "$n slaps $N across the face.", ActTarget.ToAll, victim);
                break;

            case 3:
                Act.Write(context.Commands, "$n throws $N onto the couch.", ActTarget.ToAll, victim);
                break;

            case 5:
                Act.Write(context.Commands, "$n spanks $N.", ActTarget.ToAll, victim);
                break;

            case 6:
                Act.Write(context.Commands, "$n sits down and ignores $N.", ActTarget.ToAll, victim);
                break;

            default:
                break;
        }

        switch (Roll.Range(context.Random, 0, 6))
        {
            case 0:
                Act.Write(context.Commands, "$N screams at $n.", ActTarget.ToAll, victim);
                break;

            case 1:
                Act.Write(context.Commands, "$N screams in pain.", ActTarget.ToAll, victim);
                break;

            case 2:
                Act.Write(context.Commands, "$N lies down and cries.", ActTarget.ToAll, victim);
                break;

            case 3:
                Act.Write(context.Commands, "$N steals his mommy's cigarettes.", ActTarget.ToAll, victim);
                break;

            case 4:
                Act.Write(context.Commands, "$N screams in agony!", ActTarget.ToAll, victim);
                break;

            case 5:
                Act.Write(context.Commands, "$N starts wailing at the top of his lungs.", ActTarget.ToAll, victim);
                break;

            case 6:
                Act.Write(
                    context.Commands,
                    "$N runs to you to get away from his mommy.",
                    ActTarget.ToAll,
                    victim);
                break;

            default:
                break;
        }

        return true;
    }

    /// <summary>Runs <c>spec_troll_member</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a brawl started.</returns>
    private static bool TrollMember(in SpecContext context) =>
        Member(
            context,
            OgreGroup,
            "With a scream of rage, $n attacks $N.",
            "$n says '{aWhat's slimy Ogre trash like you doing around here?{x'");

    /// <summary>Runs <c>spec_ogre_member</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a brawl started.</returns>
    /// <remarks>
    /// The source's case 1 carries a stray closing apostrophe, so the room reads
    /// <c>... attacks you.'</c>. Kept, because it is what a player sees.
    /// </remarks>
    private static bool OgreMember(in SpecContext context) =>
        Member(
            context,
            TrollGroup,
            "With a scream of rage, $n attacks $N.'",
            "$n says '{aWhat's Troll filth like you doing around here?{x'");

    /// <summary>
    /// The shared body of the troll and the ogre, which differ only in which group they hate
    /// and in two of the seven lines.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="enemyGroup">Group number the mobile picks a fight with.</param>
    /// <param name="scream">Second line of the seven.</param>
    /// <param name="taunt">Third line of the seven.</param>
    /// <returns>Whether a brawl started.</returns>
    private static bool Member(in SpecContext context, int enemyGroup, string scream, string taunt)
    {
        Character actor = context.Mobile;

        if (!IsFree(actor))
        {
            return false;
        }

        Character? victim = null;
        int count = 0;

        for (Character? other = actor.InRoom!.People; other is not null; other = other.NextInRoom)
        {
            if (!other.IsNpc || ReferenceEquals(other, actor))
            {
                continue;
            }

            // The watch is standing right there, so nobody starts anything.
            if (other.Prototype?.Vnum == PatrolmanVnum)
            {
                return false;
            }

            if (other.Prototype?.Group == enemyGroup
                && actor.Level > other.Level - 2
                && !context.Fight.IsSafe(actor, other))
            {
                if (Roll.Range(context.Random, 0, count) == 0)
                {
                    victim = other;
                }

                count++;
            }
        }

        if (victim is null)
        {
            return false;
        }

        switch (Roll.Range(context.Random, 0, 6))
        {
            case 0:
                Act.Write(
                    context.Commands,
                    "$n yells '{aI've been looking for you, punk!{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 1:
                Act.Write(context.Commands, scream, ActTarget.ToAll, victim);
                break;

            case 2:
                Act.Write(context.Commands, taunt, ActTarget.ToAll, victim);
                break;

            case 3:
                Act.Write(
                    context.Commands,
                    "$n cracks his knuckles and says '{SDo ya feel lucky?{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 4:
                Act.Write(
                    context.Commands,
                    "$n says '{aThere's no cops to save you this time!{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 5:
                Act.Write(context.Commands, "$n says '{aTime to join your brother, spud.{x'", ActTarget.ToAll, victim);
                break;

            case 6:
                Act.Write(context.Commands, "$n says '{aLet's rock.{x'", ActTarget.ToAll, victim);
                break;

            default:
                break;
        }

        Brawl(context, victim);
        return true;
    }
}
