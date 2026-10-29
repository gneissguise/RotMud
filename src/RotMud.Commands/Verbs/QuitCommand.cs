using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_quit</c> port from <c>act_comm.c:2528</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Deferred: <c>WAIT_STATE(ch, 25 * PULSE_VIOLENCE)</c>, because there is no lag
/// counter yet. The save happens through <see cref="ICommandSink.SaveCharacter"/>,
/// which snapshots the character on this thread and writes it in the background,
/// so the farewell is not delayed by disk I/O.
/// </para>
/// </remarks>
public static class QuitCommand
{
    /// <summary>Runs <c>quit</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_quit</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (character.IsNpc)
        {
            return;
        }

        if (character.Position == Positions.Fighting)
        {
            SendToCharacter.WriteLine(context, "No way! You are fighting.");
            return;
        }

        if (character.Position < Positions.Stunned)
        {
            SendToCharacter.WriteLine(context, "You're not DEAD yet.");
            return;
        }

        SendToCharacter.WriteLine(context, "{rReality is attacking you!{x");
        SendToCharacter.WriteLine(context, "{cYou hit Reality hard!{x");
        SendToCharacter.WriteLine(context, "{BReality's truth does UNSPEAKABLE things to you!{x");
        SendToCharacter.WriteBreak(context);

        Act.Write(context, "$n has left the game.", ActTarget.ToRoom);

        context.Sink.SaveCharacter(character);
        context.Sink.CloseSession(character);
    }
}
