// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Combat;

/// <summary>
/// The <c>do_kill</c> port from <c>fight.c:4227</c>: the polite way into a fight.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Everything the source checks is here: the missing argument, the absent target, hitting
/// yourself, the safe-room and role refusals, the murder gate for players, kill stealing,
/// the charmed refusal, and the lag that stops a player from swinging twice in one round.
/// </para>
/// <para>
/// <c>attacker</c> marks who started a player fight, which the flee penalty reads. It is set
/// here and in <c>murder</c>, and nowhere else.
/// </para>
/// </remarks>
public static class KillCommand
{
    /// <summary>Runs <c>kill</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target keyword list.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Kill whom?");
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, actor.InRoom, name);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        Fight fight = new(context.World, context.Sink, context.Generator);

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "{hYou hit yourself.  {z{COuch!{x");
            fight.MultiHit(actor, actor, AttackTable.TypeUndefined);
            return;
        }

        if (fight.IsSafe(actor, victim))
        {
            return;
        }

        if (!victim.IsNpc && ((ulong)victim.Act & (ulong)PlayerFlags.Twit) == 0)
        {
            SendToCharacter.WriteLine(context, "You must MURDER a player.");
            return;
        }

        if (victim.Fighting is not null && !CombatMath.IsSameGroup(actor, victim.Fighting))
        {
            SendToCharacter.WriteLine(context, "Kill stealing is not permitted.");
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(actor.Master, victim))
        {
            Verbs.Act.Write(context, "$N is your beloved master.", Verbs.ActTarget.ToChar, victim);
            return;
        }

        if (actor.Position == Positions.Fighting)
        {
            SendToCharacter.WriteLine(context, "You do the best you can!");
            return;
        }

        if (actor.Fighting is null && !actor.IsNpc && !victim.IsNpc)
        {
            actor.Attacker = true;
            victim.Attacker = false;
        }

        actor.Wait = Math.Max(actor.Wait, Fight.PulseViolence);
        fight.MultiHit(actor, victim, AttackTable.TypeUndefined);
    }
}
