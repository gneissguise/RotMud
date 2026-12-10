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
        Character actor = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        if (!actor.IsNpc && (actor.Comm & CommFlags.NoEmote) != 0)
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
        Character actor = context.Character;

        if ((actor.Comm & CommFlags.NoShout) != 0)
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

        if (Comm.RefuseCorner(context, actor))
        {
            return;
        }

        Act.Write(context, "You yell '{T$t{x'", ActTarget.ToChar, text: text);

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || ReferenceEquals(other, actor)
                || other.InRoom is null
                || !ReferenceEquals(other.InRoom.Area, actor.InRoom?.Area)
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
        Character actor = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        if (text.IsEmpty)
        {
            if ((actor.Comm & CommFlags.ShoutsOff) != 0)
            {
                SendToCharacter.WriteLine(context, "You can hear shouts again.");
                actor.Comm &= ~CommFlags.ShoutsOff;
            }
            else
            {
                SendToCharacter.WriteLine(context, "You will no longer hear shouts.");
                actor.Comm |= CommFlags.ShoutsOff;
            }

            return;
        }

        if ((actor.Comm & CommFlags.NoShout) != 0)
        {
            SendToCharacter.WriteLine(context, "You can't shout.");
            return;
        }

        if (Comm.RefuseCorner(context, actor))
        {
            return;
        }

        actor.Comm &= ~CommFlags.ShoutsOff;

        Comm.WaitState(actor, PulseConstants.PulseViolence);

        Act.Write(context, "You shout '{T$t{x'", ActTarget.ToChar, text: text);

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || ReferenceEquals(other, actor)
                || (other.Comm & (CommFlags.ShoutsOff | CommFlags.Quiet)) != 0)
            {
                continue;
            }

            Act.Write(context, "$n shouts '{T$t{x'", ActTarget.ToVictim, other, text: text);
        }
    }
}
