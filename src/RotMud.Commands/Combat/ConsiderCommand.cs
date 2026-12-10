// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;

namespace RotMud.Commands.Combat;

/// <summary>
/// The <c>do_consider</c> port from <c>act_info.c:3185</c>: an estimate of how a fight would
/// go, built from hit points, armour, hit and damage rolls, and strength.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The estimate is crude on purpose. It compares the two sides field by field and bands the
/// difference, so the answer is a warning rather than a prediction.
/// </para>
/// </remarks>
public static class ConsiderCommand
{
    private const int HitPointPerStep = 50;

    /// <summary>Runs <c>consider</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target keyword list.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Consider killing whom?");
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, actor.InRoom, name);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They're not here.");
            return;
        }

        Fight fight = new(context.World, context.Sink, context.Generator);

        if (fight.IsSafe(actor, victim))
        {
            SendToCharacter.WriteLine(context, "Don't even think about it.");
            return;
        }

        int difference = (victim.Vitals.Hit / HitPointPerStep) - (actor.Vitals.Hit / HitPointPerStep);
        int victimArmor = -CombatMath.ArmorTotal(victim);
        int ownArmor = -CombatMath.ArmorTotal(actor);

        difference += victimArmor - ownArmor;
        difference += CombatMath.DamRoll(victim) - CombatMath.DamRoll(actor);
        difference += CombatMath.HitRoll(victim) - CombatMath.HitRoll(actor);
        difference += victim.GetCurrentStat(Stats.Strength) - actor.GetCurrentStat(Stats.Strength);

        Verbs.Act.Write(context, Verdict(difference), Verbs.ActTarget.ToChar, victim);
    }

    /// <summary>The sentence a difference band earns, the source's six thresholds.</summary>
    /// <param name="difference">The computed difference.</param>
    /// <returns>A message with an optional <c>$N</c> token.</returns>
    public static string Verdict(int difference) => difference switch
    {
        <= -110 => "You can kill $N naked and weaponless.",
        <= -70 => "$N is no match for you.",
        <= -20 => "$N looks like an easy kill.",
        <= 20 => "The perfect match!",
        <= 70 => "$N says '{aDo you feel lucky, punk?{x'",
        <= 110 => "$N laughs at you mercilessly.",
        _ => "Death will thank you for your gift.",
    };
}
