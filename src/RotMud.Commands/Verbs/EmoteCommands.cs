// Ported from RoT 1.4 (rot14-src/src/act_comm.c and rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The emote family: <c>pmote</c> and <c>pose</c> from <c>act_comm.c</c>, and <c>smote</c> from
/// <c>act_wiz.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>pmote</c> and <c>smote</c> are the same idea from two directions. <c>pmote</c> is a normal
/// emote with one twist: an observer who is named in the text sees their own name replaced by
/// <c>you</c>, so <c>pmote looks at bob</c> reads <c>Actor looks at you</c> to Bob. <c>smote</c>
/// is the other way round, a line the player writes in full third person, which must contain their
/// own name and is delivered verbatim to everyone with each observer's name rewritten the same way.
/// </para>
/// <para>
/// <c>pose</c> is the random class-flavoured line from <c>pose_table</c>, drawn from a band no
/// higher than the character's level, so a low-level character cannot show off a high-level pose.
/// </para>
/// </remarks>
public static class EmoteCommands
{
    /// <summary>Refusal for a player who has turned emotes off.</summary>
    public const string NoEmoteLine = "You can't show your emotions.";

    /// <summary>Refusal for an empty emote.</summary>
    public const string EmoteWhatLine = "Emote what?";

    /// <summary>Refusal for an <c>smote</c> that does not name its author.</summary>
    public const string SmoteNeedsNameLine = "You must include your name in an smote.";

    /// <summary>Runs <c>pmote</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The emote text.</param>
    public static void Pmote(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (RefuseNoEmote(context, actor) || RefuseEmpty(context, argument))
        {
            return;
        }

        Act.Write(context, "{c$n $t{x", ActTarget.ToChar, text: argument);

        if (actor.InRoom is not Room room)
        {
            return;
        }

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            // The source skips a mobile because it has no descriptor, so the rewrite is a player
            // courtesy only: a mobile observer gets the text as typed.
            if (other.IsNpc || ReferenceEquals(other, actor))
            {
                continue;
            }

            ReadOnlySpan<char> text = RewriteName(argument, other.Name);

            Act.Write(context.For(other), "{c$N $t{x", ActTarget.ToChar, victim: actor, text: text);
        }
    }

    /// <summary>Runs <c>smote</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The emote text, which must contain the speaker's own name.</param>
    public static void Smote(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (RefuseNoEmote(context, actor) || RefuseEmpty(context, argument))
        {
            return;
        }

        if (argument.IndexOf(actor.Name, StringComparison.Ordinal) < 0)
        {
            SendToCharacter.WriteLine(context, SmoteNeedsNameLine);
            return;
        }

        SendToCharacter.Write(context, argument);
        SendToCharacter.WriteBreak(context);

        if (actor.InRoom is not Room room)
        {
            return;
        }

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (other.IsNpc || ReferenceEquals(other, actor))
            {
                continue;
            }

            ReadOnlySpan<char> text = RewriteName(argument, other.Name);

            SendToCharacter.Write(context, other, text);
            SendToCharacter.WriteBreak(context, other);
        }
    }

    /// <summary>Runs <c>pose</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, as in the source.</param>
    public static void Pose(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        int band = Roll.Range(context.Generator, 0, Math.Min(actor.Level, PoseTable.BandCount - 1));

        Act.Write(context, PoseTable.Message(band, actor.Class, toRoom: false), ActTarget.ToChar);
        Act.Write(context, PoseTable.Message(band, actor.Class, toRoom: true), ActTarget.ToRoom);
    }

    /// <summary>
    /// Replaces one observer's name in an emote with <c>you</c>, the <c>strstr</c> loop both
    /// emotes run.
    /// </summary>
    /// <param name="text">Emote text as typed.</param>
    /// <param name="name">Observer's keyword list.</param>
    /// <returns>
    /// The text to send to that observer, or <paramref name="text"/> itself when the name does
    /// not appear.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The loop carries two courtesies past the plain replacement: a name followed by
    /// <c>'</c> becomes <c>your</c> and a name followed by <c>s</c> becomes <c>yours</c>, so
    /// <c>pmote takes bob's coin</c> reads <c>takes your coin</c> to Bob.
    /// </para>
    /// <para>
    /// The source buffers a partial name match in a separate array and flushes it on the next
    /// mismatched character. A partial match that reaches the end of the string is never flushed,
    /// so those trailing characters are dropped. That is kept, because the alternative is a
    /// rewritten line the original server never sent.
    /// </para>
    /// </remarks>
    public static string RewriteName(ReadOnlySpan<char> text, ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return new string(text);
        }

        int start = text.IndexOf(name, StringComparison.Ordinal);

        if (start < 0)
        {
            return new string(text);
        }

        StringBuilder builder = new(text.Length + 8);

        builder.Append(text[..start]);

        int matches = 0;
        Span<char> pending = stackalloc char[name.Length];
        int pendingLength = 0;

        for (int index = start; index < text.Length; index++)
        {
            char letter = text[index];

            if (letter == '\'' && matches == name.Length)
            {
                builder.Append('r');
                continue;
            }

            if (letter == 's' && matches == name.Length)
            {
                matches = 0;
                continue;
            }

            if (matches == name.Length)
            {
                matches = 0;
            }

            if (letter == name[matches])
            {
                matches++;
                pending[pendingLength++] = letter;

                if (matches == name.Length)
                {
                    builder.Append("you");
                    pendingLength = 0;
                }

                continue;
            }

            matches = 0;
            builder.Append(pending[..pendingLength]);
            builder.Append(letter);
            pendingLength = 0;
        }

        return builder.ToString();
    }

    private static bool RefuseNoEmote(in CommandContext context, Character actor)
    {
        if (actor.IsNpc || (actor.Comm & CommFlags.NoEmote) == 0)
        {
            return false;
        }

        SendToCharacter.WriteLine(context, NoEmoteLine);
        return true;
    }

    private static bool RefuseEmpty(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (!argument.IsEmpty)
        {
            return false;
        }

        SendToCharacter.WriteLine(context, EmoteWhatLine);
        return true;
    }
}
