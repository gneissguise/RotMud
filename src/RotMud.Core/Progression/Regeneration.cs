// Ported from RoT 1.4 (ROT1_4Src/src/update.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Core.Progression;

/// <summary>
/// The regeneration half of <c>char_update</c> from <c>update.c:238</c>: how much hit, mana, and
/// movement a character gets back on one tick, and how the four <c>COND_*</c> counters drift.
/// </summary>
/// <remarks>
/// <para>
/// Every gain follows the same three stages the source uses. A base figure comes from level,
/// class, and position, mobiles using <c>5 + level</c> and players using a stat and class
/// formula. That base is then scaled by the room's heal or mana rate and by the furniture the
/// character sits on, both expressed in ninetieths so that an ordinary room is neutral. Finally
/// the hostile affects divide it down: poison to a quarter, plague to an eighth, and haste or
/// slow by half.
/// </para>
/// <para>
/// The result is capped at what the character is missing, so a nearly full character cannot be
/// pushed past their maximum by an unusually good roll.
/// </para>
/// <para>
/// The fast healing and meditation rolls are reported rather than trained: the source calls
/// <c>check_improve</c> from inside <c>hit_gain</c> and <c>mana_gain</c>, but the skill table
/// lives in the command layer, so the tick that calls these two trains the skill when the
/// overload says the roll came off.
/// </para>
/// </remarks>
public static class Regeneration
{
    /// <summary>Ninths denominator both room rates and furniture values are written against.</summary>
    public const int RateScale = 90;

    /// <summary>
    /// Hit points recovered in one tick, the <c>hit_gain</c> port.
    /// </summary>
    /// <param name="character">Character to measure.</param>
    /// <param name="random">Gameplay generator, rolled against fast healing.</param>
    /// <returns>The gain, between zero and the character's missing hit points.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static int HitGain(Character character, Random random) => HitGain(character, random, out _);

    /// <summary>
    /// Hit points recovered in one tick, with the fast healing roll's outcome reported.
    /// </summary>
    /// <param name="character">Character to measure.</param>
    /// <param name="random">Gameplay generator, rolled against fast healing.</param>
    /// <param name="improved">
    /// Whether fast healing rolled true while the character was hurt, which is when the source
    /// trains the skill.
    /// </param>
    /// <returns>The gain, between zero and the character's missing hit points.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static int HitGain(Character character, Random random, out bool improved)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);

        improved = false;

        if (character.InRoom is null)
        {
            return 0;
        }

        int gain;

        if (character.IsNpc)
        {
            gain = 5 + character.Level;

            if ((character.AffectedBy & AffectedBy.Regeneration) != 0)
            {
                gain *= 2;
            }

            gain = character.Position switch
            {
                Positions.Sleeping => 3 * gain / 2,
                Positions.Resting => gain,
                Positions.Fighting => gain / 3,
                _ => gain / 2,
            };
        }
        else
        {
            int constitution = character.GetCurrentStat(Stats.Constitution);

            gain = Math.Max(3, constitution - 3 + (character.Level / 2));
            gain += ClassTable.HitPointMaximum(character.Class) - 10;

            int roll = Roll.Percent(random);

            if (roll < character.GetLearned(RegenSkills.FastHealing))
            {
                gain += roll * gain / 100;

                if (character.Vitals.Hit < character.Vitals.MaxHit)
                {
                    improved = true;
                }
            }

            gain = character.Position switch
            {
                Positions.Sleeping => gain,
                Positions.Resting => gain / 2,
                Positions.Fighting => gain / 6,
                _ => gain / 4,
            };

            if (character.Conditions[Conditions.Hunger] == 0)
            {
                gain /= 2;
            }

            if (character.Conditions[Conditions.Thirst] == 0)
            {
                gain /= 2;
            }
        }

        gain = gain * character.InRoom.Prototype.HealRate / RateScale;
        gain = ApplyFurniture(gain, character, slot: 3);
        gain = ApplyAffectDivisors(gain, character);

