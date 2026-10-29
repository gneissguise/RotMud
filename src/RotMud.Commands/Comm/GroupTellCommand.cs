// Ported from RoT 1.4 (ROT1_4Src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// <c>gtell</c> and <c>immtalk</c>: the two channels that reach a subset of the players rather
/// than all of them.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Group tell goes straight through <c>send_to_char</c> in the source, so it reaches a sleeping
/// group member and costs no lag. The immortal channel does the same: no lag, no wait, and only
/// mortals are excluded.
/// </para>
/// </remarks>
public static class GroupTellCommand
{
    /// <summary>Runs <c>gtell</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The message.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        if (text.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Tell your group what?");
            return;
        }

        if ((ch.Comm & CommFlags.NoTell) != 0)
        {
            SendToCharacter.WriteLine(context, "Your message didn't get through!");
            return;
        }

        if (Comm.RefuseCorner(context, ch))
        {
            return;
        }

        foreach (Character member in context.World.Characters)
        {
            if (!CombatMath.IsSameGroup(member, ch))
            {
                continue;
            }

            SendToCharacter.Write(context, member, ch.Name);
            SendToCharacter.Write(context, member, " tells the group '{K");
            SendToCharacter.Write(context, member, text);
            SendToCharacter.WriteLine(context, member, "{x'");
        }
    }
}

/// <summary>The <c>do_immtalk</c> port: the immortal-only channel.</summary>
public static class ImmTalkCommand
{
    /// <summary>Runs <c>immtalk</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The message, or empty to toggle.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        if (text.IsEmpty)
        {
            if ((ch.Comm & CommFlags.NoWiz) != 0)
            {
                SendToCharacter.WriteLine(context, "Immortal channel is now ON");
                ch.Comm &= ~CommFlags.NoWiz;
            }
            else
            {
                SendToCharacter.WriteLine(context, "Immortal channel is now OFF");
                ch.Comm |= CommFlags.NoWiz;
            }

            return;
        }

        ch.Comm &= ~CommFlags.NoWiz;

        Act.Write(context, "{M[ {r$n {M] {C$t{x", ActTarget.ToChar, text: text);

        foreach (Character other in context.World.Characters)
        {
            if (!other.IsImmortal
                || ReferenceEquals(other, ch)
                || (other.Comm & CommFlags.NoWiz) != 0)
            {
                continue;
            }

            Act.Write(context, "{M[ {r$n {M] {C$t{x", ActTarget.ToVictim, other, text: text);
        }
    }
}
