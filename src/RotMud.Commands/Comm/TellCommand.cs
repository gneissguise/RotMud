// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobProg;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The <c>do_tell</c> and <c>do_reply</c> ports: the private channel, with every way it can be
/// held instead of delivered.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The delivery core is shared because the source duplicates it: <c>reply</c> differs only in
/// who the target is, which two sentences go out, and that it does not check the sender for
/// deafness. Everything else, including the AFK hold, the fight hold, and the link-dead hold,
/// is the same.
/// </para>
/// <para>
/// A recipient who named the speaker in <c>forget</c> hears nothing, and the speaker is told the
/// message was not heard. That gate sits after the link-dead hold and before the recipient's own
/// settings, which is the order <c>do_tell</c> takes.
/// </para>
/// </remarks>
public static class TellCommand
{
    /// <summary>Runs <c>tell</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target and message.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        // The source tests NOTELL and DEAF together, so its separate deaf refusal below
        // can never be reached; the port keeps the reachable one only.
        if ((actor.Comm & (CommFlags.NoTell | CommFlags.Deaf)) != 0)
        {
            SendToCharacter.WriteLine(context, "Your message didn't get through.");
            return;
        }

        if (Comm.RefuseQuiet(context, actor))
        {
            return;
        }

        if (Comm.RefuseCorner(context, actor))
        {
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> text);

        if (name.IsEmpty || text.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Tell whom what?");
            return;
        }

        Character? victim = Comm.FindWorld(context, actor, name);

        // A player may be told from anywhere, a mobile only face to face.
        if (victim is null || (victim.IsNpc && !ReferenceEquals(victim.InRoom, actor.InRoom)))
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        Deliver(
            context,
            actor,
            victim,
            text,
            "You tell $N '{W$t{x'",
            "$n tells you '{W$t{x'");
    }

    /// <summary>Runs <c>reply</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message.</param>
    public static void Reply(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if ((actor.Comm & CommFlags.NoTell) != 0)
        {
            SendToCharacter.WriteLine(context, "Your message didn't get through.");
            return;
        }

        if (Comm.RefuseCorner(context, actor))
        {
            return;
        }

        if (actor.Reply is not Character victim)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        ReadOnlySpan<char> text = argument.Trim();

        Deliver(
            context,
            actor,
            victim,
            text,
            "You reply to $N '{W$t{x'",
            "$n replys to you '{W$t{x'");
    }

    /// <summary>
    /// Hands one tell to its recipient or holds it, the tail both verbs share.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Speaker.</param>
    /// <param name="victim">Recipient.</param>
    /// <param name="text">What was said.</param>
    /// <param name="selfFormat">Line for the speaker.</param>
    /// <param name="otherFormat">Line for the recipient, using <c>$n</c> and <c>$t</c>.</param>
    private static void Deliver(
        in CommandContext context,
        Character actor,
        Character victim,
        ReadOnlySpan<char> text,
        string selfFormat,
        string otherFormat)
    {
        // The source tests for a missing descriptor before anything else, because a player
        // whose link has gone is still in the world and still has a name to tell.
        if (!victim.IsNpc
            && context.Connections is { } connections
            && !connections.HasSession(victim))
        {
            Act.Write(
                context,
                "$N seems to have misplaced $S link...try again later.",
                ActTarget.ToChar,
                victim);

            Comm.BufferTell(actor, victim, text);
            return;
        }

        // A player who has forgotten the speaker hears nothing, and the speaker is told why.
        if (!victim.IsNpc && victim.IsForgotten(actor.Name))
        {
            Act.Write(context, "$N doesn't seem to be listening to you.", ActTarget.ToChar, victim);
            return;
        }

        if ((victim.Comm & (CommFlags.Quiet | CommFlags.Deaf)) != 0 && !actor.IsImmortal)
        {
            Act.Write(context, "$E is not receiving tells.", ActTarget.ToChar, victim);
            return;
        }

        if ((victim.Comm & CommFlags.Afk) != 0)
        {
            if (victim.IsNpc)
            {
                Act.Write(context, "$E is AFK, and not receiving tells.", ActTarget.ToChar, victim);
                return;
            }

            Act.Write(
                context,
                "$E is AFK, but your tell will go through when $E returns.",
                ActTarget.ToChar,
                victim);

            Comm.BufferTell(actor, victim, text);
            return;
        }

        if ((victim.Comm & CommFlags.Store) != 0 && victim.Fighting is not null)
        {
            if (victim.IsNpc)
            {
                Act.Write(
                    context,
                    "$E is fighting, and not receiving tells.",
                    ActTarget.ToChar,
                    victim);

                return;
            }

            Act.Write(
                context,
                "$E is fighting, but your tell will go through when $E finishes.",
                ActTarget.ToChar,
                victim);

            Comm.BufferTell(actor, victim, text);
            return;
        }

        Act.Write(context, selfFormat, ActTarget.ToChar, victim, text: text);
        Act.Write(context, otherFormat, ActTarget.ToVictim, victim, text: text);

        victim.Reply = actor;

        // A tell to a mobile reaches it as speech, which is the one way a program can be
        // listening to something a player said to it alone.
        if (!actor.IsNpc && victim.IsNpc && Triggers.Has(victim, MobProgTrigger.Speech))
        {
            Triggers.ActLine(context, victim, actor, null, null, null, text, MobProgTrigger.Speech);
        }

        Comm.WaitState(actor, Comm.ChannelWait(actor.Level));
    }
}