        return Math.Min(gain, character.Vitals.MaxHit - character.Vitals.Hit);
    }

    /// <summary>
    /// Mana recovered in one tick, the <c>mana_gain</c> port.
    /// </summary>
    /// <param name="character">Character to measure.</param>
    /// <param name="random">Gameplay generator, rolled against meditation.</param>
    /// <returns>The gain, between zero and the character's missing mana.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static int ManaGain(Character character, Random random) => ManaGain(character, random, out _);

    /// <summary>
    /// Mana recovered in one tick, with the meditation roll's outcome reported.
    /// </summary>
    /// <param name="character">Character to measure.</param>
    /// <param name="random">Gameplay generator, rolled against meditation.</param>
    /// <param name="improved">
    /// Whether meditation rolled true while the character was short of mana, which is when the
    /// source trains the skill.
    /// </param>
    /// <returns>The gain, between zero and the character's missing mana.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static int ManaGain(Character character, Random random, out bool improved)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);

        improved = false;

        if (character.InRoom is null)
        {
            return 0;
        }

        int gain;

        if (character.IsNpc)
        {
            gain = 5 + character.Level;

            gain = character.Position switch
            {
                Positions.Sleeping => 3 * gain / 2,
                Positions.Resting => gain,
                Positions.Fighting => gain / 3,
                _ => gain / 2,
            };
        }
        else
        {
            int wisdom = character.GetCurrentStat(Stats.Wisdom);
            int intelligence = character.GetCurrentStat(Stats.Intelligence);

            gain = ((wisdom + intelligence + character.Level) / 3) * 2;

            int roll = Roll.Percent(random);

            if (roll < character.GetLearned(RegenSkills.Meditation))
            {
                gain += roll * gain / 100;

                if (character.Vitals.Mana < character.Vitals.MaxMana)
                {
                    improved = true;
                }
            }

            if (!ClassTable.GainsMana(character.Class))
            {
                gain /= 2;
            }

            gain = character.Position switch
            {
                Positions.Sleeping => gain,
                Positions.Resting => gain / 2,
                Positions.Fighting => gain / 6,
                _ => gain / 4,
            };

            if (character.Conditions[Conditions.Hunger] == 0)
            {
                gain /= 2;
            }

            if (character.Conditions[Conditions.Thirst] == 0)
            {
                gain /= 2;
            }
        }

        gain = gain * character.InRoom.Prototype.ManaRate / RateScale;
        gain = ApplyFurniture(gain, character, slot: 4);
        gain = ApplyAffectDivisors(gain, character);

        return Math.Min(gain, character.Vitals.MaxMana - character.Vitals.Mana);
    }

    /// <summary>
    /// Movement recovered in one tick, the <c>move_gain</c> port.
    /// </summary>
    /// <param name="character">Character to measure.</param>
    /// <returns>The gain, between zero and the character's missing movement.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static int MoveGain(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.InRoom is null)
        {
            return 0;
        }

        int gain;

        if (character.IsNpc)
        {
            gain = character.Level;
        }
        else
        {
            gain = Math.Max(15, character.Level);

            int dexterity = character.GetCurrentStat(Stats.Dexterity);

            switch (character.Position)
            {
                case Positions.Sleeping:
                    gain += dexterity;
                    break;

                case Positions.Resting:
                    gain += dexterity / 2;
                    break;

                default:
                    break;
            }

            if (character.Conditions[Conditions.Hunger] == 0)
            {
                gain /= 2;
            }

            if (character.Conditions[Conditions.Thirst] == 0)
            {
                gain /= 2;
            }
        }

        gain = gain * character.InRoom.Prototype.HealRate / RateScale;
        gain = ApplyFurniture(gain, character, slot: 3);
        gain = ApplyAffectDivisors(gain, character);

        return Math.Min(gain, character.Vitals.MaxMove - character.Vitals.Move);
    }

    /// <summary>
    /// Drifts one condition counter and reports whether the source would announce the new value.
    /// </summary>
    /// <remarks>
    /// The counter is clamped to <see cref="Conditions.Minimum"/> through
    /// <see cref="Conditions.Maximum"/>, and the announcement fires whenever the counter sits at
    /// zero, which is why a starving character keeps being told so every tick. The one exception
    /// is drink, which only speaks when the character was not already sober.
    /// </remarks>
    /// <param name="character">Character whose condition moves.</param>
    /// <param name="condition">Slot from <see cref="Conditions"/>.</param>
    /// <param name="value">Signed change to apply.</param>
    /// <returns>Whether the caller should send the line for <paramref name="condition"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static bool GainCondition(Character character, int condition, int value)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (value == 0 || character.IsNpc || character.Level >= Levels.Immortal)
        {
            return false;
        }

        if ((uint)condition >= (uint)Conditions.Count)
        {
            return false;
        }

        int[] conditions = character.Conditions;
        int current = conditions[condition];

        // A value of -1 means the counter is frozen for this character.
        if (current == -1)
        {
            return false;
        }

        int updated = Math.Clamp(current + value, Conditions.Minimum, Conditions.Maximum);
        conditions[condition] = updated;

        if (updated != 0)
        {
            return false;
        }

        return condition != Conditions.Drunk || current != 0;
    }

    /// <summary>
    /// Divides a gain down for the affects that slow healing: poison to a quarter, plague to an
    /// eighth, and haste or slow by half.
    /// </summary>
    /// <param name="gain">Gain so far.</param>
    /// <param name="character">Character whose affects are read.</param>
    /// <returns>The adjusted gain.</returns>
    private static int ApplyAffectDivisors(int gain, Character character)
    {
        AffectedBy affects = character.AffectedBy;

        if ((affects & AffectedBy.Poison) != 0)
        {
            gain /= 4;
        }

        if ((affects & AffectedBy.Plague) != 0)
        {
            gain /= 8;
        }

        if ((affects & (AffectedBy.Haste | AffectedBy.Slow)) != 0)
        {
            gain /= 2;
        }

        return gain;
    }

    /// <summary>
    /// Divides a gain by the rate of the furniture the character sits on.
    /// </summary>
    /// <param name="gain">Gain so far.</param>
    /// <param name="character">Character whose <see cref="Character.On"/> is read.</param>
    /// <param name="slot">Which value of the furniture carries its rate.</param>
    /// <returns>The adjusted gain, which is zero when the furniture reads zero.</returns>
    private static int ApplyFurniture(int gain, Character character, int slot)
    {
        if (character.On is not { } furniture || furniture.Prototype.ItemType != ItemTypes.Furniture)
        {
            return gain;
        }

        gain = gain * furniture.Value[slot] / RateScale;

        return gain;
    }
}
