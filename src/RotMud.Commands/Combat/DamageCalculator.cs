// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Combat;

/// <summary>
/// The arithmetic between a rolled blow and the hit-point loss: the victim's modifiers and
/// the immunity, resistance, or vulnerability check.
/// </summary>
internal static class DamageCalculator
{
    /// <summary>The result of the immunity ladder.</summary>
    /// <param name="Damage">Damage after the response is applied.</param>
    /// <param name="Immune">Whether the victim ignored the blow outright.</param>
    internal readonly record struct ImmunityResult(int Damage, bool Immune);

    /// <summary>
    /// Applies the victim's damage modifiers, the <c>Damage modifiers.</c> block of
    /// <c>damage</c> and <c>damage_mock</c>.
    /// </summary>
    /// <param name="dam">Damage after the two compression steps.</param>
    /// <param name="actor">Attacker, or null for damage with no source.</param>
    /// <param name="victim">Character being hurt.</param>
    /// <returns>The modified damage.</returns>
    /// <remarks>
    /// A drunk victim shrugs off a tenth, sanctuary halves the blow, and protection from the
    /// attacker's alignment takes a quarter. The three tests all read <c>dam &gt; 1</c>, so a
    /// value that a previous step already zeroed is left alone, which is why the immunity roll
    /// can safely run afterwards.
    /// </remarks>
    internal static int Modify(int dam, Character? actor, Character victim)
    {
        if (dam > 1 && !victim.IsNpc && victim.Conditions[Conditions.Drunk] > 10)
        {
            dam = 9 * dam / 10;
        }

        if (dam > 1 && (victim.ShieldedBy & ShieldFlags.Sanctuary) != 0)
        {
            dam /= 2;
        }

        if (dam > 1 && actor is not null)
        {
            AlignmentBand attacker = CombatMath.AlignmentOf(actor);

            if (((victim.ShieldedBy & ShieldFlags.ProtectEvil) != 0 && attacker == AlignmentBand.Evil)
                || ((victim.ShieldedBy & ShieldFlags.ProtectGood) != 0 && attacker == AlignmentBand.Good))
            {
                dam -= dam / 4;
            }
        }

        return dam;
    }

    /// <summary>
    /// Applies the victim's immunity, resistance, or vulnerability, the
    /// <c>check_immune</c> switch every damage routine runs.
    /// </summary>
    /// <param name="dam">Damage after the modifiers.</param>
    /// <param name="victim">Character being hurt.</param>
    /// <param name="damageClass">Damage class being tested.</param>
    /// <returns>The modified damage and whether the victim is immune.</returns>
    internal static ImmunityResult ApplyImmunity(int dam, Character victim, int damageClass) =>
        CombatMath.CheckImmunity(victim, damageClass) switch
        {
            DamageResponse.Immune => new ImmunityResult(0, Immune: true),
            DamageResponse.Resistant => new ImmunityResult(dam - (dam / 3), Immune: false),
            DamageResponse.Vulnerable => new ImmunityResult(dam + (dam / 2), Immune: false),
            _ => new ImmunityResult(dam, Immune: false),
        };
}
