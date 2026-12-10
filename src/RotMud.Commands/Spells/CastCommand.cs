// Ported from RoT 1.4 (rot14-src/src/magic.c).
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
/// position refusal, the mana formula with its fifty point first level together with the flat
/// one point price <c>restore mana</c> is given whatever the formula says, the seven target
/// kinds, the safe-target refusal, the charmed-follower refusal, the mana check, the incantation,
/// the lag, the concentration roll with its half mana loss, the cast itself with the reduced
/// level a non-mana class suffers, and the retaliation when an offensive spell lands.
/// </para>
/// <para>
/// A skill rather than a spell is a cast that happens and does nothing: the source spends the
/// mana, charges the lag, and runs the roll before <c>spell_null</c> answers, so the port keeps
/// that order and prints the placeholder's own line instead of refusing up front.
/// </para>
/// <para>
/// <c>TAR_OBJ_TRAN</c> is the one kind that never reaches a spell routine, because the source
/// carries its whole hand-off in the target switch: <c>do_cast</c> resolves the object and the
/// recipient, runs the carry checks, and moves the piece itself, which is why <c>spell_transport</c>
/// is a bare <c>return</c> in the same file. <see cref="Transport"/> answers for both. Its one
/// gap is the same-socket refusal, which compares the address two players connected from: the
/// transport owns that address, so the check runs when a directory is present and is skipped
/// rather than guessed when one is not, which is the unit test and REPL case.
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
        Character actor = context.Character;

        if (actor.IsNpc)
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

        if (actor.Vitals.Stun > 0)
        {
            SendToCharacter.WriteLine(context, "You're still a little woozy.");
            return;
        }

        int skill = SkillTable.FindSpell(first, actor);

        if (skill < 0
            || actor.Level < SkillTable.LevelOf(skill, actor.Class)
            || actor.GetLearned(skill) == 0)
        {
            SendToCharacter.WriteLine(context, "You don't know any spells of that name.");
            return;
        }

        if (actor.Position < SkillTable.MinimumPositionOf(skill))
        {
            SendToCharacter.WriteLine(context, "You can't concentrate enough.");
            return;
        }

        int mana = SpellSave.ManaCost(
            SkillTable.MinimumManaOf(skill),
            actor.Level,
            SkillTable.LevelOf(skill, actor.Class));

        // do_cast gives one row a flat price whatever the ladder worked out (magic.c:363):
        // restore mana costs a single point, which is what makes an immortal's refill cheap at
        // every level above the one the spell is learned at.
        if (skill == SpellSlots.RestoreMana)
        {
            mana = 1;
        }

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
                    if (actor.Fighting is null)
                    {
                        SendToCharacter.WriteLine(context, "Cast the spell on whom?");
                        return;
                    }

                    victim = actor.Fighting;
                }
                else
                {
                    victim = RoomSearch.FindCharacter(context, actor.InRoom, targetName, includeSelf: true);

                    if (victim is null)
                    {
                        SendToCharacter.WriteLine(context, "They aren't here.");
                        return;
                    }
                }

                if (fight.IsSafe(actor, victim) && !ReferenceEquals(victim, actor))
                {
                    SendToCharacter.WriteLine(context, "Not on that target.");
                    return;
                }

                if ((actor.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(actor.Master, victim))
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
                    victim = actor;
                }
                else
                {
                    victim = RoomSearch.FindCharacter(context, actor.InRoom, targetName, includeSelf: true);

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
                if (!targetName.IsEmpty && !KeywordResolver.IsName(targetName, actor.Name))
                {
                    SendToCharacter.WriteLine(context, "You cannot cast this spell on another.");
                    return;
                }

                victim = actor;
                item = null;
                target = SpellTargetKind.Character;
                break;

            case SpellTargets.ObjectInventory:
                if (targetName.IsEmpty)
                {
                    SendToCharacter.WriteLine(context, "What should the spell be cast upon?");
                    return;
                }

                item = ObjectSearch.FindCarriedUnworn(actor, targetName);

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
                    victim = actor;
                    item = null;
                    target = SpellTargetKind.Character;
                    break;
                }

                victim = RoomSearch.FindCharacter(context, actor.InRoom, targetName, includeSelf: true);
                item = victim is null ? ObjectSearch.FindCarriedUnworn(actor, targetName) : null;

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
                    if (actor.Fighting is null)
                    {
                        SendToCharacter.WriteLine(context, "Cast the spell on whom or what?");
                        return;
                    }

                    victim = actor.Fighting;
                    target = SpellTargetKind.Character;
                }
                else if (RoomSearch.FindCharacter(context, actor.InRoom, targetName, includeSelf: true) is Character found)
                {
                    victim = found;
                    target = SpellTargetKind.Character;
                }

                if (target == SpellTargetKind.Character && victim is not null)
                {
                    if (fight.IsSafe(actor, victim) && !ReferenceEquals(victim, actor))
                    {
                        SendToCharacter.WriteLine(context, "Not on that target.");
                        return;
                    }

                    if ((actor.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(actor.Master, victim))
                    {
                        SendToCharacter.WriteLine(context, "You can't do that on your own follower.");
                        return;
                    }

                    item = null;
                    break;
                }

                item = ObjectSearch.FindHere(actor, targetName);

                if (item is null)
                {
                    SendToCharacter.WriteLine(context, "You don't see that here.");
                    return;
                }

                victim = null;
                target = SpellTargetKind.Object;
                break;

            case SpellTargets.ObjectTransport:
                Transport(context, actor, skill, mana, rest);
                return;

            default:
                // The source answers a bug() and returns for a target kind it does not know,
                // and every TAR_* the table holds is resolved above, so this is silent.
                return;
        }

        if (actor.Vitals.Mana < mana)
        {
            SendToCharacter.WriteLine(context, "You don't have enough mana.");
            return;
        }

        SaySpell.Announce(spell, skill, actor);

        actor.Wait = Math.Max(actor.Wait, SkillTable.BeatsOf(skill));

        if (Roll.Percent(context.Generator) > CombatMath.SkillPercent(actor, skill))
        {
            SendToCharacter.WriteLine(context, "You lost your concentration.");
            SkillImprove.Check(context, actor, skill, false, SpellImproveMultiplier);
            actor.Vitals.Mana = (short)Math.Max(0, actor.Vitals.Mana - (mana / 2));
            return;
        }

        actor.Vitals.Mana = (short)Math.Max(0, actor.Vitals.Mana - mana);

        int level = ClassTable.GainsMana(actor.Class) ? actor.Level : 3 * actor.Level / 4;

        if (Spells.Find(skill) is SpellRoutine routine)
        {
            routine(in spell, skill, level, actor, victim, item);
        }
        else
        {
            // A row const.c points at spell_null. The source spends the mana and charges the lag
            // before the placeholder answers, so this is the outcome of a cast that happened
            // rather than a refusal, and the skill is still trained on the way out.
            SendToCharacter.WriteLine(context, "That's not a spell!");
        }

        SkillImprove.Check(context, actor, skill, true, SpellImproveMultiplier);

        // A spell that moved strength can leave the caster's weapon too heavy, which is the
        // check affect_modify runs after every affect it applies.
        WeaponCheck.DropIfTooHeavy(context, actor);

        Retaliate(context, fight, skill, actor, victim, target);
    }

    /// <summary>
    /// The <c>TAR_OBJ_TRAN</c> branch of <c>do_cast</c> (<c>magic.c:585-700</c>): hand one
    /// carried object to another player anywhere in the world.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Caster.</param>
    /// <param name="skill">Spell slot, used for the lag, the skill roll, and training.</param>
    /// <param name="mana">Mana the cast costs.</param>
    /// <param name="rest">Everything typed after the spell name.</param>
    /// <remarks>
    /// Every refusal keeps the source's order, which a player can feel: the mana test comes
    /// before the worn test, the recipient's purse is never consulted, and the lag is charged
    /// before the object can still refuse to move, so a piece the caster cannot let go of costs
    /// a third of the mana and the whole wait. The moved piece lands in the recipient's inventory
    /// through <see cref="Character.AddCarried"/>, which detaches it from the caster the way
    /// <c>obj_from_char</c> then <c>obj_to_char</c> does.
    /// </remarks>
    private static void Transport(
        in CommandContext context,
        Character actor,
        int skill,
        int mana,
        ReadOnlySpan<char> rest)
    {
        ReadOnlySpan<char> objectWord = ArgumentReader.Word(rest, out ReadOnlySpan<char> after);
        ReadOnlySpan<char> victimWord = ArgumentReader.Word(after, out _);

        if (objectWord.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Transport what to whom?");
            return;
        }

        if (victimWord.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Transport it to whom?");
            return;
        }

        if (ObjectSearch.FindCarriedUnworn(actor, objectWord) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, "You are not carrying that.");
            return;
        }

        Character? victim = WorldSearch.FindCharacter(context, victimWord);

        if (victim is null || victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (actor.Vitals.Mana < mana)
        {
            SendToCharacter.WriteLine(context, "You don't have enough mana.");
            return;
        }

        if (item.WearLoc != WearSlots.None)
        {
            SendToCharacter.WriteLine(context, "You must remove it first.");
            return;
        }

        // PLR_NOTRAN is compared against SQUIRE (MAX_LEVEL - 8), which is this port's
        // Levels.Immortal. The player bits share the character's act field, exactly as the
        // source keeps ACT_* and PLR_* in one word.
        if ((victim.Act & (ActFlags)PlayerFlags.NoTran) != 0 && actor.Level < Levels.Immortal)
        {
            SendToCharacter.WriteLine(context, "They don't want it.");
            return;
        }

        switch (victim.CheckCarry(item))
        {
            case CarryLimit.Count:
                Act.Write(context, "$N has $S hands full.", ActTarget.ToChar, victim);
                return;

            case CarryLimit.Weight:
                Act.Write(context, "$N can't carry that much weight.", ActTarget.ToChar, victim);
                return;
        }

        if (!Visibility.CanSeeObject(victim, item, context.World))
        {
            Act.Write(context, "$N can't see it.", ActTarget.ToChar, victim);
            return;
        }

        if (SharesSocket(context, actor, victim))
        {
            SendToCharacter.WriteLine(context, "Spell failed.");
            return;
        }

        actor.Wait = Math.Max(actor.Wait, SkillTable.BeatsOf(skill));

        if (!ObjectSearch.CanDrop(actor, item) || (item.ExtraFlags & ExtraFlags.Quest) != 0)
        {
            SendToCharacter.WriteLine(context, "It seems happy where it is.");
            SkillImprove.Check(context, actor, skill, false, SpellImproveMultiplier);
            SpendMana(actor, mana / 3);
            return;
        }

        if (item.Prototype.Vnum == ObjectVnums.Voodoo && actor.Level <= Levels.Hero)
        {
            SendToCharacter.WriteLine(context, "You can't transport voodoo dolls.");
            SkillImprove.Check(context, actor, skill, false, SpellImproveMultiplier);
            SpendMana(actor, mana / 3);
            return;
        }

        if (Roll.Percent(context.Generator) > CombatMath.SkillPercent(actor, skill))
        {
            SendToCharacter.WriteLine(context, "You lost your concentration.");
            SkillImprove.Check(context, actor, skill, false, SpellImproveMultiplier);
            SpendMana(actor, mana / 2);
            return;
        }

        SpendMana(actor, mana);

        victim.AddCarried(item);

        Act.Write(context, "$p glows {Ggreen{x, then disappears.", ActTarget.ToChar, victim, item);
        Act.Write(
            context,
            "$p suddenly appears in your inventory.",
            ActTarget.ToVictim,
            victim,
            item);
        Act.Write(
            context,
            "$p glows {Ggreen{x, then disappears from $n's inventory.",
            ActTarget.ToNotVictim,
            victim,
            item);

        SkillImprove.Check(context, actor, skill, true, SpellImproveMultiplier);

        // A forced piece dresses the recipient, which is how the source's own shops deliver
        // a purchase.
        if ((item.ExtraFlags & ExtraFlags.Forced) != 0 && victim.Level <= Levels.Hero)
        {
            WearCommand.Wear(context.For(victim), item);
        }
    }

    /// <summary>
    /// Whether two players connected from the same address, the <c>ch-&gt;pcdata-&gt;socket</c>
    /// comparison that stops one connection from moving items between its own characters.
    /// </summary>
    /// <param name="context">Command context, which may carry a connection directory.</param>
    /// <param name="actor">Caster.</param>
    /// <param name="victim">Recipient.</param>
    /// <returns>Whether both share an address.</returns>
    /// <remarks>
    /// The source skips the test for a spell whose <c>skill_table[].socket</c> is set, and
    /// <c>transport</c> sets it false, so the test always applies to the one row that reaches
    /// here. Immortals are exempt, and so is naming oneself.
    /// </remarks>
    private static bool SharesSocket(in CommandContext context, Character actor, Character victim)
    {
        if (ReferenceEquals(actor, victim)
            || actor.IsImmortal
            || victim.IsImmortal
            || context.Connections is null)
        {
            return false;
        }

        string? mine = null;
        string? theirs = null;

        foreach (SessionInfo session in context.Connections.Snapshot())
        {
            if (ReferenceEquals(session.Character, actor))
            {
                mine = session.Host;
            }
            else if (ReferenceEquals(session.Character, victim))
            {
                theirs = session.Host;
            }
        }

        return mine is not null
            && theirs is not null
            && string.Equals(mine, theirs, StringComparison.Ordinal);
    }

    private static void SpendMana(Character actor, int amount) =>
        actor.Vitals.Mana = (short)Math.Max(0, actor.Vitals.Mana - amount);

    /// <summary>
    /// The tail of <c>do_cast</c>: an offensive spell that lands starts a fight if the victim
    /// was not in one.
    /// </summary>
    internal static void Retaliate(
        in CommandContext context,
        Fight fight,
        int skill,
        Character actor,
        Character? victim,
        int target)
    {
        if (victim is null || ReferenceEquals(victim, actor) || ReferenceEquals(victim.Master, actor))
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
        fight.MultiHit(victim, actor, AttackTable.TypeUndefined);
    }
}
