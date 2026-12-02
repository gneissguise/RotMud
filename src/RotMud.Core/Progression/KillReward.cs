// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;
using RotMud.Core.Dice;
using RotMud.Core.Flags;

namespace RotMud.Core.Progression;

/// <summary>
/// The <c>xp_compute</c> port from <c>fight.c:2937</c>: what a kill pays, and what it does
/// to the killer's alignment.
/// </summary>
/// <remarks>
/// <para>
/// Two things happen in one call because the source does them in one function: the
/// alignment shift is applied to the killer as a side effect, and the return value is the
/// experience before <see cref="Experience.Grant"/> raises any levels.
/// </para>
/// <para>
/// The source also computes quarter-hours played per level and then comments out the line
/// that would use it, so the port drops the computation rather than carrying a dead
/// variable. Killing a player pays one point, which is the source's way of saying player
/// kills are not an experience source.
/// </para>
/// <para>
/// Grouping divides the reward by the group's level total, so a group of three splits one
/// kill three ways without anyone declaring a split.
/// </para>
/// </remarks>
public static class KillReward
{
    private const int GoodBoundary = 350;

    /// <summary>
    /// Experience a kill pays one member of a group, adjusting that member's alignment on
    /// the way.
    /// </summary>
    /// <param name="gainer">Character receiving the experience.</param>
    /// <param name="victim">Character that died.</param>
    /// <param name="totalLevels">
    /// Sum of the group's levels, halved for each mobile in it, the <c>group_levels</c>
    /// argument.
    /// </param>
    /// <param name="random">Gameplay generator for the roll at the end.</param>
    /// <returns>The experience to grant, never negative.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static int Compute(Character gainer, Character victim, int totalLevels, Random random)
    {
        ArgumentNullException.ThrowIfNull(gainer);
        ArgumentNullException.ThrowIfNull(victim);
        ArgumentNullException.ThrowIfNull(random);

        int levelRange = victim.Level - gainer.Level;

        if (!gainer.IsNpc && gainer.Class >= Levels.TierClassMinimum)
        {
            levelRange -= 5;
        }

        if (!gainer.IsNpc && !victim.IsNpc)
        {
            return 1;
        }

        int baseExperience = BaseExperience(levelRange);

        if (levelRange > 4)
        {
            baseExperience = 160 + (20 * (levelRange - 4));
        }

        AdjustAlignment(gainer, victim, baseExperience, totalLevels);

        int experience = baseExperience;

        if ((victim.Act & ActFlags.NoAlign) == 0)
        {
            experience = ApplyAlignmentMultiplier(gainer, victim, baseExperience);
        }

        // More experience at the low levels, less at the high ones.
        if (gainer.Level < 11)
        {
            experience = 15 * experience / (gainer.Level + 4);
        }

        if (gainer.Level > 60)
        {
            experience = 15 * experience / (gainer.Level - 25);
        }

        experience = experience * 3 / 4;

        experience = Roll.Range(random, experience * 3 / 4, experience * 5 / 4);

        return Math.Max(0, experience * gainer.Level / Math.Max(1, totalLevels - 1));
    }

    /// <summary>The <c>level_range</c> table from <c>xp_compute</c>.</summary>
    /// <param name="levelRange">Victim level minus killer level.</param>
    /// <returns>The base award, before the high end extension.</returns>
    public static int BaseExperience(int levelRange) => levelRange switch
    {
        -9 => 1,
        -8 => 2,
        -7 => 5,
        -6 => 9,
        -5 => 11,
        -4 => 22,
        -3 => 33,
        -2 => 50,
        -1 => 66,
        0 => 83,
        1 => 99,
        2 => 121,
        3 => 143,
        4 => 165,
        _ => 0,
    };

    private static void AdjustAlignment(Character gainer, Character victim, int baseExperience, int totalLevels)
    {
        if ((victim.Act & ActFlags.NoAlign) != 0)
        {
            return;
        }

        int alignment = victim.Alignment - gainer.Alignment;
        int total = Math.Max(1, totalLevels);

        // The source multiplies left to right, so the truncation order is part of the
        // result. Never collapse these into a single precomputed ratio.
        if (alignment > 500)
        {
            int change = Math.Max(1, (alignment - 500) * baseExperience / 500 * gainer.Level / total);
            gainer.Alignment = Math.Max(-1000, gainer.Alignment - change);
            CopyToPet(gainer);
        }
        else if (alignment < -500)
        {
            int change = Math.Max(1, (-alignment - 500) * baseExperience / 500 * gainer.Level / total);
            gainer.Alignment = Math.Min(1000, gainer.Alignment + change);
            CopyToPet(gainer);
        }
        else
        {
            int change = gainer.Alignment * baseExperience / 500 * gainer.Level / total;
            gainer.Alignment -= change;
            CopyToPet(gainer);
        }
    }

    private static int ApplyAlignmentMultiplier(Character gainer, Character victim, int baseExperience)
    {
        int alignment = gainer.Alignment;
        int victimAlignment = victim.Alignment;

        if (alignment > 500)
        {
            if (victimAlignment < -750)
            {
                return baseExperience * 4 / 3;
            }

            if (victimAlignment < -500)
            {
                return baseExperience * 5 / 4;
            }

            if (victimAlignment < -250)
            {
                return baseExperience * 3 / 4;
            }

            if (victimAlignment > 750)
            {
                return baseExperience / 4;
            }

            return victimAlignment > 500 ? baseExperience / 2 : baseExperience;
        }

        if (alignment < -500)
        {
            if (victimAlignment > 750)
            {
                return baseExperience * 5 / 4;
            }

            if (victimAlignment > 500)
            {
                return baseExperience * 11 / 10;
            }

            if (victimAlignment < -750)
            {
                return baseExperience / 2;
            }

            if (victimAlignment < -500)
            {
                return baseExperience * 3 / 4;
            }

            return victimAlignment < -250 ? baseExperience * 9 / 10 : baseExperience;
        }

        if (alignment > 200)
        {
            if (victimAlignment < -500)
            {
                return baseExperience * 6 / 5;
            }

            if (victimAlignment > 750)
            {
                return baseExperience / 2;
            }

            return victimAlignment > 0 ? baseExperience * 3 / 4 : baseExperience;
        }

        if (alignment < -200)
        {
            if (victimAlignment > 500)
            {
                return baseExperience * 6 / 5;
            }

            if (victimAlignment < -750)
            {
                return baseExperience / 2;
            }

            return victimAlignment < 0 ? baseExperience * 3 / 4 : baseExperience;
        }

        if (victimAlignment > 500 || victimAlignment < GoodBoundary * -1)
        {
            return baseExperience * 4 / 3;
        }

        return victimAlignment is < 200 and > -200 ? baseExperience / 2 : baseExperience;
    }

    private static void CopyToPet(Character gainer)
    {
        if (gainer.Pet is Character pet)
        {
            pet.Alignment = gainer.Alignment;
        }
    }
}
