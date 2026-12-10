// Ported from RoT 1.4 (rot14-src/src/update.c and rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Buffers;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Combat;

/// <summary>
/// The aggression pass and the assist tail: who starts a fight nobody asked for, and who
/// joins one that is already running.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Both bodies live here because both of them end in the same place, a <c>multi_hit</c>
/// call that nobody typed, and neither of them echoes in a way of its own apart from the
/// scream. The gates they test are in <see cref="Aggression"/> and <see cref="CombatMath"/>,
/// so the decisions stay testable without a room full of characters.
/// </para>
/// </remarks>
public sealed partial class Fight
{
    // The aggression pass owns these two buffers for the lifetime of the Fight. They are not
    // handed to nested combat calls: MobHit and CheckAssist rent their own EntitySnapshot, so
    // a swing started inside this pass cannot overwrite the occupant or candidate list it is
    // still walking. Both are cleared at the end of the pass so a dead character is released.
    private Character[]? _aggressionOccupants;
    private Character[]? _aggressionCandidates;

    /// <summary>
    /// What a room hears when a bystander joins a fight, the source's
    /// <c>do_emote(ch, "{Rscreams and attacks!{x")</c>: <c>do_emote</c> is <c>{B$n $T{x</c>
    /// sent to the room and then to the actor, so the speaker reads "You scream...".
    /// </summary>
    private const string ScreamFormat = "{c$n {Rscreams and attacks!{x";

    /// <summary>
    /// Runs <c>aggr_update</c> (<c>update.c:1100</c>): every aggressive mobile in a room with
    /// a player in it may pick a fight, once per pulse.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The character list and the room are both snapshotted first because a swing can kill
    /// the very player being scanned for, and a dead player leaves the room. The source
    /// re-reads <c>wch-&gt;in_room-&gt;people</c> through the rest of the room anyway, which
    /// is a corner-case bug rather than a rule, so the port stops scanning a player who has
    /// left instead of reproducing it.
    /// </para>
    /// <para>
    /// The one-in-two roll comes last, after <c>can_see</c>, exactly where the source keeps
    /// it in the refusal chain: an aggressor that fails a state gate never draws from the
    /// generator.
    /// </para>
    /// </remarks>
    public void AggressionUpdate()
    {
        using EntitySnapshot<Character> characters = new(_world.Characters);
        int occupantsToClear = 0;
        int candidatesToClear = 0;

        foreach (Character player in characters.Span)
        {
            if (!Aggression.IsSubject(player) || player.InRoom is not Room room)
            {
                continue;
            }

            int occupantCount = room.CharacterCount;

            if (occupantCount == 0)
            {
                continue;
            }

            EnsureBuffer(ref _aggressionOccupants, occupantCount);
            EnsureBuffer(ref _aggressionCandidates, occupantCount);

            Character[] occupantsBuffer = _aggressionOccupants!;
            Character[] candidateBuffer = _aggressionCandidates!;
            occupantCount = room.CopyCharacters(occupantsBuffer);
            ReadOnlySpan<Character> occupants = occupantsBuffer.AsSpan(0, occupantCount);
            occupantsToClear = Math.Max(occupantsToClear, occupantCount);

            foreach (Character aggressor in occupants)
            {
                if (!ReferenceEquals(player.InRoom, room)
                    || !Aggression.CanEngage(aggressor, player)
                    || !Visibility.CanSee(aggressor, player, _world)
                    || Roll.Bits(_random, 1) == 0)
                {
                    continue;
                }

                int candidateCount = 0;

                foreach (Character victim in occupants)
                {
                    if (Aggression.CanTarget(aggressor, victim)
                        && Visibility.CanSee(aggressor, victim, _world))
                    {
                        candidateBuffer[candidateCount++] = victim;
                    }
                }

                candidatesToClear = Math.Max(candidatesToClear, candidateCount);

                if (Aggression.ChooseVictim(candidateBuffer.AsSpan(0, candidateCount), _random) is Character target)
                {
                    MultiHit(aggressor, target, AttackTable.TypeUndefined);
                }
            }
        }

        ClearBuffers(occupantsToClear, candidatesToClear);
    }

