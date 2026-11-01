// Ported from RoT 1.4 (ROT1_4Src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Commands.Spells;

/// <summary>
/// The <c>do_cast</c> port from <c>magic.c:307</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Kept: the two word syntax, the stunned refusal, the knowledge check through the table, the
/// position refusal, the mana formula with its fifty point first level, the six target kinds
/// this slice needs, the safe-target refusal, the charmed-follower refusal, the mana check,
/// the incantation, the lag, the concentration roll with its half mana loss, the cast itself
/// with the reduced level a non-mana class suffers, and the retaliation when an offensive spell
/// lands.
/// </para>
/// <para>
/// Deferred: <c>TAR_OBJ_TRAN</c> and its carry checks, the "socket" check that stops two
/// characters on one connection from spelling each other, the object branches of the spells
/// themselves, <c>obj_cast_spell</c> for magical objects, and <c>check_improve</c>. Every row of
/// the source's table that names a routine now has one, but <c>transport</c> targets
/// <c>TAR_OBJ_TRAN</c>, so it stays unreachable from this verb exactly as it is in the source,
/// where no verb resolves that target kind either.
/// </para>
/// </remarks>
public static class CastCommand
{
    /// <summary>Learning multiplier for a spell that was cast, or that slipped away.</summary>
    private const int SpellImproveMultiplier = 1;

    /// <summary>Runs <c>cast</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Spell name and optional target.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (ch.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> first = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> targetName = ArgumentReader.Word(rest, out _);

        if (first.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Cast which what where?");
            return;
        }

        if (ch.Vitals.Stun > 0)
        {
            SendToCharacter.WriteLine(context, "You're still a little woozy.");
            return;
        }

        int skill = SkillTable.FindSpell(first, ch);

        if (skill < 0
            || ch.Level < SkillTable.LevelOf(skill, ch.Class)
            || ch.GetLearned(skill) == 0)
        {
            SendToCharacter.WriteLine(context, "You don't know any spells of that name.");
            return;
        }

        if (ch.Position < SkillTable.MinimumPositionOf(skill))
        {
            SendToCharacter.WriteLine(context, "You can't concentrate enough.");
            return;
        }

        int mana = SpellSave.ManaCost(
            SkillTable.MinimumManaOf(skill),
            ch.Level,
            SkillTable.LevelOf(skill, ch.Class));

        Fight fight = new(context.World, context.Sink, context.Generator);
        SpellContext spell = new(context.World, context.Sink, context.Generator, fight, rest.ToString());

        Character? victim;
        GameObject? item;
        int target;

