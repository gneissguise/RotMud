using System.Globalization;
using System.Text;
using RotMud.Core.Domain;

namespace RotMud.Core.Progression;

/// <summary>
/// The cost listings the character generator shows: the <c>list_group_costs</c>,
/// <c>list_group_chosen</c>, <c>do_groups</c>, and <c>do_skills</c> ports from
/// <c>skills.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// These run once per typed creation prompt, never on a pulse, so they assemble ordinary
/// strings the way <c>score</c> and <c>skills</c> do. The columns are the source's own
/// <c>%-18s</c>, <c>%-5d</c>, and <c>%-20s</c> shapes with three entries to a row, and the
/// line breaks are the C's <c>\n\r</c> pairs so the transport's normaliser can turn them
/// into frame breaks.
/// </para>
/// <para>
/// A group is offered only when the character has not been granted it and the class pays
/// something for it, and a skill likewise, which is the filter <c>list_group_costs</c>
/// applies. A spell is never offered, because the source tests for <c>spell_null</c>.
/// </para>
/// </remarks>
public static class GroupCosts
{
    /// <summary>The <c>exp_per_level</c> ceiling <c>parse_gen_groups</c> refuses to cross.</summary>
    public const long ExpPerLevelLimit = 500_000;

    /// <summary>Width of a name column in the two cost tables.</summary>
    public const int NameColumn = 18;

    /// <summary>Width of a cost column in the two cost tables.</summary>
    public const int CostColumn = 5;

    /// <summary>Width of a name column in the <c>groups</c> and <c>info</c> listings.</summary>
    public const int MemberColumn = 20;

    /// <summary>Entries per row in every listing here.</summary>
    public const int ColumnsPerRow = 3;

    private const string Break = "\n\r";
    private const string Continuation = "\n\r          ";
    private const int SkillPercentColumn = 3;

    /// <summary>
    /// Writes <c>list_group_costs</c>: every group and skill the character has not taken
    /// yet, with what the class pays for it, then the two running totals.
    /// </summary>
    /// <param name="character">Character being built.</param>
    /// <param name="menu">Choices made so far.</param>
    /// <param name="output">Receives the text.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void ListAvailable(Character character, GroupMenu menu, StringBuilder output)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(output);

