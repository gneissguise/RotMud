using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_help</c> port from <c>act_info.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The lookup is a keyword scan, not a dictionary hit: every argument word must
/// prefix-match some keyword of the entry, and lower-level entries are invisible.
/// The <c>diku</c>, <c>merc</c>, <c>rom</c>, and <c>rot</c> entries are licence
/// material and must stay readable by every player.
/// </para>
/// </remarks>
public static class HelpCommand
{
    /// <summary>Runs <c>help</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Topic words, already trimmed by the interpreter.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> topic = argument.Trim();

        if (topic.IsEmpty)
        {
            topic = "summary";
        }

        int trust = TrustResolver.Resolve(character);

        foreach (HelpData help in context.World.Helps)
        {
            if (help.Level > trust || !KeywordResolver.IsName(topic, help.Keywords))
            {
                continue;
            }

            // A negative level marks an entry that is not gated and is not meant
            // to print its keyword header, which is how the credit entries are
            // stored.
            if (help.Level >= 0 && !topic.Equals("imotd", StringComparison.OrdinalIgnoreCase))
            {
                SendToCharacter.Write(context, help.Keywords);
                SendToCharacter.WriteBreak(context);
            }

            ReadOnlySpan<char> text = help.Text.AsSpan();
            if (!text.IsEmpty && text[0] == '.')
            {
                text = text[1..];
            }

            // do_help ends in page_to_char, so a long entry pages rather than scrolling past.
            context.Sink.Page(character, text);
            return;
        }

        SendToCharacter.WriteLine(context, "No help on that word.");
    }
}
