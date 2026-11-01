using RotMud.Core.Domain;

namespace RotMud.Core.Progression;

/// <summary>
/// The <c>group_add</c>, <c>gn_add</c>, and <c>add_skill</c> ports from
/// <c>skills.c:960-1052</c>: the routines that turn a group name into learned skills.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A group member can itself be a group, so <see cref="AddGroup"/> recurses. The C
/// version relies on <c>group_known</c> to stop that recursion; here the guard is the
/// learned percentage, because a member that is already known or already a member of
/// another group costs nothing to add twice. Mobiles are skipped, exactly as
/// <c>group_add</c> skips them, since only players have <c>pcdata</c>.
/// </para>
/// <para>
/// Deferred: the <c>deduct</c> branch that charges creation points, because the
/// customization flow that spends them is not ported yet.
/// </para>
/// </remarks>
public static class SkillGrants
{
    /// <summary>
    /// The <c>skill_adept</c> column. Every class in ROT 1.4 has 75, so a single
    /// constant stands in for a fourteen-entry column.
    /// </summary>
    public const int SkillAdept = 75;

    /// <summary>The group every new character gets first, from <c>nanny</c>.</summary>
    public const string BasicGroup = "rom basics";

    /// <summary>Recall percentage a new character starts with.</summary>
    public const int RecallLearned = 50;

    /// <summary>Name of the recall skill, which the creation flow grants by name.</summary>
    public const string RecallSkill = "recall";

    /// <summary>
    /// Adds a skill or group to a character. A name that matches a skill sets it to one
    /// percent; a name that matches a group adds every member.
    /// </summary>
    /// <param name="character">Character receiving the grant.</param>
    /// <param name="name">Skill or group name.</param>
    /// <returns><see langword="true"/> when something was added.</returns>
    public static bool Add(Character character, ReadOnlySpan<char> name)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.IsNpc || name.IsEmpty)
        {
            return false;
        }

        int skill = SkillTable.Lookup(name);

        if (skill > 0)
        {
            if (character.KnowsSkill(skill))
            {
                return false;
            }

            character.SetLearned(skill, 1);
            return true;
        }

        return AddGroup(character, name, 0);
    }

    /// <summary>
    /// Grants everything a new character of a race and a class knows: the race's bonus
    /// groups, the basic group, the class base group, and recall at fifty percent, which
    /// is what <c>nanny</c> does before it offers the customization branch.
    /// </summary>
    /// <param name="character">Character being created.</param>
    public static void GrantStartingSkills(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.IsNpc)
        {
            return;
        }

        // nanny grants these at CON_GET_NEW_RACE, several prompts before the class is
        // known, and none of them is charged to the creation point total.
        if (RaceTable.At(character.Race) is { } race)
        {
            foreach (string skill in race.Skills)
            {
                Add(character, skill);
            }
        }

        Add(character, BasicGroup);
        Add(character, ClassTable.BaseGroupOf(character.Class));

        int recall = SkillTable.Lookup(RecallSkill);

        if (recall > 0)
        {
            character.SetLearned(recall, RecallLearned);
        }
    }

    private static bool AddGroup(Character character, ReadOnlySpan<char> name, int depth)
    {
        // The group table nests at most two levels deep in ROT 1.4. The depth guard is
        // belt and braces: a malformed table could otherwise recurse for ever.
        if (depth > 4)
        {
            return false;
        }

        int group = GroupTable.Lookup(name);

        if (group < 0)
        {
            return false;
        }

        character.LearnGroup(group);

        bool added = false;

        foreach (string member in GroupTable.MembersOf(group))
        {
            ReadOnlySpan<char> memberName = member.AsSpan();
            int skill = SkillTable.Lookup(memberName);

            if (skill > 0)
            {
                if (!character.KnowsSkill(skill))
                {
                    character.SetLearned(skill, 1);
                    added = true;
                }

                continue;
            }

            added |= AddGroup(character, memberName, depth + 1);
        }

        return added;
    }
}
