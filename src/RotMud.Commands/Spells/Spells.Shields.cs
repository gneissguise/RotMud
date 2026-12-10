// Ported from RoT 1.4 (rot14-src/src/magic2.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Spells;

/// <summary>
/// The three elemental shields: <c>ice shield</c>, <c>fire shield</c>, and <c>shock shield</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The three are one routine with three colours. Unlike the sanctuary shield they set a
/// <see cref="ShieldFlags"/> bit rather than an <c>AFF_*</c> one, so they live in
/// <c>shielded_by</c> and are read back by the reflection at the end of <c>one_hit</c>: whoever
/// strikes a shielded character takes elemental damage in return, unless they carry the same
/// shield themselves.
/// </para>
/// <para>
/// They are player-only in the source, which refuses an NPC target outright with
/// <c>You failed.</c> The level gate that once made a shield melt away above the hero level is
/// commented out in the source and stays out here.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary>Runs <c>spell_iceshield</c> from <c>magic2.c:490</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void IceShield(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        Guard(
            context,
            caster,
            victim,
            ShieldFlags.Ice,
            "You are already surrounded by an {Cicy{x shield.",
            "$N is already surrounded by an {Cicy{x shield.");

        Shield(
            context,
            skill,
            level,
            caster,
            victim,
            ShieldFlags.Ice,
            "You are surrounded by an {Cicy{x shield.",
            "$n is surrounded by an {Cicy{x shield.");
    }

    /// <summary>Runs <c>spell_fireshield</c> from <c>magic2.c:536</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void FireShield(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        Guard(
            context,
            caster,
            victim,
            ShieldFlags.Fire,
            "You are already surrounded by a {Rfirey{x shield.",
            "$N is already surrounded by a {Rfiery{x shield.");

        Shield(
            context,
            skill,
            level,
            caster,
            victim,
            ShieldFlags.Fire,
            "You are surrounded by a {Rfiery{x shield.",
            "$n is surrounded by a {Rfiery{x shield.");
    }

    /// <summary>Runs <c>spell_shockshield</c> from <c>magic2.c:584</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>The caster's own line says <c>field</c> where every other line says shield.</remarks>
    public static void ShockShield(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        Guard(
            context,
            caster,
            victim,
            ShieldFlags.Shock,
            "You are already surrounded in a {Bcrackling{x shield.",
            "$N is already surrounded by a {Bcrackling{x shield.");

        Shield(
            context,
            skill,
            level,
            caster,
            victim,
            ShieldFlags.Shock,
            "You are surrounded by a {Bcrackling{x field.",
            "$n is surrounded by a {Bcrackling{x shield.");
    }

    /// <summary>
    /// Refuses a target that already carries the shield, the guard all three open with.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="shield">Shield bit being asked for.</param>
    /// <param name="selfLine">Line to a caster who already has it.</param>
    /// <param name="otherLine">Line to a caster whose target already has it.</param>
    private static void Guard(
        in SpellContext context,
        Character caster,
        Character victim,
        ShieldFlags shield,
        string selfLine,
        string otherLine)
    {
        if ((victim.ShieldedBy & shield) == 0)
        {
            return;
        }

        if (ReferenceEquals(victim, caster))
        {
            SendToCharacter.WriteLine(context.For(caster), selfLine);
        }
        else
        {
            Act.Write(context.For(caster), otherLine, ActTarget.ToChar, victim);
        }
    }

    /// <summary>Applies one of the three shields, the body all three share.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="shield">Shield bit, which is also the bit the affect carries.</param>
    /// <param name="selfLine">Line to the target.</param>
    /// <param name="roomLine">Line to the room, whose <c>$n</c> is the target.</param>
    private static void Shield(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character victim,
        ShieldFlags shield,
        string selfLine,
        string roomLine)
    {
        if ((victim.ShieldedBy & shield) != 0)
        {
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Shields,
            Type = skill,
            Level = level,
            Duration = level / 6,
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = (ulong)shield,
        });

        SendToCharacter.WriteLine(context.For(victim), selfLine);
        Act.Write(context.For(victim), roomLine, ActTarget.ToRoom);
    }
}
