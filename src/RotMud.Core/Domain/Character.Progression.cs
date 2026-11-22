namespace RotMud.Core.Domain;

// Level, class, race, experience, practices, skills, groups, quest points, and the creation tier.
public sealed partial class Character
{
    private int _level;
    private int _class;
    private int _race;

    /// <summary>Current level.</summary>
    /// <remarks>Changing it invalidates the cached attribute ceilings.</remarks>
    public int Level
    {
        get => _level;
        set
        {
            _level = value;
            _statCeilings = null;
        }
    }

    /// <summary>Class index, from 0 to <c>MAX_CLASS - 1</c>.</summary>
    /// <remarks>Changing it invalidates the cached attribute ceilings.</remarks>
    public int Class
    {
        get => _class;
        set
        {
            _class = value;
            _statCeilings = null;
        }
    }

    /// <summary>Race index.</summary>
    /// <remarks>Changing it invalidates the cached attribute ceilings.</remarks>
    public int Race
    {
        get => _race;
        set
        {
            _race = value;
            _statCeilings = null;
        }
    }

    /// <summary>
    /// Creation point total, matching <c>pcdata-&gt;points</c>.
    /// </summary>
    /// <remarks>
    /// The race's cost at creation, plus whatever a customized character adds. It
    /// scales the experience cost of a level, so <c>exp_per_level</c> reads it.
    /// </remarks>
    public int CreationPoints { get; set; }

    /// <summary>Unspent practices, matching <c>ch-&gt;practice</c>.</summary>
    public int Practice { get; set; }

    /// <summary>Unspent training sessions, matching <c>ch-&gt;train</c>.</summary>
    public int Train { get; set; }

    /// <summary>Experience points, matching <c>ch-&gt;exp</c>.</summary>
    public long Experience { get; set; }

    /// <summary>
    /// Learned percentage per skill slot, matching <c>pcdata-&gt;learned</c>.
    /// </summary>
    /// <remarks>
    /// Stored densely, because skill checks index it directly. Mobiles never allocate
    /// it: <see cref="GetLearned"/> answers zero for them, which is what
    /// <c>get_skill</c> does for a mobile with no <c>pcdata</c>.
    /// </remarks>
    public int[] Learned { get; private set; } = [];

    /// <summary>Learned percentage for a skill.</summary>
    /// <param name="skill">Skill slot.</param>
    /// <returns>The percentage, or 0 when the skill is unknown.</returns>
    public int GetLearned(int skill) =>
        (uint)skill < (uint)Learned.Length ? Learned[skill] : 0;

    /// <summary>Records a learned percentage.</summary>
    /// <param name="skill">Skill slot.</param>
    /// <param name="value">New percentage.</param>
    /// <returns>The stored value.</returns>
    public int SetLearned(int skill, int value)
    {
        if ((uint)skill >= (uint)SkillTable.Count)
        {
            return 0;
        }

        EnsureLearnedCapacity();
        Learned[skill] = value;
        return value;
    }

    /// <summary>
    /// Replaces every learned percentage at once, which is how a saved character is
    /// hydrated.
    /// </summary>
    /// <param name="learned">Percentages in skill-slot order.</param>
    /// <remarks>
    /// A document written by a different skill table is truncated to the shorter of the
    /// two lengths rather than refused, because a slot it no longer has has nothing to
    /// say and a slot it predates is simply unknown.
    /// </remarks>
    public void LoadLearned(ReadOnlySpan<int> learned)
    {
        if (learned.IsEmpty)
        {
            return;
        }

        EnsureLearnedCapacity();
        learned[..Math.Min(learned.Length, Learned.Length)].CopyTo(Learned);
    }

    /// <summary>Whether the character knows the skill well enough to practise it.</summary>
    /// <param name="skill">Skill slot.</param>
    /// <returns>Whether the learned percentage is above zero.</returns>
    public bool KnowsSkill(int skill) => GetLearned(skill) > 0;

