// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The three range-limited spoken verbs: <c>emote</c>, <c>yell</c>, and <c>shout</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The ranges are the whole point of keeping them apart. An emote reaches the room, a yell
/// reaches the area, and a shout reaches the world. Only the shout costs lag, and only the
/// shout can be switched off by the listener.
/// </para>
/// </remarks>
public static class SpeakCommands
{
    /// <summary>Runs <c>emote</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The action.</param>
    public static void Emote(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        if (!ch.IsNpc && (ch.Comm & CommFlags.NoEmote) != 0)
        {
            SendToCharacter.WriteLine(context, "You can't show your emotions.");
            return;
        }

        if (text.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Emote what?");
            return;
        }

        Act.Write(context, "{B$n $T{x", ActTarget.ToRoom, text: text);
        Act.Write(context, "{B$n $T{x", ActTarget.ToChar, text: text);
    }

    /// <summary>Runs <c>yell</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The message.</param>
    public static void Yell(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if ((ch.Comm & CommFlags.NoShout) != 0)
        {
            SendToCharacter.WriteLine(context, "You can't yell.");
            return;
        }

        ReadOnlySpan<char> text = argument.Trim();

        if (text.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Yell what?");
            return;
        }

        if (Comm.RefuseCorner(context, ch))
        {
            return;
        }

        Act.Write(context, "You yell '{T$t{x'", ActTarget.ToChar, text: text);

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || ReferenceEquals(other, ch)
                || other.InRoom is null
                || !ReferenceEquals(other.InRoom.Area, ch.InRoom?.Area)
                || (other.Comm & CommFlags.Quiet) != 0)
            {
                continue;
            }

            Act.Write(context, "$n yells '{T$t{x'", ActTarget.ToVictim, other, text: text);
        }
    }

    /// <summary>Runs <c>shout</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The message, or empty to toggle hearing them.</param>
    public static void Shout(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        if (text.IsEmpty)
        {
            if ((ch.Comm & CommFlags.ShoutsOff) != 0)
            {
                SendToCharacter.WriteLine(context, "You can hear shouts again.");
                ch.Comm &= ~CommFlags.ShoutsOff;
            }
            else
            {
                SendToCharacter.WriteLine(context, "You will no longer hear shouts.");
                ch.Comm |= CommFlags.ShoutsOff;
            }

            return;
        }

        if ((ch.Comm & CommFlags.NoShout) != 0)
        {
            SendToCharacter.WriteLine(context, "You can't shout.");
            return;
        }

        if (Comm.RefuseCorner(context, ch))
        {
            return;
        }

        ch.Comm &= ~CommFlags.ShoutsOff;

        Comm.WaitState(ch, PulseConstants.PulseViolence);

        Act.Write(context, "You shout '{T$t{x'", ActTarget.ToChar, text: text);

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || ReferenceEquals(other, ch)
                || (other.Comm & (CommFlags.ShoutsOff | CommFlags.Quiet)) != 0)
            {
                continue;
            }

            Act.Write(context, "$n shouts '{T$t{x'", ActTarget.ToVictim, other, text: text);
        }
    }
}