        switch (SkillTable.TargetOf(skill))
        {
            case SpellTargets.Ignore:
                victim = null;
                item = null;
                target = SpellTargetKind.None;
                break;

            case SpellTargets.CharOffensive:
                if (targetName.IsEmpty)
                {
                    if (ch.Fighting is null)
                    {
                        SendToCharacter.WriteLine(context, "Cast the spell on whom?");
                        return;
                    }

                    victim = ch.Fighting;
                }
                else
                {
                    victim = RoomSearch.FindCharacter(context, ch.InRoom, targetName);

                    if (victim is null)
                    {
                        SendToCharacter.WriteLine(context, "They aren't here.");
                        return;
                    }
                }

                if (fight.IsSafe(ch, victim) && !ReferenceEquals(victim, ch))
                {
                    SendToCharacter.WriteLine(context, "Not on that target.");
                    return;
                }

                if ((ch.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(ch.Master, victim))
                {
                    SendToCharacter.WriteLine(context, "You can't do that on your own follower.");
                    return;
                }

                item = null;
                target = SpellTargetKind.Character;
                break;

            case SpellTargets.CharDefensive:
                if (targetName.IsEmpty)
                {
                    victim = ch;
                }
                else
                {
                    victim = RoomSearch.FindCharacter(context, ch.InRoom, targetName);

                    if (victim is null)
                    {
                        SendToCharacter.WriteLine(context, "They aren't here.");
                        return;
                    }
                }

                item = null;
                target = SpellTargetKind.Character;
                break;

            case SpellTargets.CharSelf:
                if (!targetName.IsEmpty && !KeywordResolver.IsName(targetName, ch.Name))
                {
                    SendToCharacter.WriteLine(context, "You cannot cast this spell on another.");
                    return;
                }

                victim = ch;
                item = null;
                target = SpellTargetKind.Character;
                break;

            case SpellTargets.ObjectInventory:
                if (targetName.IsEmpty)
                {
                    SendToCharacter.WriteLine(context, "What should the spell be cast upon?");
                    return;
                }

                item = ObjectSearch.FindCarried(ch, targetName);

                if (item is null)
                {
                    SendToCharacter.WriteLine(context, "You are not carrying that.");
                    return;
                }

                victim = null;
                target = SpellTargetKind.Object;
                break;

            case SpellTargets.ObjectOrCharDefensive:
                if (targetName.IsEmpty)
                {
                    victim = ch;
                    item = null;
                    target = SpellTargetKind.Character;
                    break;
                }

                victim = RoomSearch.FindCharacter(context, ch.InRoom, targetName);
                item = victim is null ? ObjectSearch.FindCarried(ch, targetName) : null;

                if (victim is null && item is null)
                {
                    SendToCharacter.WriteLine(context, "You don't see that here.");
                    return;
                }

                target = victim is null ? SpellTargetKind.Object : SpellTargetKind.Character;
                break;

            case SpellTargets.ObjectOrCharOffensive:
                victim = null;
                target = SpellTargetKind.None;

                if (targetName.IsEmpty)
                {
                    if (ch.Fighting is null)
                    {
                        SendToCharacter.WriteLine(context, "Cast the spell on whom or what?");
                        return;
                    }

                    victim = ch.Fighting;
                    target = SpellTargetKind.Character;
                }
                else if (RoomSearch.FindCharacter(context, ch.InRoom, targetName) is Character found)
                {
                    victim = found;
                    target = SpellTargetKind.Character;
                }

                if (target == SpellTargetKind.Character && victim is not null)
                {
                    if (fight.IsSafe(ch, victim) && !ReferenceEquals(victim, ch))
                    {
                        SendToCharacter.WriteLine(context, "Not on that target.");
                        return;
                    }

                    if ((ch.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(ch.Master, victim))
                    {
                        SendToCharacter.WriteLine(context, "You can't do that on your own follower.");
                        return;
                    }

                    item = null;
                    break;
                }

                item = ObjectSearch.FindHere(ch, targetName);

                if (item is null)
                {
                    SendToCharacter.WriteLine(context, "You don't see that here.");
                    return;
                }

                victim = null;
                target = SpellTargetKind.Object;
                break;

            default:
                SendToCharacter.WriteLine(context, "That spell is not available yet.");
                return;
        }

        if (ch.Vitals.Mana < mana)
        {
            SendToCharacter.WriteLine(context, "You don't have enough mana.");
            return;
        }

        if (Spells.Find(skill) is not SpellRoutine routine)
        {
            SendToCharacter.WriteLine(context, "That spell is not available yet.");
            return;
        }

        SaySpell.Announce(spell, skill, ch);

        ch.Wait = Math.Max(ch.Wait, SkillTable.BeatsOf(skill));

        if (Roll.Percent(context.Generator) > CombatMath.SkillPercent(ch, skill))
        {
            SendToCharacter.WriteLine(context, "You lost your concentration.");
            SkillImprove.Check(context, ch, skill, false, SpellImproveMultiplier);
            ch.Vitals.Mana = (short)Math.Max(0, ch.Vitals.Mana - (mana / 2));
            return;
        }

        ch.Vitals.Mana = (short)Math.Max(0, ch.Vitals.Mana - mana);

        int level = ClassTable.GainsMana(ch.Class) ? ch.Level : 3 * ch.Level / 4;

        routine(in spell, skill, level, ch, victim, item);
        SkillImprove.Check(context, ch, skill, true, SpellImproveMultiplier);

        // A spell that moved strength can leave the caster's weapon too heavy, which is the
        // check affect_modify runs after every affect it applies.
        WeaponCheck.DropIfTooHeavy(context, ch);

        Retaliate(context, fight, skill, ch, victim, target);
    }

    /// <summary>
    /// The tail of <c>do_cast</c>: an offensive spell that lands starts a fight if the victim
    /// was not in one.
    /// </summary>
    internal static void Retaliate(
        in CommandContext context,
        Fight fight,
        int skill,
        Character ch,
        Character? victim,
        int target)
    {
        if (victim is null || ReferenceEquals(victim, ch) || ReferenceEquals(victim.Master, ch))
        {
            return;
        }

        bool offensive = SkillTable.TargetOf(skill) == SpellTargets.CharOffensive
            || (SkillTable.TargetOf(skill) == SpellTargets.ObjectOrCharOffensive
                && target == SpellTargetKind.Character);

        if (!offensive || victim.Fighting is not null)
        {
            return;
        }

        _ = context;
        fight.MultiHit(victim, ch, AttackTable.TypeUndefined);
    }
}
