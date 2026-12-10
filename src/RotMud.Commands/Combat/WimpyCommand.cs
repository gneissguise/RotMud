// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;

namespace RotMud.Commands.Combat;

/// <summary>
/// The <c>do_wimpy</c> port from <c>act_info.c:3519</c>: how hurt a character lets themselves
/// get before they run.
/// </summary>
/// <remarks>
/// With no argument the threshold is a fifth of the character's maximum hit points. A
/// negative value and more than half the maximum are both refused with the source's own
/// remarks, which is why the two refusals read as jokes.
/// </remarks>
public static class WimpyCommand
{
    /// <summary>Runs <c>wimpy</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional hit point threshold.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);
        int wimpy = word.IsEmpty ? actor.Vitals.MaxHit / 5 : Parse(word);

        if (wimpy < 0)
        {
            SendToCharacter.WriteLine(context, "Your courage exceeds your wisdom.");
            return;
        }

        if (wimpy > actor.Vitals.MaxHit / 2)
        {
            SendToCharacter.WriteLine(context, "Such cowardice ill becomes you.");
            return;
        }

        actor.Wimpy = wimpy;

        Span<char> buffer = stackalloc char[64];
        PhraseBuilder phrase = new(buffer);
        phrase.Append("Wimpy set to ");
        phrase.Append(wimpy);
        phrase.Append(" hit points.");
        SendToCharacter.WriteLine(context, phrase.Text);
    }

    /// <summary>Reads a number the way <c>atoi</c> does, answering zero for anything else.</summary>
    private static int Parse(ReadOnlySpan<char> word) =>
        int.TryParse(word, out int value) ? value : 0;
}
