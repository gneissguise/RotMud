using System.Text;
using RotMud.Core.Domain;

namespace RotMud.Core.Progression;

/// <summary>
/// The customization menu a new character walks: the <c>gen_data</c> record and
/// <c>parse_gen_groups</c> port from <c>skills.c</c>, plus the <c>done</c> branch that
/// <c>nanny</c> keeps outside the parser.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source keeps two ledgers that always hold the same figure, <c>gen_data</c>'s
/// <c>points_chosen</c> and <c>pcdata</c>'s <c>points</c>, because every branch of
/// <c>parse_gen_groups</c> moves both by the same rating. Here the character's
/// <see cref="Character.CreationPoints"/> is the one ledger, and the menu only tracks which
/// groups and skills were bought, which is the rest of <c>gen_data</c>.
/// </para>
/// <para>
/// Two departures from the source, both recorded because they change what a player sees.
/// The <c>drop</c> branch re-adds the groups and skills still chosen afterwards; the C tries
/// to do this but indexes its loop with the group it just dropped, so the loop never runs
/// and a drop can strip a skill another bought group still pays for. And the <c>done</c>
/// word must be spelled out, because <c>nanny</c> tests it with <c>str_cmp</c> before the
/// parser ever sees the line, so <c>don</c> falls through to the parser and is refused.
/// </para>
/// </remarks>
public sealed class GroupMenu
{
    /// <summary>
    /// The creation point total at or above which <c>done</c> stops topping training up,
    /// from the <c>ch-&gt;pcdata-&gt;points &lt; 40</c> test.
    /// </summary>
    public const int FreePoints = 40;

    private readonly bool[] _groupsChosen;
    private readonly bool[] _skillsChosen;

