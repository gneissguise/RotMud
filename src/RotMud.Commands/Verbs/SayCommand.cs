// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.MobProg;
using RotMud.Core.Domain;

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
/// through <c>$T</c>, and then the room's speech triggers.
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

        Character speaker = context.Character;

        if (speaker.IsNpc || speaker.InRoom is not Room room)
        {
            return;
        }

        // Only a player's speech wakes the room's mobiles, and only one standing at its default
        // position hears it, which is the guard that keeps a fighting guard from talking back.
        for (Character? mobile = room.People; mobile is not null; mobile = mobile.NextInRoom)
        {
            if (mobile.IsNpc
                && Triggers.Has(mobile, MobProgTrigger.Speech)
                && mobile.Position == mobile.DefaultPosition)
            {
                Triggers.ActLine(context, mobile, speaker, null, null, null, text, MobProgTrigger.Speech);
            }
        }
    }
}
