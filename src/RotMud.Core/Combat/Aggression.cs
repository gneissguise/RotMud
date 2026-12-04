// Ported from RoT 1.4 (rot14-src/src/update.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Core.Combat;

/// <summary>
/// The decisions of <c>aggr_update</c> (<c>update.c:1100</c>): which player an aggressive
/// mobile notices, and whom it swings at.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The pass is not a pulse phase. <c>update_handler</c> calls <c>aggr_update</c> after the
/// timed phase block on <em>every</em> pulse, which is why the port runs it on
/// <see cref="PulsePhase.Every"/> rather than on the violence phase.
/// </para>
/// <para>
/// The gates live here, in the domain, and the swing itself happens in the command layer
/// because a blow is mostly message. The one decision that is not here is <c>can_see</c>,
/// which needs the world's light phase and therefore belongs to the command layer with the
/// rest of visibility; the caller applies it in the source's order, between the state gate
/// and the one-in-two roll.
/// </para>
/// </remarks>
public static class Aggression
{
    /// <summary>How far below the aggressor a victim's level may sit, the source's five.</summary>
    public const int LevelWindow = 5;

    /// <summary>
    /// Whether this pass looks at the character at all: a player below immortal, standing
    /// somewhere in an area that is not marked empty.
    /// </summary>
    /// <param name="character">Character to test.</param>
    /// <returns>Whether the character is an aggression subject.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static bool IsSubject(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return !character.IsNpc
            && character.Level < Levels.Immortal
            && character.InRoom is Room room
            && room.Area is not { IsEmpty: true };
    }

    /// <summary>
    /// The nine state refusals of the source's inner gate: an aggressive mobile, awake, in a
    /// room that is not safe, not calm, not charmed, and not already fighting. A wimpy
    /// aggressor only notices a player who is asleep.
    /// </summary>
    /// <param name="aggressor">Room occupant that may start a fight.</param>
    /// <param name="player">Player it has noticed.</param>
    /// <returns>Whether the aggressor may engage.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static bool CanEngage(Character aggressor, Character player)
    {
        ArgumentNullException.ThrowIfNull(aggressor);
        ArgumentNullException.ThrowIfNull(player);

        return aggressor.IsNpc
            && (aggressor.Act & ActFlags.Aggressive) != 0
            && aggressor.InRoom is Room room
            && (room.Flags & RoomFlags.Safe) == 0
            && (aggressor.AffectedBy & AffectedBy.Calm) == 0
            && aggressor.Fighting is null
            && (aggressor.AffectedBy & AffectedBy.Charm) == 0
            && aggressor.IsAwake
            && ((aggressor.Act & ActFlags.Wimpy) == 0 || !player.IsAwake);
    }

    /// <summary>
    /// Whether a character may be the victim of an aggressor: a player below immortal, no
    /// more than <see cref="LevelWindow"/> levels above the aggressor, and asleep when the
    /// aggressor is wimpy.
    /// </summary>
    /// <param name="aggressor">Room occupant that may start a fight.</param>
    /// <param name="victim">Character being weighed as its target.</param>
    /// <returns>Whether the aggressor may swing at the victim.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static bool CanTarget(Character aggressor, Character victim)
    {
        ArgumentNullException.ThrowIfNull(aggressor);
        ArgumentNullException.ThrowIfNull(victim);

        return !victim.IsNpc
            && victim.Level < Levels.Immortal
            && aggressor.Level >= victim.Level - LevelWindow
            && ((aggressor.Act & ActFlags.Wimpy) == 0 || !victim.IsAwake);
    }

    /// <summary>
    /// Draws one of the candidates with an equal chance each, the source's reservoir
    /// sample: every candidate is offered <c>number_range(0, seen)</c> and wins on zero, so
    /// the last winner is the pick.
    /// </summary>
    /// <param name="candidates">Eligible victims, in the source's room order.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <returns>The chosen victim, or null when there is none.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static Character? ChooseVictim(IReadOnlyList<Character> candidates, Random random)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(random);

        Character? chosen = null;
        int seen = 0;

        for (int index = 0; index < candidates.Count; index++)
        {
            if (Roll.Range(random, 0, seen) == 0)
            {
                chosen = candidates[index];
            }

            seen++;
        }

        return chosen;
    }

    /// <summary>
    /// Draws one candidate from a span, the allocation-free form used by the aggression pass.
    /// </summary>
    /// <param name="candidates">Eligible victims, in the source's room order.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <returns>The chosen victim, or null when there is none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
    public static Character? ChooseVictim(ReadOnlySpan<Character> candidates, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        Character? chosen = null;
        int seen = 0;

        foreach (Character candidate in candidates)
        {
            if (Roll.Range(random, 0, seen) == 0)
            {
                chosen = candidate;
            }

            seen++;
        }

        return chosen;
    }
}
