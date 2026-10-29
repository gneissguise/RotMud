// Ported from RoT 1.4 (ROT1_4Src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_say</c> port from <c>act_comm.c:1625</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Two <c>act</c> calls, one for the room and one for the speaker, both reading the line
/// through <c>$T</c>. Mobile speech triggers are deferred to the MobProg phase.
/// </para>
/// </remarks>
public static class SayCommand
{
    /// <summary>Runs <c>say</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Everything after the command word.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> text = argument.Trim();

        if (text.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Say what?");
            return;
        }

        Act.Write(context, "({rs{Ra{ry) $n '{R$T{x'", ActTarget.ToRoom, text: text);
        Act.Write(context, "You {rs{Ra{ry '{R$T{x'", ActTarget.ToChar, text: text);
    }
}