    private void EnsureLearnedCapacity()
    {
        if (Learned.Length == SkillTable.Count)
        {
            return;
        }

        int[] grown = new int[SkillTable.Count];
        Learned.CopyTo(grown, 0);
        Learned = grown;
    }

    /// <summary>
    /// Groups this character has been granted, matching <c>pcdata-&gt;group_known</c>.
    /// </summary>
    /// <remarks>
    /// Kept beside the learned table rather than derived from it, because the source
    /// distinguishes "knows every skill of a group" from "has been trained in the
    /// group", and <c>gain</c> refuses a group the character already holds even when a
    /// member skill is still at one percent.
    /// </remarks>
    public bool[] KnownGroups { get; private set; } = [];

    /// <summary>Whether a group has been granted to this character.</summary>
    /// <param name="group">Group index.</param>
    /// <returns><see langword="false"/> when the group is unknown or unheld.</returns>
    public bool KnowsGroup(int group) =>
        (uint)group < (uint)KnownGroups.Length && KnownGroups[group];

    /// <summary>Records a group as held.</summary>
    /// <param name="group">Group index.</param>
    /// <returns><see langword="true"/> when the flag was newly set.</returns>
    public bool LearnGroup(int group)
    {
        if ((uint)group >= (uint)GroupTable.Count)
        {
            return false;
        }

        EnsureGroupCapacity();

        if (KnownGroups[group])
        {
            return false;
        }

        KnownGroups[group] = true;
        return true;
    }

    /// <summary>Clears a group the character holds.</summary>
    /// <param name="group">Group index.</param>
    /// <returns><see langword="true"/> when the flag was set and is now clear.</returns>
    public bool ForgetGroup(int group)
    {
        if ((uint)group >= (uint)KnownGroups.Length || !KnownGroups[group])
        {
            return false;
        }

        KnownGroups[group] = false;
        return true;
    }

    /// <summary>Replaces the held groups at once, which is how a saved character is hydrated.</summary>
    /// <param name="known">Flags in group-slot order.</param>
    public void LoadKnownGroups(ReadOnlySpan<bool> known)
    {
        if (known.IsEmpty)
        {
            return;
        }

        EnsureGroupCapacity();
        known[..Math.Min(known.Length, KnownGroups.Length)].CopyTo(KnownGroups);
    }

    private void EnsureGroupCapacity()
    {
        if (KnownGroups.Length == GroupTable.Count)
        {
            return;
        }

        bool[] grown = new bool[GroupTable.Count];
        KnownGroups.CopyTo(grown, 0);
        KnownGroups = grown;
    }

    /// <summary>
    /// Quest points, the source's <c>pcdata-&gt;qps</c>.
    /// </summary>
    /// <remarks>
    /// The quest system that spends them is not ported yet, but the pill that grants one is, so
    /// the counter is kept and saved rather than thrown away.
    /// </remarks>
    public int QuestPoints { get; set; }

    /// <summary>The tier a rerolled character is rebuilt in, <c>load_char_reroll</c>'s value.</summary>
    /// <remarks>
    /// The source sets <c>pcdata-&gt;tier = 1</c> in two places, both part of reroll: the verb
    /// itself and the blank loader <c>nanny</c> runs when it sees <c>PLR_REROLL</c>. Zero is
    /// the ordinary case and offers the first half of the class table.
    /// </remarks>
    public const int RerollTier = 1;

    /// <summary>
    /// The class tier the character was created in, matching <c>pcdata-&gt;tier</c>.
    /// </summary>
    /// <remarks>
    /// Only creation reads it: zero offers and accepts the first seven classes, and
    /// <see cref="RerollTier"/> offers and accepts the second seven. It is saved, because the
    /// source keeps it in the player document under the <c>Tier</c> key.
    /// </remarks>
    public int Tier { get; set; }
}