        output.Append(Pad("group", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Pad("group", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Pad("group", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Break);

        int column = 0;

        for (int group = 0; group < GroupTable.Count; group++)
        {
            int rating = GroupTable.RatingOf(group, character.Class);

            if (menu.IsGroupChosen(group) || character.KnowsGroup(group) || rating < 1)
            {
                continue;
            }

            WriteEntry(output, GroupTable.NameOf(group), rating, NameColumn, ref column);
        }

        if (column % ColumnsPerRow != 0)
        {
            output.Append(Break);
        }

        output.Append(Break);

        column = 0;

        output.Append(Pad("skill", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Pad("skill", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Pad("skill", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Break);

        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            int rating = SkillTable.RatingOf(skill, character.Class);

            if (menu.IsSkillChosen(skill)
                || character.GetLearned(skill) != 0
                || SkillTable.IsSpell(skill)
                || rating < 1)
            {
                continue;
            }

            WriteEntry(output, SkillTable.NameOf(skill), rating, NameColumn, ref column);
        }

        if (column % ColumnsPerRow != 0)
        {
            output.Append(Break);
        }

        output.Append(Break);
        WriteTotals(character, output);
    }

    /// <summary>
    /// Writes <c>list_group_chosen</c>: everything the menu has bought so far.
    /// </summary>
    /// <param name="character">Character being built.</param>
    /// <param name="menu">Choices made so far.</param>
    /// <param name="output">Receives the text.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void ListChosen(Character character, GroupMenu menu, StringBuilder output)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(output);

        output.Append(Pad("group", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Pad("group", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Pad("group", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(Break);

        int column = 0;

        for (int group = 0; group < GroupTable.Count; group++)
        {
            int rating = GroupTable.RatingOf(group, character.Class);

            if (!menu.IsGroupChosen(group) || rating < 1)
            {
                continue;
            }

            WriteEntry(output, GroupTable.NameOf(group), rating, NameColumn, ref column);
        }

        if (column % ColumnsPerRow != 0)
        {
            output.Append(Break);
        }

        output.Append(Break);

        column = 0;

        output.Append(Pad("skill", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Pad("skill", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(' ')
            .Append(Pad("skill", NameColumn))
            .Append(' ')
            .Append(Pad("cp", CostColumn))
            .Append(Break);

        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            int rating = SkillTable.RatingOf(skill, character.Class);

            if (!menu.IsSkillChosen(skill) || rating < 1)
            {
                continue;
            }

            WriteEntry(output, SkillTable.NameOf(skill), rating, NameColumn, ref column);
        }

        if (column % ColumnsPerRow != 0)
        {
            output.Append(Break);
        }

        output.Append(Break);
        WriteTotals(character, output);
    }

    /// <summary>
    /// Writes <c>do_groups</c>, the body of the menu's <c>info</c> word and of the
    /// <c>groups</c> verb.
    /// </summary>
    /// <param name="character">Character being built.</param>
    /// <param name="argument">Group name, empty for what is held, or <c>all</c>.</param>
    /// <param name="output">Receives the text.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void ListGroups(Character character, ReadOnlySpan<char> argument, StringBuilder output)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(output);

        output.Append("Use the class command (help class) for a listing")
            .Append(Break)
            .Append("more in tune with your current character.")
            .Append(Break)
            .Append(Break);

        int column = 0;

        if (argument.IsEmpty)
        {
            for (int group = 0; group < GroupTable.Count; group++)
            {
                if (!character.KnowsGroup(group))
                {
                    continue;
                }

                WriteMember(output, GroupTable.NameOf(group), ref column);
            }

            CloseRow(output, column);

            output.Append("Creation points: ")
                .Append(Number(character.CreationPoints))
                .Append(Break);

            return;
        }

        if (argument.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            for (int group = 0; group < GroupTable.Count; group++)
            {
                WriteMember(output, GroupTable.NameOf(group), ref column);
            }

            CloseRow(output, column);
            return;
        }

        int found = GroupTable.Lookup(argument);

        if (found < 0)
        {
            output.Append("No group of that name exist.")
                .Append(Break)
                .Append("Type 'groups all' or 'info all' for a full listing.")
                .Append(Break);

            return;
        }

        foreach (string member in GroupTable.MembersOf(found))
        {
            WriteMember(output, member, ref column);
        }

        CloseRow(output, column);
    }

    /// <summary>
    /// Writes <c>do_skills</c>: the skills the character knows, grouped by the level the
    /// class learns them at.
    /// </summary>
    /// <param name="character">Character whose learned table is listed.</param>
    /// <param name="output">Receives the text.</param>
    /// <returns><see langword="false"/> when the character knows no skill at all.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// A skill learned ahead of the character's level prints <c>n/a</c> instead of a
    /// percentage, which is what a character still in the generator always sees because it
    /// is level zero. Spells are the <c>spells</c> command's job.
    /// </remarks>
    public static bool ListSkills(Character character, StringBuilder output)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(output);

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

            string entry = Pad(SkillTable.NameOf(skill), NameColumn)
                + (character.Level < level
                    ? " n/a      "
                    : " " + Number(character.GetLearned(skill)).PadLeft(SkillPercentColumn, ' ') + "%      ");

            if (lines[level] is null)
            {
                lines[level] = Break + "Level " + Number(level).PadLeft(2, ' ') + ": " + entry;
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
            return false;
        }

        for (int level = 0; level < Levels.Hero; level++)
        {
            if (lines[level] is not null)
            {
                output.Append(lines[level]);
            }
        }

        output.Append(Break);
        return true;
    }

    private static void WriteTotals(Character character, StringBuilder output)
    {
        output.Append("Creation points: ")
            .Append(Number(character.CreationPoints))
            .Append(Break)
            .Append("Experience per level: ")
            .Append(Number(Experience.Cost(character)))
            .Append(Break);
    }

    private static void WriteEntry(
        StringBuilder output,
        ReadOnlySpan<char> name,
        int rating,
        int width,
        ref int column)
    {
        output.Append(Pad(name, width))
            .Append(' ')
            .Append(Number(rating).PadRight(CostColumn, ' '))
            .Append(' ');

        if (++column % ColumnsPerRow == 0)
        {
            output.Append(Break);
        }
    }

    private static void WriteMember(StringBuilder output, ReadOnlySpan<char> name, ref int column)
    {
        output.Append(Pad(name, MemberColumn)).Append(' ');

        if (++column % ColumnsPerRow == 0)
        {
            output.Append(Break);
        }
    }

    private static void CloseRow(StringBuilder output, int column)
    {
        if (column % ColumnsPerRow != 0)
        {
            output.Append(Break);
        }
    }

    private static string Pad(ReadOnlySpan<char> text, int width)
    {
        string value = text.ToString();
        return value.Length >= width ? value : value.PadRight(width, ' ');
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
