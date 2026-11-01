using System.Text;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_skills</c> port from <c>skills.c:344</c>: the skills a character knows,
/// grouped by the level the class learns them at.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Only non-spell entries below hero level that the character has learned appear, which
/// is the source filter. A skill learned ahead of the character's level prints
/// <c>n/a</c> instead of a percentage. Spells are the <c>spells</c> command's job.
/// </para>
/// <para>
/// The composition lives in <see cref="GroupCosts.ListSkills"/> because the character
/// generator prints the same sheet at its first customization prompt; this verb only
/// decides where the text goes.
/// </para>
/// </remarks>
public static class SkillsCommand
{
    /// <summary>Runs <c>skills</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_skills</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character character = context.Character;

        if (character.IsNpc)
        {
            return;
        }

        StringBuilder output = new();

        if (!GroupCosts.ListSkills(character, output))
        {
            SendToCharacter.WriteLine(context, "You know no skills.");
            return;
        }

        SendToCharacter.Write(context, output.ToString());
    }
}
