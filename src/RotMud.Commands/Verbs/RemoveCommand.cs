using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_remove</c> port from <c>act_obj.c:2547</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>remove &lt;obj&gt;</c> takes one worn object off; <c>remove all</c> and
/// <c>remove all.&lt;obj&gt;</c> clear every worn object that matches. The low-level
/// transition is <see cref="WearCommand.Unwear"/>, because <c>do_wear</c> needs the same
/// helper when it replaces what a slot already holds.
/// </para>
/// </remarks>
public static class RemoveCommand
{
    /// <summary>Runs <c>remove</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object name, or an <c>all</c> form.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Remove what?");
            return;
        }

        if (!ObjectSearch.IsAll(word, out ReadOnlySpan<char> keyword))
        {
            GameObject? item = ObjectSearch.FindWorn(character, word);

            if (item is null)
            {
                SendToCharacter.WriteLine(context, "You do not have that item.");
                return;
            }

            WearCommand.Unwear(context, character, item.WearLoc, true);
            return;
        }

        bool found = false;
        GameObject? worn = character.Carrying;

        while (worn is not null)
        {
            GameObject? next = worn.NextContent;

            if (worn.WearLoc != WearSlots.None
                && ObjectSearch.MatchesAll(worn, keyword)
                && Visibility.CanSeeObject(character, worn))
            {
                found = true;
                WearCommand.Unwear(context, character, worn.WearLoc, true);
            }

            worn = next;
        }

        if (!found)
        {
            SendToCharacter.WriteLine(
                context,
                keyword.IsEmpty
                    ? "You are not wearing anything."
                    : "You are not wearing any " + keyword.ToString() + ".");
        }
    }
}
