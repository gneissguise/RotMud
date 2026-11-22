namespace RotMud.Core.Domain;

// Vitals, permanent attributes, the derived attribute ceilings, conditions, and the
// two per-attribute rolling helpers.
public sealed partial class Character
{
    private Vitals _vitals;

    /// <summary>Attribute ceilings, rebuilt after a race, class, or level change.</summary>
    private int[]? _statCeilings;

    /// <summary>Hit, mana, move, and the stun counter.</summary>
    /// <remarks>
    /// Returned by reference so the pulse loop can adjust a vital without copying
    /// the struct out and back, matching the way the C engine writes through
    /// <c>ch-&gt;hit</c>.
    /// </remarks>
    public ref Vitals Vitals => ref _vitals;

    /// <summary>Alignment, from -1000 (evil) to 1000 (good).</summary>
    public int Alignment { get; set; }

    /// <summary>
    /// The <c>perm_stat</c> attributes: strength, intelligence, wisdom, dexterity,
    /// constitution.
    /// </summary>
    /// <remarks>
    /// Five values, indexed by <see cref="Stats"/>. A new character starts at
    /// <see cref="Stats.Default"/> in every slot, matching <c>new_char</c>, and the
    /// race table overwrites them at creation.
    /// </remarks>
    public int[] PermStats { get; set; } = CreateStats(Stats.Default);

    /// <summary>The <c>mod_stat</c> deltas applied on top of <see cref="PermStats"/>.</summary>
    public int[] ModStats { get; set; } = new int[Stats.Count];

    /// <summary>
    /// One attribute as the rest of the engine should read it, the
    /// <c>get_curr_stat</c> port from <c>handler.c</c>.
    /// </summary>
    /// <param name="stat">Index from <see cref="Stats"/>.</param>
    /// <returns>
    /// The permanent value plus the delta, clamped between <see cref="Stats.Minimum"/> and
    /// the character's ceiling.
    /// </returns>
    /// <remarks>
    /// The ceiling is 25 for mobiles and immortals. A player is capped at the race
    /// maximum plus four, plus two when the attribute is their class prime, plus one
    /// for humans, and never above 25. The lower bound of 3 applies to everyone.
    /// </remarks>
    public int GetCurrentStat(int stat)
    {
        if ((uint)stat >= Stats.Count)
        {
            return Stats.Minimum;
        }

        // The ceiling depends only on race, class, level, and whether this is a mobile, and the
        // combat maths reads it several times per swing, so it is built once and invalidated by
        // those setters rather than recomputed on every hit roll.
        int[] ceilings = _statCeilings ??= ComputeStatCeilings();

        int permanent = PermStats.Length == Stats.Count ? PermStats[stat] : Stats.Default;
        int modifier = ModStats.Length == Stats.Count ? ModStats[stat] : 0;

        return Math.Clamp(permanent + modifier, Stats.Minimum, ceilings[stat]);
    }

    /// <summary>Builds the per-attribute ceilings described on <see cref="GetCurrentStat"/>.</summary>
    /// <returns>One ceiling per entry in <see cref="Stats"/>.</returns>
    private int[] ComputeStatCeilings()
    {
        int[] ceilings = new int[Stats.Count];

        if (IsNpc || Level > Levels.Immortal)
        {
            Array.Fill(ceilings, Stats.Maximum);
            return ceilings;
        }

        PlayerRace? race = RaceTable.At(Race);
        int prime = ClassTable.PrimeAttribute(Class);
        bool human = race is not null && race.Name == "human";

        for (int stat = 0; stat < ceilings.Length; stat++)
        {
            int raceMaximum = race is null ? Stats.Default : race.MaxStats[stat];
            int maximum = raceMaximum + 4;

            if (prime == stat)
            {
                maximum += 2;
            }

            if (human)
            {
                maximum += 1;
            }

            ceilings[stat] = Math.Min(maximum, Stats.Maximum);
        }

        return ceilings;
    }

    /// <summary>
    /// The <c>get_max_train</c> port from <c>handler.c:820</c>: the permanent score a
    /// training session can raise an attribute to.
    /// </summary>
    /// <param name="stat">Attribute index.</param>
    /// <returns>The ceiling, capped at <see cref="Stats.Maximum"/>.</returns>
    /// <remarks>
    /// This is the race maximum plus two for the class prime, or plus three for a human
    /// priming that attribute. Unlike <see cref="GetCurrentStat"/> it adds no flat four,
    /// because training raises the permanent score rather than the current one.
    /// </remarks>
    public int GetMaximumTrain(int stat)
    {
        if ((uint)stat >= Stats.Count)
        {
            return Stats.Minimum;
        }

        if (IsNpc || Level > Levels.Immortal)
        {
            return Stats.Maximum;
        }

        PlayerRace? race = RaceTable.At(Race);
        int maximum = race is null ? Stats.Default : race.MaxStats[stat];

        if (ClassTable.PrimeAttribute(Class) == stat)
        {
            maximum += race is not null && race.Name == "human" ? 3 : 2;
        }

        return Math.Min(maximum, Stats.Maximum);
    }

    /// <summary>
    /// The four <c>COND_*</c> counters, matching <c>pcdata-&gt;condition</c>. Order is
    /// <see cref="Conditions.Drunk"/>, <see cref="Conditions.Full"/>,
    /// <see cref="Conditions.Thirst"/>, and <see cref="Conditions.Hunger"/>.
    /// </summary>
    /// <remarks>
    /// A condition climbs to <see cref="Conditions.Maximum"/> as a character eats and drinks
    /// and falls towards zero on the tick, and zero is what makes the character hungry or
    /// thirsty. A mobile has no conditions at all, so the tick skips the mobiles.
    /// </remarks>
    public int[] Conditions { get; set; } = Domain.Conditions.CreateDefault();

    private static int[] CreateStats(int value)
    {
        int[] stats = new int[Stats.Count];

        for (int index = 0; index < stats.Length; index++)
        {
            stats[index] = value;
        }

        return stats;
    }
}
