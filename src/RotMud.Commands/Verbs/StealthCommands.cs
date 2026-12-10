// Ported from RoT 1.4 (rot14-src/src/act_move.c and rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The four stealth verbs: <c>do_hide</c> (1671), <c>do_sneak</c> (1641), and
/// <c>do_visible</c> (1696) from <c>act_move.c</c>, and <c>do_steal</c> (3016) from
/// <c>act_obj.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// `hide` and `sneak` are the same shape: say the attempt, drop whatever the previous attempt
/// left, roll the learned percentage, and set the bit or the affect on a success. `visible` is the
/// undo: it strips the two invisibility spells and the sneak affect and clears all three bits, so a
/// character who has been hiding, sneaking, and spelled invisible is plain again in one command.
/// </para>
/// <para>
/// `steal` is the complicated one, and ROT 1.4 gates it on clan membership: a player with no clan
/// fails every attempt, which is the source's `!is_clan(ch)` clause rather than an oversight. A
/// failure is loud: the victim is told, the room is told, the victim yells an insult, and a mobile
/// victim hits back.
/// </para>
/// <para>
/// A failed attempt against another player is also reported to the staff who asked for the flags
/// channel, which is the only place the source mentions it.
/// </para>
/// </remarks>
public static class StealthCommands
{
    /// <summary>Learning multiplier for a hide or sneak attempt, the source's three.</summary>
    private const int StealthMultiplier = 3;

    /// <summary>Learning multiplier for a steal attempt, the source's two.</summary>
    private const int StealMultiplier = 2;

    /// <summary>The largest share of a victim's purse one steal can take, as a sixtieth.</summary>
    private const int StealDivisor = 60;

    /// <summary><c>gsn_hide</c>.</summary>
    private static readonly int GsnHide = SkillTable.Lookup("hide");

    /// <summary><c>gsn_sneak</c>.</summary>
    private static readonly int GsnSneak = SkillTable.Lookup("sneak");

    /// <summary><c>gsn_steal</c>.</summary>
    private static readonly int GsnSteal = SkillTable.Lookup("steal");

    /// <summary><c>gsn_invis</c>, needed by <c>visible</c>.</summary>
    private static readonly int GsnInvis = SkillTable.Lookup("invis");

    /// <summary><c>gsn_mass_invis</c>, needed by <c>visible</c>.</summary>
    private static readonly int GsnMassInvis = SkillTable.Lookup("mass invis");

    /// <summary>Runs <c>hide</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Hide(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        SendToCharacter.WriteLine(context, "You attempt to hide.");

        actor.AffectedBy &= ~AffectedBy.Hide;

        bool hidden = Roll.Percent(context.Generator) < CombatMath.SkillPercent(actor, GsnHide);

        if (hidden)
        {
            actor.AffectedBy |= AffectedBy.Hide;
        }