    /// <summary>
    /// The tail of a combat round, <c>check_assist</c> (<c>fight.c:137</c>): an awake
    /// bystander who is not fighting joins in.
    /// </summary>
    /// <param name="actor">Combatant whose round just resolved.</param>
    /// <param name="victim">The opponent it swung at.</param>
    /// <remarks>
    /// Three ladders in the source's order. A mobile carrying <c>ASSIST_PLAYERS</c> screams
    /// and attacks on behalf of any player within six levels of the opponent. A player
    /// carrying <c>PLR_AUTOASSIST</c>, and a charmed follower of any kind, join a holder of
    /// their own group. Otherwise a mobile joins a mobile through <c>ASSIST_ALL</c>, its
    /// group, <c>ASSIST_RACE</c>, <c>ASSIST_ALIGN</c>, or <c>ASSIST_VNUM</c>, and then
    /// samples a member of its ally's group to swing at.
    /// </remarks>
    internal void CheckAssist(Character actor, Character victim)
    {
        if (actor.InRoom is not Room room)
        {
            return;
        }

        using EntitySnapshot<Character> occupants = EntitySnapshot<Character>.FromRoom(room);

        foreach (Character rch in occupants.Span)
        {
            if (!rch.IsAwake || rch.Fighting is not null || ReferenceEquals(rch, actor))
            {
                continue;
            }

            if (!actor.IsNpc
                && rch.IsNpc
                && (rch.Offense & OffenseFlags.AssistPlayers) != 0
                && rch.Level + 6 > victim.Level)
            {
                ScreamAndAttack(rch);
                MultiHit(rch, victim, AttackTable.TypeUndefined);
                continue;
            }

            if (!actor.IsNpc || (actor.AffectedBy & AffectedBy.Charm) != 0)
            {
                bool autoAssist = !rch.IsNpc && ((ulong)rch.Act & (ulong)PlayerFlags.AutoAssist) != 0;
                bool charmed = (rch.AffectedBy & AffectedBy.Charm) != 0;

                if ((autoAssist || charmed)
                    && CombatMath.IsSameGroup(actor, rch)
                    && !IsSafe(rch, victim))
                {
                    MultiHit(rch, victim, AttackTable.TypeUndefined);
                }

                continue;
            }

            if (!rch.IsNpc || (rch.AffectedBy & AffectedBy.Charm) != 0)
            {
                continue;
            }

            bool assists = (rch.Offense & OffenseFlags.AssistAll) != 0
                || (rch.Group != 0 && rch.Group == actor.Group)
                || (rch.Race == actor.Race && (rch.Offense & OffenseFlags.AssistRace) != 0)
                || ((rch.Offense & OffenseFlags.AssistAlign) != 0
                    && CombatMath.AlignmentOf(rch) == CombatMath.AlignmentOf(actor))
                || (ReferenceEquals(rch.Prototype, actor.Prototype)
                    && (rch.Offense & OffenseFlags.AssistVnum) != 0);

            if (!assists || Roll.Bits(_random, 1) == 0)
            {
                continue;
            }

            Character? target = null;
            int count = 0;

            foreach (Character vch in occupants.Span)
            {
                if (!ReferenceEquals(vch, actor)
                    && Visibility.CanSee(rch, vch, _world)
                    && CombatMath.IsSameGroup(vch, victim)
                    && Roll.Range(_random, 0, count) == 0)
                {
                    target = vch;
                    count++;
                }
            }

            if (target is not null)
            {
                ScreamAndAttack(rch);
                MultiHit(rch, target, AttackTable.TypeUndefined);
            }
        }
    }

    private static void EnsureBuffer(ref Character[]? buffer, int capacity)
    {
        if (buffer is not null && buffer.Length >= capacity)
        {
            return;
        }

        if (buffer is not null)
        {
            ArrayPool<Character>.Shared.Return(buffer, clearArray: true);
        }

        buffer = ArrayPool<Character>.Shared.Rent(capacity);
    }

    private void ClearBuffers(int occupants, int candidates)
    {
        if (occupants > 0 && _aggressionOccupants is not null)
        {
            _aggressionOccupants.AsSpan(0, occupants).Clear();
        }

        if (candidates > 0 && _aggressionCandidates is not null)
        {
            _aggressionCandidates.AsSpan(0, candidates).Clear();
        }
    }

    /// <summary>Sends the source's battle cry to the room and to the speaker.</summary>
    /// <param name="aggressor">Character that just joined a fight.</param>
    private void ScreamAndAttack(Character aggressor)
    {
        Act.Write(ContextFor(aggressor), ScreamFormat, ActTarget.ToRoom);
        Act.Write(ContextFor(aggressor), ScreamFormat, ActTarget.ToChar);
    }
}
