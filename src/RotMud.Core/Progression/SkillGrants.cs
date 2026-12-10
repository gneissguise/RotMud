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
/// A group member can itself be a group, so <see cref="AddGroup(Character, ReadOnlySpan{char}, bool, int)"/> recurses. The C
/// version relies on <c>group_known</c> to stop that recursion; here the guard is the
/// learned percentage, because a member that is already known or already a member of
/// another group costs nothing to add twice. Mobiles are skipped, exactly as
/// <c>group_add</c> skips them, since only players have <c>pcdata</c>.
/// </para>
/// <para>
/// Deferred: nothing. The <c>deduct</c> branch that charges creation points exists because
/// <c>nanny</c>'s default-group purchase passes <c>TRUE</c>; the customization menu prices its
/// own purchases before it calls here, exactly as <c>parse_gen_groups</c> does.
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
    /// <param name="deduct">
    /// Whether to charge the grant to the character's creation point total, which is the
    /// <c>deduct</c> argument of <c>group_add</c>. Only <c>nanny</c>'s default-group purchase
    /// passes <see langword="true"/>; the menu prices its own purchases before calling here.
    /// </param>
    /// <returns><see langword="true"/> when something was added.</returns>
    public static bool Add(Character character, ReadOnlySpan<char> name, bool deduct = false)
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
            Charge(character, SkillTable.RatingOf(skill, character.Class), deduct);
            return true;
        }

        return AddGroup(character, name, deduct, 0);
    }

    /// <summary>Adds a group by index, which is the <c>gn_add</c> port.</summary>
    /// <param name="character">Character receiving the grant.</param>
    /// <param name="group">Group index.</param>
    /// <returns><see langword="true"/> when any member was newly learned.</returns>
    public static bool AddGroup(Character character, int group)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.IsNpc || (uint)group >= (uint)GroupTable.Count)
        {
            return false;
        }

        character.LearnGroup(group);
        return AddMembers(character, group, 0);
    }

    /// <summary>
    /// Removes a group by index, the <c>gn_remove</c> and <c>group_remove</c> pair: the group
    /// is forgotten and every member is cleared, recursively for a nested group.
    /// </summary>
    /// <param name="character">Character losing the group.</param>
    /// <param name="group">Group index.</param>
    /// <returns><see langword="true"/> when the character held the group.</returns>
    public static bool RemoveGroup(Character character, int group)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.IsNpc || !character.ForgetGroup(group))
        {
            return false;
        }

        RemoveMembers(character, group, 0);
        return true;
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

    private static bool AddGroup(Character character, ReadOnlySpan<char> name, bool deduct, int depth)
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

        // The source charges before it adds the members, and only when the group is new.
        if (character.LearnGroup(group))
        {
            Charge(character, GroupTable.RatingOf(group, character.Class), deduct);
        }

        return AddMembers(character, group, depth);
    }

    private static bool AddMembers(Character character, int group, int depth)
    {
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

            added |= AddGroup(character, memberName, false, depth + 1);
        }

        return added;
    }

    private static void RemoveMembers(Character character, int group, int depth)
    {
        if (depth > 4)
        {
            return;
        }

        foreach (string member in GroupTable.MembersOf(group))
        {
            ReadOnlySpan<char> memberName = member.AsSpan();
            int skill = SkillTable.Lookup(memberName);

            if (skill > 0)
            {
                character.SetLearned(skill, 0);
                continue;
            }

            int nested = GroupTable.Lookup(memberName);

            if (nested >= 0)
            {
                RemoveGroup(character, nested);
            }
        }
    }

    private static void Charge(Character character, int rating, bool deduct)
    {
        if (deduct && rating > 0)
        {
            character.CreationPoints += rating;
        }
    }
}
