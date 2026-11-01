namespace RotMud.Core.Domain;

/// <summary>
/// The attribute lookup tables from <c>const.c</c> that the level, practice, training,
/// carry, and combat paths read: <c>int_app</c> for the learning rate, <c>wis_app</c> for
/// the practices a level grants, <c>str_app</c> for what a character can carry, wield, hit,
/// and damage with, and <c>dex_app</c> for what their reflexes add to their armour.
/// </summary>
/// <remarks>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>. All four tables are indexed from 0 to 25.
/// </remarks>
public static class AttributeTables
{
    /// <summary>Highest attribute score the tables cover.</summary>
    public const int Maximum = 25;

    // int_app learn column, const.c:2739.
    private static readonly short[] LearnRates =
    [
        3, 5, 7, 8, 9, 10, 11, 12, 13, 15, 17, 19, 22, 25,
        28, 31, 34, 37, 40, 44, 49, 55, 60, 70, 80, 85,
    ];

    // wis_app practice column, const.c:2771.
    private static readonly short[] PracticeGains =
    [
        0, 0, 0, 0, 0, 1, 1, 1, 1, 1,
        1, 1, 1, 1, 1, 2, 2, 2, 3, 3,
        3, 3, 4, 4, 4, 5,
    ];

    // str_app tohit column, const.c:2707.
    private static readonly short[] HitRollBonuses =
    [
        -5, -5, -3, -3, -2, -2, -1, -1, 0, 0, 0, 0, 0, 0,
        0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6,
    ];

    // str_app todam column, const.c:2707.
    private static readonly short[] DamageRollBonuses =
    [
        -4, -4, -2, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0,
        1, 1, 2, 3, 3, 4, 5, 6, 6, 7, 8, 9,
    ];

    // str_app carry column, const.c:2707.
    private static readonly short[] CarryCapacities =
    [
        0, 3, 3, 10, 25, 55, 80, 90, 100, 100, 115, 115, 130, 130,
        140, 150, 165, 180, 200, 225, 250, 300, 350, 400, 450, 500,
    ];

    // str_app wield column, const.c:2707.
    private static readonly short[] WieldWeights =
    [
        0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13,
        14, 15, 16, 22, 25, 30, 35, 40, 45, 50, 55, 60,
    ];

    /// <summary>
    /// The <c>int_app[].learn</c> value, which is divided by a skill's class rating to
    /// decide how much one practice session adds.
    /// </summary>
    /// <param name="intelligence">Current intelligence.</param>
    /// <returns>The learning rate, clamped to the table's range.</returns>
    public static int LearnRate(int intelligence) =>
        LearnRates[Math.Clamp(intelligence, Stats.Minimum, Maximum)];

    /// <summary>
    /// The <c>wis_app[].practice</c> value, the practices a level of this wisdom grants.
    /// </summary>
    /// <param name="wisdom">Current wisdom.</param>
    /// <returns>The practice count, clamped to the table's range.</returns>
    public static int PracticeGain(int wisdom) =>
        PracticeGains[Math.Clamp(wisdom, Stats.Minimum, Maximum)];

    // dex_app defensive column, const.c:2803. A reflex bonus is a subtraction from the
    // armour class, so a high dexterity is negative and helps.
    private static readonly short[] DefensiveBonuses =
    [
        60, 50, 50, 40, 30, 20, 10, 0, 0, 0, 0, 0, 0, 0,
        0, -10, -15, -20, -30, -40, -50, -60, -75, -90, -105, -120,
    ];

    /// <summary>
    /// The <c>str_app[].tohit</c> value that <c>GET_HITROLL</c> folds into the attack roll.
    /// </summary>
    /// <param name="strength">Current strength.</param>
    /// <returns>The table value, clamped to the table's range.</returns>
    public static int HitRollBonus(int strength) =>
        HitRollBonuses[Math.Clamp(strength, Stats.Minimum, Maximum)];

    /// <summary>
    /// The <c>str_app[].todam</c> value that <c>GET_DAMROLL</c> folds into the damage roll.
    /// </summary>
    /// <param name="strength">Current strength.</param>
    /// <returns>The table value, clamped to the table's range.</returns>
    public static int DamageRollBonus(int strength) =>
        DamageRollBonuses[Math.Clamp(strength, Stats.Minimum, Maximum)];

    /// <summary>
    /// The <c>dex_app[].defensive</c> value that <c>GET_AC</c> adds to every armour slot, but
    /// only while the defender is awake.
    /// </summary>
    /// <param name="dexterity">Current dexterity.</param>
    /// <returns>The table value, clamped to the table's range.</returns>
    public static int DefensiveBonus(int dexterity) =>
        DefensiveBonuses[Math.Clamp(dexterity, Stats.Minimum, Maximum)];

    /// <summary>
    /// The <c>str_app[].carry</c> value, the carry weight multiplier
    /// <c>can_carry_w</c> applies.
    /// </summary>
    /// <param name="strength">Current strength.</param>
    /// <returns>The table value, clamped to the table's range.</returns>
    public static int CarryCapacity(int strength) =>
        CarryCapacities[Math.Clamp(strength, Stats.Minimum, Maximum)];

    /// <summary>
    /// The <c>str_app[].wield</c> value, the heaviest weapon this strength can wield.
    /// </summary>
    /// <param name="strength">Current strength.</param>
    /// <returns>The table value, clamped to the table's range.</returns>
    public static int WieldWeight(int strength) =>
        WieldWeights[Math.Clamp(strength, Stats.Minimum, Maximum)];
}
