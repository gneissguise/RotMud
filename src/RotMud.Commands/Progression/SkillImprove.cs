// Ported from RoT 1.4 (rot14-src/src/skills.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Commands.Progression;

/// <summary>
/// The <c>check_improve</c> port from <c>skills.c:916</c>: the learning-by-doing half of skill
/// progression.
/// </summary>
/// <remarks>
/// <para>
/// Every use of a skill, whether it worked or not, is one chance to learn from it. The first
/// roll is a coarse gate against the character's intelligence learning rate divided by the
/// skill's class rating and the caller's multiplier; only if that passes does the second roll
/// decide whether the percentage actually moves.
/// </para>
/// <para>
/// A success raises the learned percentage by one and a failure by one to three, and either
/// way the character earns twice the skill rating in experience. Practice stops at
/// <see cref="SkillGrants.SkillAdept"/>, which is where use takes over, so this is the only
/// path to a hundred.
/// </para>
/// <para>
/// A mobile, a skill the character has not learned yet, a skill above their level, and a skill
/// with no rating for their class all return without rolling at all, which matters because the
/// callers sit in the middle of combat rounds and a stray roll would change the sequence.
/// </para>
/// </remarks>
public static class SkillImprove
{
    /// <summary>Side count of the coarse learning gate, the <c>number_range(1, 1000)</c>.</summary>
    public const int ChanceSides = 1000;

    /// <summary>Floor of a success's improvement chance.</summary>
    public const int SuccessFloor = 5;

    /// <summary>Ceiling of a success's improvement chance.</summary>
    public const int SuccessCeiling = 95;

    /// <summary>Floor of a failure's improvement chance.</summary>
    public const int FailureFloor = 5;

    /// <summary>Ceiling of a failure's improvement chance.</summary>
    public const int FailureCeiling = 30;

    /// <summary>Percentage a failure adds, at most, the <c>number_range(1, 3)</c>.</summary>
    public const int FailureGainMax = 3;

    /// <summary>Experience per point of skill rating, the <c>2 * rating</c> award.</summary>
    public const int ExperiencePerRating = 2;

    /// <summary>A learned percentage at or above this is finished.</summary>
    public const int Mastery = 100;

    /// <summary>How many times the learning rate is multiplied before the rating divides it.</summary>
    public const int RateMultiplier = 10;

    /// <summary>The four in <c>multiplier * rating * 4</c>.</summary>
    public const int RollDivisor = 4;

    /// <summary>
    /// One chance to improve a skill, the whole of <c>check_improve</c>.
    /// </summary>
    /// <param name="context">Command context, for the world, the sink, and the generator.</param>
    /// <param name="actor">Character who used the skill.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="success">Whether the use worked.</param>
    /// <param name="multiplier">How hard this particular use is to learn from.</param>
    /// <returns>Whether the learned percentage moved.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// The output is anchored on <paramref name="actor"/> rather than on the context's own
    /// character, because a successful parry improves the defender while the context belongs to
    /// the attacker.
    /// </remarks>
    public static bool Check(
        in CommandContext context,
        Character actor,
        int skill,
        bool success,
        int multiplier)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.IsNpc || (uint)skill >= (uint)SkillTable.Count || multiplier <= 0)
        {
            return false;
        }

        int rating = SkillTable.RatingOf(skill, actor.Class);
        int learned = actor.GetLearned(skill);

        if (actor.Level < SkillTable.LevelOf(skill, actor.Class) || rating == 0 || learned == 0 || learned >= Mastery)
        {
            return false;
        }

        int chance = RateMultiplier * AttributeTables.LearnRate(actor.GetCurrentStat(Stats.Intelligence));
        chance /= multiplier * rating * RollDivisor;
        chance += actor.Level;

        Random random = context.Generator;

        if (Roll.Range(random, 1, ChanceSides) > chance)
        {
            return false;
        }

        CommandContext speaker = new(actor, context.World, context.Sink, random);
        ReadOnlySpan<char> name = SkillTable.NameOf(skill);

        if (success)
        {
            chance = Math.Clamp(Mastery - learned, SuccessFloor, SuccessCeiling);

            if (Roll.Percent(random) >= chance)
            {
                return false;
            }

            SendToCharacter.WriteLine(speaker, string.Concat("You have become better at ", name.ToString(), "!"));
            actor.SetLearned(skill, learned + 1);
        }
        else
        {
            chance = Math.Clamp(learned / 2, FailureFloor, FailureCeiling);

            if (Roll.Percent(random) >= chance)
            {
                return false;
            }

            SendToCharacter.WriteLine(
                speaker,
                string.Concat("You learn from your mistakes, and your ", name.ToString(), " skill improves."));

            int gain = Roll.Range(random, 1, FailureGainMax);
            actor.SetLearned(skill, Math.Min(learned + gain, Mastery));
        }

        ExperienceGrant grant = Experience.Grant(actor, ExperiencePerRating * rating, random, speaker.World.NowSeconds);
        LevelUps.Announce(speaker, actor, grant);

        return true;
    }
}