    /// <summary>Opens the menu for a character that has just finished the alignment prompt.</summary>
    /// <param name="character">Character being built.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public GroupMenu(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        Character = character;
        _groupsChosen = new bool[GroupTable.Count];
        _skillsChosen = new bool[SkillTable.Count];
    }

    /// <summary>Character the choices are being spent on.</summary>
    public Character Character { get; }

    /// <summary>Whether the menu has bought a group.</summary>
    /// <param name="group">Group index.</param>
    /// <returns><see langword="false"/> when the index is out of range or unpurchased.</returns>
    public bool IsGroupChosen(int group) =>
        (uint)group < (uint)_groupsChosen.Length && _groupsChosen[group];

    /// <summary>Whether the menu has bought a skill on its own.</summary>
    /// <param name="skill">Skill slot.</param>
    /// <returns><see langword="false"/> when the slot is out of range or unpurchased.</returns>
    public bool IsSkillChosen(int skill) =>
        (uint)skill < (uint)_skillsChosen.Length && _skillsChosen[skill];

    /// <summary>
    /// Runs one line of <c>parse_gen_groups</c>.
    /// </summary>
    /// <param name="line">Line the player typed, with the <c>done</c> word already handled.</param>
    /// <param name="output">Receives the text to send back.</param>
    /// <param name="help">
    /// Resolves a help topic to its body, or <see langword="null"/> when no entry matches.
    /// </param>
    /// <returns><see langword="true"/> when the line was one of the menu's own words.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public bool Parse(ReadOnlySpan<char> line, StringBuilder output, Func<string, string?> help)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(help);

        SplitWord(line, out ReadOnlySpan<char> word, out ReadOnlySpan<char> rest);

        if (word.IsEmpty)
        {
            return false;
        }

        // The order is the source's, and it matters: "l" reaches list and never learned.
        if (IsPrefixOf(word, "help"))
        {
            WriteHelp(rest.IsEmpty ? "group help" : rest.ToString(), output, help);
            return true;
        }

        if (IsPrefixOf(word, "add"))
        {
            Add(rest, output);
            return true;
        }

        // drop is the one word the source compares in full.
        if (word.Equals("drop", StringComparison.OrdinalIgnoreCase))
        {
            Drop(rest, output);
            return true;
        }

        if (IsPrefixOf(word, "premise"))
        {
            WriteHelp("premise", output, help);
            return true;
        }

        if (IsPrefixOf(word, "list"))
        {
            GroupCosts.ListAvailable(Character, this, output);
            return true;
        }

        if (IsPrefixOf(word, "learned"))
        {
            GroupCosts.ListChosen(Character, this, output);
            return true;
        }

        if (IsPrefixOf(word, "info"))
        {
            GroupCosts.ListGroups(Character, rest, output);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Closes the menu, the <c>done</c> branch of <c>CON_GEN_GROUPS</c>.
    /// </summary>
    /// <param name="output">Receives the text to send back.</param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    /// <remarks>
    /// The training top-up is written here because the source writes it here, but it does
    /// not survive the end of creation: <c>CON_READ_MOTD</c> sets <c>ch-&gt;train = 23</c>
    /// for every level zero character a moment later, which is what
    /// <see cref="CharacterCreation.Finish"/> reproduces.
    /// </remarks>
    public void Done(StringBuilder output)
    {
        ArgumentNullException.ThrowIfNull(output);

        output.Append("Creation points: ")
            .Append(Character.CreationPoints.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Append("\n\r");

        if (Character.CreationPoints < FreePoints)
        {
            Character.Train = (FreePoints - Character.CreationPoints + 1) / 2;
        }

        output.Append("Experience per level: ")
            .Append(Experience.Cost(Character).ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Append("\n\r");
    }

    private void Add(ReadOnlySpan<char> name, StringBuilder output)
    {
        if (name.IsEmpty)
        {
            output.Append("You must provide a skill name.\n\r");
            return;
        }

        int group = GroupTable.Lookup(name);

        if (group >= 0)
        {
            int rating = GroupTable.RatingOf(group, Character.Class);

            if (IsGroupChosen(group) || Character.KnowsGroup(group))
            {
                output.Append("You already know that group!\n\r");
                return;
            }

            if (rating < 1)
            {
                output.Append("That group is not available.\n\r");
                return;
            }

            if (Experience.CostAt(Character, Character.CreationPoints + rating)
                > GroupCosts.ExpPerLevelLimit)
            {
                output.Append("That will take you over the Exp/Level limit.\n\r");
                return;
            }

            output.Append(GroupTable.NameOf(group))
                .Append(" group added\n\r");

            _groupsChosen[group] = true;
            Character.CreationPoints += rating;
            SkillGrants.AddGroup(Character, group);
            return;
        }

        int skill = SkillTable.Lookup(name);

        if (skill < 0)
        {
            output.Append("No skills or groups by that name...\n\r");
            return;
        }

        int cost = SkillTable.RatingOf(skill, Character.Class);

        if (IsSkillChosen(skill) || Character.GetLearned(skill) > 0)
        {
            output.Append("You already know that skill!\n\r");
            return;
        }

        if (cost < 1 || SkillTable.IsSpell(skill))
        {
            output.Append("That skill is not available.\n\r");
            return;
        }

        output.Append(SkillTable.NameOf(skill))
            .Append(" skill added\n\r");

        _skillsChosen[skill] = true;
        Character.CreationPoints += cost;
        Character.SetLearned(skill, 1);
    }

    private void Drop(ReadOnlySpan<char> name, StringBuilder output)
    {
        if (name.IsEmpty)
        {
            output.Append("You must provide a skill to drop.\n\r");
            return;
        }

        int group = GroupTable.Lookup(name);

        if (group >= 0 && IsGroupChosen(group))
        {
            output.Append("Group dropped.\n\r");

            _groupsChosen[group] = false;
            Character.CreationPoints -= GroupTable.RatingOf(group, Character.Class);
            SkillGrants.RemoveGroup(Character, group);
            RestoreChosen();
            return;
        }

        int skill = SkillTable.Lookup(name);

        if (skill >= 0 && IsSkillChosen(skill))
        {
            output.Append("Skill dropped.\n\r");

            _skillsChosen[skill] = false;
            Character.CreationPoints -= SkillTable.RatingOf(skill, Character.Class);
            Character.SetLearned(skill, 0);
            return;
        }

        output.Append("You haven't bought any such skill or group.\n\r");
    }

    /// <summary>
    /// Re-applies everything still chosen, which is the loop the source writes with the
    /// wrong index.
    /// </summary>
    private void RestoreChosen()
    {
        for (int group = 0; group < _groupsChosen.Length; group++)
        {
            if (_groupsChosen[group])
            {
                SkillGrants.AddGroup(Character, group);
            }
        }

        for (int skill = 0; skill < _skillsChosen.Length; skill++)
        {
            if (_skillsChosen[skill] && !Character.KnowsSkill(skill))
            {
                Character.SetLearned(skill, 1);
            }
        }
    }

    private static void WriteHelp(string topic, StringBuilder output, Func<string, string?> help)
    {
        string? text = help(topic);

        output.Append(text ?? "No help on that word.\n\r");
    }

    private static bool IsPrefixOf(ReadOnlySpan<char> word, ReadOnlySpan<char> full) =>
        !word.IsEmpty && full.StartsWith(word, StringComparison.OrdinalIgnoreCase);

    private static void SplitWord(
        ReadOnlySpan<char> line,
        out ReadOnlySpan<char> word,
        out ReadOnlySpan<char> rest)
    {
        ReadOnlySpan<char> trimmed = line.Trim();

        for (int index = 0; index < trimmed.Length; index++)
        {
            if (char.IsWhiteSpace(trimmed[index]))
            {
                word = trimmed[..index];
                rest = trimmed[index..].Trim();
                return;
            }
        }

        word = trimmed;
        rest = default;
    }
}
