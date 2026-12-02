// Ported from RoT 1.4 (rot14-src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;

namespace RotMud.Commands.Spells;

/// <summary>
/// <c>obj_cast_spell</c> from <c>magic.c:747</c>: the spell a scroll, staff, or wand fires, with
/// the target resolved from the spell's own target kind rather than from what the player typed.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The difference from <c>cast</c> is where the defaults come from. A player who types a spell
/// chooses a target; an item's spell chooses one: an offensive spell falls back to whatever the
/// wielder is fighting, a defensive one to the wielder, and an object spell needs the object the
/// wielder named. A character who has nothing to aim at is told `You can't do that.` and the
/// charge is still spent, which is the source's behaviour and the reason a fumbled wand is
/// expensive.
/// </para>
/// <para>
/// A spell cast from an item ignores the safe-room refusal in exactly the same way a cast one
/// does not: the check is still made, and it still stops the spell.
/// </para>
/// </remarks>
public static class ObjCast
{
    /// <summary>Refusal when the spell has no reachable target.</summary>
    public const string NoTarget = "You can't do that.";

    /// <summary>Refusal when the target is protected by a safe room.</summary>
    public const string Protected = "Something isn't right...";

    /// <summary>
    /// Fires one spell from an item.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot the item stored.</param>
    /// <param name="level">Level the item casts at, its <c>value[0]</c>.</param>
    /// <param name="caster">Character holding the item.</param>
    /// <param name="victim">Character the player named, if any.</param>
    /// <param name="item">Object the player named, if any.</param>
    public static void Cast(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? item)
    {
        if (skill <= 0 || Spells.Find(skill) is not SpellRoutine routine)
        {
            return;
        }

        // Only a wielder already in a fight pays the spell's lag for the item's spell.
        if (caster.Fighting is not null)
        {
            caster.Wait = Math.Max(caster.Wait, SkillTable.BeatsOf(skill));
        }

        switch (SkillTable.TargetOf(skill))
        {
            case SpellTargets.Ignore:
                victim = null;
                item = null;
                break;

            case SpellTargets.CharOffensive:
                victim ??= caster.Fighting;

                if (victim is null)
                {
                    SendToCharacter.WriteLine(context.For(caster), NoTarget);
                    return;
                }

                if (context.Fight.IsSafe(caster, victim) && !ReferenceEquals(caster, victim))
                {
                    SendToCharacter.WriteLine(context.For(caster), Protected);
                    return;
                }

                item = null;
                break;

            case SpellTargets.CharDefensive:
            case SpellTargets.CharSelf:
                victim ??= caster;
                item = null;
                break;

            case SpellTargets.ObjectInventory:
                if (item is null)
                {
                    SendToCharacter.WriteLine(context.For(caster), NoTarget);
                    return;
                }

                victim = null;
                break;

            case SpellTargets.ObjectOrCharOffensive:
                if (victim is null && item is null)
                {
                    victim = caster.Fighting;

                    if (victim is null)
                    {
                        SendToCharacter.WriteLine(context.For(caster), NoTarget);
                        return;
                    }
                }

                if (victim is not null)
                {
                    if (context.Fight.IsSafe(caster, victim) && !ReferenceEquals(caster, victim))
                    {
                        // The source's own spelling, kept so the line matches upstream.
                        SendToCharacter.WriteLine(context.For(caster), "Somehting isn't right...");
                        return;
                    }

                    item = null;
                }

                break;

            case SpellTargets.ObjectOrCharDefensive:
                if (victim is null && item is null)
                {
                    victim = caster;
                }
                else if (victim is not null)
                {
                    item = null;
                }

                break;

            default:
                // TAR_OBJ_TRAN and anything else the source does not handle here.
                return;
        }

        routine(in context, skill, level, caster, victim, item);

        CastCommand.Retaliate(
            context.For(caster),
            context.Fight,
            skill,
            caster,
            victim,
            victim is null ? SpellTargetKind.Object : SpellTargetKind.Character);
    }
}
