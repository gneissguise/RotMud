// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Combat;

/// <summary>
/// The <c>do_murder</c> and <c>do_murde</c> ports from <c>fight.c:4333</c> and
/// <c>fight.c:4341</c>: the unwelcome way into a player fight.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Killing a player takes the spelled out word, so the short form answers a refusal rather
/// than resolving to the long one. The rest of the ladder is the same as <c>kill</c> with
/// two additions: a mobile will not murder, and a charmed character will not either.
/// </para>
/// <para>
/// The victim calls for help before the first blow lands, which is what gives the room and the
/// neighbouring rooms a chance to react. The cry names the attacker: a mobile is named by its
/// short description and a player by its name, with two spaces after <c>Help!</c> for the player
/// and one for the mobile. Only the player spelling is reachable, because this row refuses a
/// mobile attacker long before it gets here; the other is kept beside it for fidelity.
/// </para>
/// </remarks>
public static class MurderCommand
{
    /// <summary>Runs <c>murder</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target keyword list.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Murder whom?");
            return;
        }

        if (actor.IsNpc || (actor.AffectedBy & AffectedBy.Charm) != 0)
        {
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, actor.InRoom, name);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "Suicide is a mortal sin.");
            return;
        }

        Fight fight = new(context.World, context.Sink, context.Generator);

        if (fight.IsSafe(actor, victim))
        {
            return;
        }

        if (victim.IsNpc
            && victim.Fighting is not null
            && !CombatMath.IsSameGroup(actor, victim.Fighting))
        {
            SendToCharacter.WriteLine(context, "Kill stealing is not permitted.");
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(actor.Master, victim))
        {
            Act.Write(context, "$N is your beloved master.", ActTarget.ToChar, victim);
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

        // do_yell is run as the victim, so the area hears the call for help and the victim's
        // own line goes nowhere when the victim is a mobile.
        ReadOnlySpan<char> cry = actor.IsNpc
            ? $"Help! I am being attacked by {actor.ShortDescription}!"
            : $"Help!  I am being attacked by {actor.Name}!";

        SpeakCommands.Yell(context.For(victim), cry);

        fight.MultiHit(actor, victim, AttackTable.TypeUndefined);
    }

    /// <summary>Runs <c>murde</c>, which only refuses.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Refuse(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;
        SendToCharacter.WriteLine(context, "If you want to {RMURDER{x, spell it out.");
    }
}
