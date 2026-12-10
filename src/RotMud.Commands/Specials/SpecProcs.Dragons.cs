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
    /// The shared body of the four aimed breaths, the source's <c>dragon</c>: find whoever is
    /// fighting the mobile, then breathe.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="spell">Breath weapon to breathe.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool Dragon(in SpecContext context, int spell)
    {
        Character actor = context.Mobile;

        if (actor.Position != Positions.Fighting)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = actor.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other.Fighting, actor) && Roll.Bits(context.Random, 3) == 0)
            {
                victim = other;
                break;
            }
        }

        if (victim is null || IsStunned(actor))
        {
            return false;
        }

        context.Cast(spell, victim);
        return true;
    }

    /// <summary>Runs <c>spec_breath_any</c>: a dragon that has to choose.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a breath happened.</returns>
    private static bool BreathAny(in SpecContext context)
    {
        if (context.Mobile.Position != Positions.Fighting)
        {
            return false;
        }

        return Roll.Bits(context.Random, 3) switch
        {
            0 => BreathFire(context),
            1 or 2 => BreathLightning(context),
            3 => BreathGas(context),
            4 => BreathAcid(context),
            _ => BreathFrost(context),
        };
    }

    /// <summary>Runs <c>spec_breath_acid</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathAcid(in SpecContext context) => Dragon(context, SpellSlots.AcidBreath);

    /// <summary>Runs <c>spec_breath_fire</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathFire(in SpecContext context) => Dragon(context, SpellSlots.FireBreath);

    /// <summary>Runs <c>spec_breath_frost</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathFrost(in SpecContext context) => Dragon(context, SpellSlots.FrostBreath);

    /// <summary>Runs <c>spec_breath_lightning</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathLightning(in SpecContext context) => Dragon(context, SpellSlots.LightningBreath);

    /// <summary>
    /// Runs <c>spec_breath_gas</c>, which is the one breath with no aim: the cloud fills the
    /// room and the mobile's own allies breathe it.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathGas(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (actor.Position != Positions.Fighting || IsStunned(actor))
        {
            return false;
        }

        context.Cast(SpellSlots.GasBreath, null);
        return true;
    }
}
