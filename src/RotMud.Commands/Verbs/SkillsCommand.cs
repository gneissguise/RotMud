using RotMud.Commands.Interp;
using RotMud.Core.Domain;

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
/// The layout is the source's: one block per level beginning <c>Level %2d:</c>, two
/// entries per line, and a single trailing line break once every level is written.
/// </para>
/// </remarks>
public static class SkillsCommand
{
    private const int NameColumn = 18;
    private const int PercentColumn = 3;
    private const string Continuation = "\n\r          ";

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

        // One staging string per level, the same shape as the C skill_list array.
        string?[] lines = new string?[Levels.Hero];
        int[] columns = new int[Levels.Hero];
        bool found = false;

        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            int level = SkillTable.LevelOf(skill, character.Class);

            if (level >= Levels.Hero || SkillTable.IsSpell(skill) || !character.KnowsSkill(skill))
            {
                continue;
            }

            found = true;

            string entry = VerbText.Pad(SkillTable.NameOf(skill), NameColumn)
                + (character.Level < level
                    ? " n/a      "
                    : " " + VerbText.PadNumber(character.GetLearned(skill), PercentColumn) + "%      ");

            if (lines[level] is null)
            {
                lines[level] = "\n\rLevel " + VerbText.PadNumber(level, 2) + ": " + entry;
                continue;
            }

            if (++columns[level] % 2 == 0)
            {
                lines[level] += Continuation;
            }

            lines[level] += entry;
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, "You know no skills.");
            return;
        }

        for (int level = 0; level < Levels.Hero; level++)
        {
            if (lines[level] is not null)
            {
                SendToCharacter.Write(context, lines[level]);
            }
        }

        SendToCharacter.WriteLine(context, "");
    }
}
