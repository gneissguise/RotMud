using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;

namespace RotMud.Core.Progression;

/// <summary>The gains one level produces, for the gain message.</summary>
/// <param name="HitPoints">Maximum hit points gained.</param>
/// <param name="Mana">Maximum mana gained.</param>
/// <param name="Movement">Maximum movement points gained.</param>
/// <param name="Practice">Practices granted, from the <c>wis_app</c> table.</param>
public readonly record struct LevelGain(int HitPoints, int Mana, int Movement, int Practice);

/// <summary>
/// The vital half of <c>advance_level</c> from <c>rot14-src/src/update.c:73</c>.
/// </summary>
/// <remarks>
/// <para>
/// The formula is ported exactly, including the order of the multipliers: the raw
/// roll gains the constitution bonus, then both are taken through <c>* 9 / 10</c>
/// (integer truncation) and <c>* 7 / 4</c> for vitals, or <c>* 2</c> for movement,
/// and finally floored at 4 hp, 4 mana, and 12 movement.
/// </para>
/// <para>
/// Use <see cref="Apply"/> when the character should actually change, and
/// <see cref="Compute"/> when a caller only needs the numbers, for example to show
/// a preview or to test the arithmetic without a character. <see cref="Apply"/> also
/// grants the <c>wis_app</c> practices and the single training session that
/// <c>advance_level</c> adds.
/// </para>
/// <para>
/// The title is the caller's job, because only the caller knows whether the level was
/// raised or lowered: every caller sets it through
/// <see cref="CharacterCreation.TitleFor"/> after calling <see cref="Apply"/>, which is
/// what <c>advance_level</c> does. Deferred: the separate permanent pools, which the port
/// does not track.
/// </para>
/// </remarks>
public static class LevelUp
{
    private const int MinimumHitPoints = 4;
    private const int MinimumMana = 4;
    private const int MinimumMovement = 12;

    // con_app from const.c:2834. The first column is the hit-point bonus, the second
    // is unused here (it is the carry weight percentage).
    private static readonly int[] ConstitutionBonus =
    [
        -4, -3, -2, -2, -1, -1, -1, 0, 0, 0,
        0, 0, 0, 0, 0, 1, 2, 2, 3, 3,
        4, 4, 5, 6, 7, 8,
    ];

    /// <summary>Applies one level's vital gain to a character.</summary>
    /// <param name="character">Character gaining a level.</param>
    /// <param name="random">Gameplay generator, seeded in tests.</param>
    /// <param name="nowSeconds">
    /// Unix epoch seconds for the <c>last_level</c> stamp, or 0 when the caller has no
    /// clock, which leaves the stamp alone.
    /// </param>
    /// <returns>The gain, for the level message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
    /// <remarks>
    /// <c>advance_level</c> and <c>advance_level_quiet</c> both open by stamping
    /// <c>last_level</c> from the played hours so far, before they roll anything. The stamp
    /// is skipped when no clock is supplied, because a level without a wall clock cannot
    /// name the hour it happened at.
    /// </remarks>
    public static LevelGain Apply(Character character, Random random, long nowSeconds = 0)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);

        if (nowSeconds > 0)
        {
            PlayerClock.StampLastLevel(character, nowSeconds);
        }

        LevelGain gain = Compute(character, random);
        ref Vitals vitals = ref character.Vitals;

        vitals.MaxHit = Clamp(vitals.MaxHit + gain.HitPoints);
        vitals.MaxMana = Clamp(vitals.MaxMana + gain.Mana);
        vitals.MaxMove = Clamp(vitals.MaxMove + gain.Movement);

        character.Practice += gain.Practice;
        character.Train += 1;

        RefreshClanArmor(character);

        return gain;
    }

    /// <summary>
    /// Rebuilds the armour slots of every clan-forged piece the character is wearing.
    /// </summary>
    /// <param name="character">Character who just gained a level.</param>
    /// <remarks>
    /// <c>apply_ac</c> gives a clan object <c>level / 6</c> and that figure moves every six
    /// levels, so <c>advance_level</c> takes the old contribution back off and adds the new one.
    /// The character's level has already been raised by the time this runs, which is the order
    /// <c>gain_exp</c> and <c>do_advance</c> both use.
    /// </remarks>
    private static void RefreshClanArmor(Character character)
    {
        for (int slot = 0; slot < WearSlots.Count; slot++)
        {
            if (character.GetEquipment(slot) is not { } item || item.Clan == 0)
            {
                continue;
            }

            for (int armorSlot = 0; armorSlot < character.ArmorClass.Length; armorSlot++)
            {
                character.ArmorClass[armorSlot] +=
                    CombatMath.ApplyArmorBonus(character.Level - 1, item, slot, armorSlot);

                character.ArmorClass[armorSlot] -=
                    CombatMath.ApplyArmorBonus(character.Level, item, slot, armorSlot);
            }
        }
    }

    /// <summary>Computes one level's vital gain without touching the character.</summary>
    /// <param name="character">Character to evaluate.</param>
    /// <param name="random">Gameplay generator, seeded in tests.</param>
    /// <returns>The gain the level would add.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
    public static LevelGain Compute(Character character, Random random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);

        int constitution = character.GetCurrentStat(Stats.Constitution);
        int intelligence = character.GetCurrentStat(Stats.Intelligence);
        int wisdom = character.GetCurrentStat(Stats.Wisdom);
        int dexterity = character.GetCurrentStat(Stats.Dexterity);

        int hitPoints = ConstitutionBonusAt(constitution)
            + Roll.Range(random, ClassTable.HitPointMinimum(character.Class), ClassTable.HitPointMaximum(character.Class));

        int mana = Roll.Range(random, 4, ((4 * intelligence) + wisdom) / 2);

        if (!ClassTable.GainsMana(character.Class))
        {
            mana /= 3;
        }

        int movement = Roll.Range(random, 1, (constitution + dexterity) / 5);

        hitPoints = hitPoints * 9 / 10;
        hitPoints = hitPoints * 7 / 4;
        mana = mana * 9 / 10;
        mana = mana * 7 / 4;
        movement = movement * 9 / 10;
        movement *= 2;

        return new LevelGain(
            Math.Max(MinimumHitPoints, hitPoints),
            Math.Max(MinimumMana, mana),
            Math.Max(MinimumMovement, movement),
            PracticesPerLevel(character));
    }

    /// <summary>Practices a level of this wisdom would grant, from <c>wis_app</c>.</summary>
    /// <param name="character">Character to evaluate.</param>
    /// <returns>The practice count, which <see cref="Apply"/> adds to the character.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static int PracticesPerLevel(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return AttributeTables.PracticeGain(character.GetCurrentStat(Stats.Wisdom));
    }

    private static int ConstitutionBonusAt(int constitution) =>
        (uint)constitution < ConstitutionBonus.Length ? ConstitutionBonus[constitution] : 0;

    private static short Clamp(int value) =>
        (short)Math.Clamp(value, Vitals.MinValue, Vitals.MaxValue);
}
