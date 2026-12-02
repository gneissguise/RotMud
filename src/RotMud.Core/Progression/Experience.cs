using RotMud.Core.Domain;

namespace RotMud.Core.Progression;

/// <summary>The outcome of granting experience.</summary>
/// <param name="Gained">Levels gained by the grant, in order.</param>
/// <param name="Experience">Experience after the grant and the floor.</param>
public readonly record struct ExperienceGrant(IReadOnlyList<LevelGain> Gained, long Experience)
{
    /// <summary>Whether any level was gained.</summary>
    public bool LeveledUp => Gained.Count > 0;
}

/// <summary>
/// Experience costs and grants, the <c>exp_per_level</c> and <c>gain_exp</c> port
/// from <c>rot14-src/src/skills.c:539</c> and <c>update.c:257</c>.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Cost"/> is integer arithmetic in the source's exact order: a flat
/// thousand for a character with fewer than forty creation points, then an
/// escalating series of five-hundred-point steps, then the race and class
/// multiplier applied last. Nothing here uses floating point, so a cost is
/// reproducible on every platform.
/// </para>
/// <para>
/// <see cref="Grant"/> floors experience at one level's cost, refuses to advance a
/// mobile or a character already at <see cref="Levels.Hero"/>, and loops levels
/// while the threshold is met. Each level calls
/// <see cref="LevelUp.Apply"/>, so the vital gains, the injected generator, and the
/// floors stay in one place.
/// </para>
/// <para>
/// <see cref="Grant"/> deliberately does not speak. The raise line, the gain line, and the
/// save that follows a level belong to the command layer, so every caller hands the returned
/// <see cref="ExperienceGrant"/> to <c>LevelUps.Announce</c>, which lives in
/// <c>RotMud.Commands.Progression</c> beside the message it writes. A caller that drops the
/// result levels the character in silence.
/// </para>
/// <para>
/// Two things that look missing here are elsewhere on purpose: the wiznet line to the immortals
/// belongs to <c>LevelUps.Announce</c>, which has the sink, and <c>last_level</c> is stamped by
/// <see cref="LevelUp.Apply"/> from the <c>nowSeconds</c> this method passes down.
/// </para>
/// </remarks>
public static class Experience
{
    private const long BaseCost = 1000;
    private const long InitialIncrement = 500;
    private const int FreePoints = 40;
    private const int PointsPerStep = 10;

    /// <summary>
    /// Highest creation point total <see cref="CostAt"/> will price.
    /// </summary>
    /// <remarks>
    /// The staircase doubles its increment every twenty points, so the series leaves the
    /// <see cref="long"/> range a little above eleven hundred. Clamping here keeps a corrupt
    /// document, or an argument that already wrapped, from spinning the loop or overflowing the
    /// increment. No created character comes close to the ceiling.
    /// </remarks>
    public const int MaximumPoints = 1000;

    /// <summary>Cost of one level for a character, the <c>exp_per_level</c> port.</summary>
    /// <param name="character">Character to evaluate.</param>
    /// <returns>Experience needed per level, multiplied by the race's class factor.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static long Cost(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return CostAt(character, character.CreationPoints);
    }

    /// <summary>
    /// Cost of one level at a creation point total the character does not hold yet, which is
    /// how <c>parse_gen_groups</c> prices a group before buying it.
    /// </summary>
    /// <param name="character">Character whose race and class supply the multiplier.</param>
    /// <param name="points">Creation points to price.</param>
    /// <returns>Experience needed per level, multiplied by the race's class factor.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static long CostAt(Character character, int points)
    {
        ArgumentNullException.ThrowIfNull(character);

        PlayerRace? race = RaceTable.At(character.Race);
        int multiplier = Multiplier(race, character.Class);
        if (character.IsNpc)
        {
            return BaseCost;
        }

        if (points < FreePoints)
        {
            return (long)((Int128)BaseCost * multiplier / 100);
        }

        long experience = BaseCost;
        long increment = InitialIncrement;
        points = Math.Clamp(points, 0, MaximumPoints) - FreePoints;

        while (points > 9)
        {
            experience += increment;
            points -= PointsPerStep;

            if (points > 9)
            {
                experience += increment;
                increment *= 2;
                points -= PointsPerStep;
            }
        }

        experience += (long)points * increment / 10;

        // The staircase reaches values that a plain `experience * multiplier` would overflow for
        // a corrupt point total, so the scaling widens before it multiplies.
        return (long)((Int128)experience * multiplier / 100);
    }

    /// <summary>Experience needed to reach the next level, the <c>gain_exp</c> threshold.</summary>
    /// <param name="character">Character to evaluate.</param>
    /// <returns><see cref="Cost"/> multiplied by the next level number.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static long NextLevelThreshold(Character character) =>
        Cost(character) * (character.Level + 1);

    /// <summary>Grants experience, raising levels while the threshold is met.</summary>
    /// <param name="character">Character receiving the experience.</param>
    /// <param name="gain">Experience to add; a negative value drains experience.</param>
    /// <param name="random">Gameplay generator passed to each level's vital roll.</param>
    /// <param name="nowSeconds">
    /// Unix epoch seconds for each level's <c>last_level</c> stamp, or 0 when the caller has
    /// no clock.
    /// </param>
    /// <returns>The levels gained and the resulting experience.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static ExperienceGrant Grant(Character character, long gain, Random random, long nowSeconds = 0)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);

        if (character.IsNpc || character.Level >= Levels.Hero)
        {
            return new ExperienceGrant([], character.Experience);
        }

        long cost = Cost(character);

        // The floor stops a death or a drain from taking a character below the start
        // of their current level.
        character.Experience = Math.Max(cost, character.Experience + gain);

        List<LevelGain> gained = [];

        while (character.Level < Levels.Hero && character.Experience >= cost * (character.Level + 1))
        {
            character.Level++;
            character.Title = CharacterCreation.TitleFor(character);
            gained.Add(LevelUp.Apply(character, random, nowSeconds));
        }

        return new ExperienceGrant(gained, character.Experience);
    }

    private static int Multiplier(PlayerRace? race, int classIndex)
    {
        if (race is null || (uint)classIndex >= race.ClassExperienceMultiplier.Length)
        {
            return 100;
        }

        return race.ClassExperienceMultiplier[classIndex];
    }
}