        SkillImprove.Check(context, actor, GsnHide, hidden, StealthMultiplier);
    }

    /// <summary>Runs <c>sneak</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Sneak(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        SendToCharacter.WriteLine(context, "You attempt to move silently.");
        AffectEngine.Strip(actor, GsnSneak);

        if ((actor.AffectedBy & AffectedBy.Sneak) != 0)
        {
            return;
        }

        bool sneaking = Roll.Percent(context.Generator) < CombatMath.SkillPercent(actor, GsnSneak);

        if (sneaking)
        {
            AffectEngine.Add(actor, new Affect
            {
                Where = AffectWhere.Affects,
                Type = GsnSneak,
                Level = actor.Level,
                Duration = actor.Level,
                Location = ApplyLocations.None,
                Modifier = 0,
                BitVector = (ulong)AffectedBy.Sneak,
            });
        }

        SkillImprove.Check(context, actor, GsnSneak, sneaking, StealthMultiplier);
    }

    /// <summary>Runs <c>visible</c>, the undo for every stealth and invisibility effect.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Visible(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        AffectEngine.Strip(actor, GsnInvis);
        AffectEngine.Strip(actor, GsnMassInvis);
        AffectEngine.Strip(actor, GsnSneak);

        actor.AffectedBy &= ~(AffectedBy.Hide | AffectedBy.Sneak);
        actor.ShieldedBy &= ~ShieldFlags.Invisible;

        SendToCharacter.WriteLine(context, "Ok.");
    }

    /// <summary>Runs <c>steal</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">What to take, then whose it is.</param>
    public static void Steal(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        ReadOnlySpan<char> what = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> whom = ArgumentReader.Word(rest, out _);

        if (what.IsEmpty || whom.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Steal what from whom?");
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, actor.InRoom, whom);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "That's pointless.");
            return;
        }

        Fight fight = new(context.World, context.Sink, context.Generator);

        if (fight.IsSafe(actor, victim))
        {
            return;
        }

        if (victim.IsNpc && victim.Position == Positions.Fighting)
        {
            SendToCharacter.WriteLine(context, "Kill stealing is not permitted.");
            SendToCharacter.WriteLine(context, "You'd better not -- you might get hit.");
            return;
        }

        actor.Wait = Math.Max(actor.Wait, SkillTable.BeatsOf(GsnSteal));

        int skill = CombatMath.SkillPercent(actor, GsnSteal);
        int percent = Roll.Percent(context.Generator);

        if (skill >= 1)
        {
            percent += victim.IsAwake ? 10 : -50;
        }

        bool outmatched = (actor.Level + 7 < victim.Level || actor.Level - 7 > victim.Level)
            && !victim.IsNpc
            && !actor.IsNpc;

        if (outmatched || (!actor.IsNpc && percent > skill) || (!actor.IsNpc && !ClanTable.IsClan(actor)))
        {
            Fail(context, actor, victim, fight);
            return;
        }

        if (what.Equals("coin", StringComparison.OrdinalIgnoreCase)
            || what.Equals("coins", StringComparison.OrdinalIgnoreCase)
            || what.Equals("gold", StringComparison.OrdinalIgnoreCase)
            || what.Equals("silver", StringComparison.OrdinalIgnoreCase))
        {
            StealCoins(context, actor, victim);
            return;
        }

        StealObject(context, actor, victim, what);
    }

    /// <summary>The unsuccessful half of <c>steal</c>: the shout, the yell, and the retaliation.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Thief.</param>
    /// <param name="victim">Mark.</param>
    /// <param name="fight">Combat engine for the retaliation.</param>
    private static void Fail(in CommandContext context, Character actor, Character victim, Fight fight)
    {
        SendToCharacter.WriteLine(context, "Oops.");
        Act.Write(context, "$n tried to steal from you.", ActTarget.ToVictim, victim);
        Act.Write(context, "$n tried to steal from $N.", ActTarget.ToNotVictim, victim);

        string insult = Roll.Range(context.Generator, 0, 3) switch
        {
            0 => $"{{z{{R{actor.Name}{{x{{R is a lousy thief!{{x",
            1 => $"{{z{{R{actor.Name}{{x{{R couldn't rob {(actor.Sex == 2 ? "her" : "his")} way out of a paper bag!{{x",
            2 => $"{{z{{R{actor.Name}{{x{{R tried to rob me!{{x",
            _ => $"{{RKeep your hands out of there, {{z{actor.Name}{{x{{R!{{x",
        };

        SpeakCommands.Yell(context.For(victim), insult);

        if (actor.IsNpc)
        {
            return;
        }

        if (!victim.IsNpc)
        {
            // A failed theft against a player is news the staff asked for, which is the only
            // place the source reports it.
            WiznetBroadcast.Send(
                context,
                "{R$N{x tried to steal from {B" + victim.Name + "{x.",
                actor,
                WiznetFlags.Flags,
                WiznetFlags.None,
                0);

            return;
        }

        SkillImprove.Check(context, actor, GsnSteal, false, StealMultiplier);
        fight.MultiHit(victim, actor, AttackTable.TypeUndefined);
    }

    /// <summary>The coin half of a successful <c>steal</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Thief.</param>
    /// <param name="victim">Mark.</param>
    private static void StealCoins(in CommandContext context, Character actor, Character victim)
    {
        Currency purse = victim.Currency;

        // Kept in `long` from the purse to the transfer: a rich victim's share overflows an int
        // and would turn a successful steal into a negative one that refunds the thief.
        long gold = purse.Gold * Roll.Range(context.Generator, 1, actor.Level) / StealDivisor;
        long silver = purse.Silver * Roll.Range(context.Generator, 1, actor.Level) / StealDivisor;

        if (gold <= 0 && silver <= 0)
        {
            SendToCharacter.WriteLine(context, "You couldn't get any coins.");
            return;
        }

        actor.Currency = actor.Currency with
        {
            Gold = actor.Currency.Gold + gold,
            Silver = actor.Currency.Silver + silver,
        };

        victim.Currency = purse with
        {
            Gold = purse.Gold - gold,
            Silver = purse.Silver - silver,
        };

        if (silver <= 0)
        {
            SendToCharacter.WriteLine(context, $"Bingo!  You got {{g{gold}{{x gold coins.");
        }
        else if (gold <= 0)
        {
            SendToCharacter.WriteLine(context, $"Bingo!  You got {{g{silver}{{x silver coins.");
        }
        else
        {
            SendToCharacter.WriteLine(
                context,
                $"Bingo!  You got {{g{silver}{{x silver and {{g{gold}{{x gold coins.");
        }

        SkillImprove.Check(context, actor, GsnSteal, true, StealMultiplier);
    }

    /// <summary>The object half of a successful <c>steal</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Thief.</param>
    /// <param name="victim">Mark.</param>
    /// <param name="name">Object to take.</param>
    private static void StealObject(
        in CommandContext context,
        Character actor,
        Character victim,
        ReadOnlySpan<char> name)
    {
        if (ObjectSearch.FindCarriedUnworn(victim, name) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, "You can't find it.");
            return;
        }

        // The source tests can_drop_obj against the thief rather than the mark, which is why a
        // noreport item cannot be stolen out of somebody else's hands either.
        if (!ObjectSearch.CanDrop(actor, item)
            || (item.ExtraFlags & ExtraFlags.Inventory) != 0
            || item.Level > actor.Level)
        {
            SendToCharacter.WriteLine(context, "You can't pry it away.");
            return;
        }

        switch (actor.CheckCarry(item))
        {
            case CarryLimit.Count:
                SendToCharacter.WriteLine(context, "You have your hands full.");
                return;

            case CarryLimit.Weight:
                SendToCharacter.WriteLine(context, "You can't carry that much weight.");
                return;
        }

        item.MoveToCharacter(actor);
        SkillImprove.Check(context, actor, GsnSteal, true, StealMultiplier);
        SendToCharacter.WriteLine(context, "Got it!");
    }
}
