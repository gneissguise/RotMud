// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The shared pieces of the communication verbs: who may hear a channel, what a cornered
/// player is told, and how far a message travels.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Every channel in <c>act_comm.c</c> repeats the same five checks in the same order, and the
/// order is what the player sees: quiet before revocation, revocation before the profanity
/// screen, the screen before the corner. Keeping them here means a channel cannot drift.
/// </para>
/// <para>
/// The forget list is honoured by the channel broadcast, which skips a speaker the recipient
/// named in <c>forget</c>, and <c>channels</c> reports the snoop-proof flag. The one difference
/// this file records is the link-dead hold: ROT 1.4 keeps a character in the world with no
/// descriptor and buffers what is said to them, while the port detaches a character whose socket
/// dies and drops text for the absent.
/// </para>
/// </remarks>
public static class Comm
{
    /// <summary>The line a mortal in the corner room gets instead of being heard.</summary>
    public const string CornerRefusal = "Just keep your nose in the corner like a good little player.";

    /// <summary>How many letters of a channel message a speaker with no level can keep.</summary>
    private const int MinimumWait = 2;

    /// <summary>Whether a channel message is refused for quiet mode.</summary>
    /// <param name="context">Command context of the speaker.</param>
    /// <param name="actor">Speaker.</param>
    /// <returns>Whether the verb must stop.</returns>
    public static bool RefuseQuiet(in CommandContext context, Character actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if ((actor.Comm & CommFlags.Quiet) == 0)
        {
            return false;
        }

        SendToCharacter.WriteLine(context, "You must turn off quiet mode first.");
        return true;
    }

    /// <summary>Whether the gods have taken the speaker's channels away.</summary>
    /// <param name="context">Command context of the speaker.</param>
    /// <param name="actor">Speaker.</param>
    /// <returns>Whether the verb must stop.</returns>
    public static bool RefuseRevoked(in CommandContext context, Character actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if ((actor.Comm & CommFlags.NoChannels) == 0)
        {
            return false;
        }

        SendToCharacter.WriteLine(context, "The gods have revoked your channel priviliges.");
        return true;
    }

    /// <summary>Whether a mortal is speaking from the corner room.</summary>
    /// <param name="context">Command context of the speaker.</param>
    /// <param name="actor">Speaker.</param>
    /// <returns>Whether the verb must stop.</returns>
    public static bool RefuseCorner(in CommandContext context, Character actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.IsImmortal || actor.InRoom?.Prototype.Vnum != RoomVnums.Corner)
        {
            return false;
        }

        SendToCharacter.WriteLine(context, CornerRefusal);
        return true;
    }

    /// <summary>Whether a line carries one of the two words the channels screen for.</summary>
    /// <param name="text">Message being sent.</param>
    /// <returns><see langword="true"/> when a mortal may not send it.</returns>
    /// <remarks>
    /// The source runs sixteen separate <c>str_infix</c>, <c>str_prefix</c>, <c>str_suffix</c>,
    /// and <c>str_cmp</c> tests to catch the word alone, at either end, or between spaces.
    /// </remarks>
    public static bool IsProfane(ReadOnlySpan<char> text)
    {
        ReadOnlySpan<char> trimmed = text.Trim();

        return IsProfaneWord(trimmed, "fuck") || IsProfaneWord(trimmed, "shit");
    }

    /// <summary>The lag a channel message costs, in pulses.</summary>
    /// <param name="level">Speaker's level.</param>
    /// <returns>At least two pulses, and fewer as the speaker rises.</returns>
    public static int ChannelWait(int level) => Math.Max(MinimumWait, 9 - level);

    /// <summary>Applies a channel message's lag, never shortening a longer wait.</summary>
    /// <param name="actor">Speaker.</param>
    /// <param name="pulses">Pulses of lag to apply.</param>
    public static void WaitState(Character actor, int pulses)
    {
        ArgumentNullException.ThrowIfNull(actor);

        actor.Wait = Math.Max(actor.Wait, pulses);
    }

    /// <summary>Finds a character anywhere in the world, the <c>get_char_world</c> port.</summary>
    /// <param name="context">Command context of the searcher.</param>
    /// <param name="actor">Searcher.</param>
    /// <param name="argument">Keyword list, optionally led by a number.</param>
    /// <returns>The character, or null when nothing matches.</returns>
    /// <remarks>
    /// A character in the same room wins outright. Beyond that the world list is scanned from
    /// its end backwards, because the source head-links <c>char_list</c> (<c>db.c:2228</c>) and
    /// so reaches the newest character first, which is why a tell to a name two players share
    /// reaches the newer one here as it does there. Milestone 11.18 in <c>ROADMAP.md</c>.
    /// </remarks>
    public static Character? FindWorld(in CommandContext context, Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (RoomSearch.FindCharacter(context, actor.InRoom, argument) is Character near)
        {
            return near;
        }

        int number = ArgumentReader.NumberArgument(argument, out ReadOnlySpan<char> name);
        int count = 0;

        for (int index = context.World.Characters.Count - 1; index >= 0; index--)
        {
            Character other = context.World.Characters[index];

            if (other.InRoom is null
                || !Visibility.CanSee(actor, other, context.World)
                || !KeywordResolver.IsName(name, other.Name))
            {
                continue;
            }

            if (++count == number)
            {
                return other;
            }
        }

        return null;
    }

    /// <summary>
    /// Holds a tell for a recipient who cannot read it yet, the <c>add_buf</c> half of
    /// <c>do_tell</c>.
    /// </summary>
    /// <param name="speaker">Character sending the tell.</param>
    /// <param name="recipient">Character receiving it.</param>
    /// <param name="text">What was said.</param>
    public static void BufferTell(Character speaker, Character recipient, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(speaker);
        ArgumentNullException.ThrowIfNull(recipient);

        string line = string.Concat(
            SendToCharacter.Pers(speaker),
            " tells you '{U",
            text,
            "{x'");

        recipient.BufferedTells.Add(char.ToUpperInvariant(line[0]) + line[1..]);
    }

    private static bool IsProfaneWord(ReadOnlySpan<char> text, ReadOnlySpan<char> word)
    {
        // The word alone, then alone with a full stop or an exclamation mark.
        if (text.Equals(word, StringComparison.OrdinalIgnoreCase)
            || EqualsWithTail(text, word, '.')
            || EqualsWithTail(text, word, '!'))
        {
            return true;
        }

        // At the start of the line.
        if (text.Length > word.Length
            && text[word.Length] == ' '
            && text.StartsWith(word, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // At the end of the line, with or without punctuation, or between two spaces.
        int last = text.Length - 1;

        if (last > 0 && (text[last] == '.' || text[last] == '!'))
        {
            last--;
        }

        int start = last + 1 - word.Length;

        if (start >= 0
            && start + word.Length <= text.Length
            && text.Slice(start, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase))
        {
            if (start > 0 && text[start - 1] == ' ')
            {
                return true;
            }
        }

        for (int index = 1; index + word.Length + 1 < text.Length; index++)
        {
            if (text[index - 1] == ' '
                && text[index + word.Length] == ' '
                && text.Slice(index, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool EqualsWithTail(ReadOnlySpan<char> text, ReadOnlySpan<char> word, char tail) =>
        text.Length == word.Length + 1
        && text[^1] == tail
        && text[..^1].Equals(word, StringComparison.OrdinalIgnoreCase);
}
