// Ported from RoT 1.4 (rot14-src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The <c>APPLY_*</c> constants from <c>merc.h:1204</c>: what an affect modifies, which is
/// the <c>location</c> column of an affect.
/// </summary>
/// <remarks>
/// Kept as constants because the value arrives as a plain number from an area file and from
/// the spell routines, and because two of them share a number on purpose:
/// <see cref="Saves"/> and <see cref="SavingPara"/> are both 20, so a spell that names either
/// adds to the same saving throw field.
/// </remarks>
public static class ApplyLocations
{
    /// <summary><c>APPLY_NONE</c>: the affect only carries a flag bit.</summary>
    public const int None = 0;

    /// <summary><c>APPLY_STR</c>.</summary>
    public const int Strength = 1;

    /// <summary><c>APPLY_DEX</c>.</summary>
    public const int Dexterity = 2;

    /// <summary><c>APPLY_INT</c>.</summary>
    public const int Intelligence = 3;

    /// <summary><c>APPLY_WIS</c>.</summary>
    public const int Wisdom = 4;

    /// <summary><c>APPLY_CON</c>.</summary>
    public const int Constitution = 5;

    /// <summary><c>APPLY_SEX</c>.</summary>
    public const int Sex = 6;

    /// <summary><c>APPLY_CLASS</c>, accepted and ignored.</summary>
    public const int Class = 7;

    /// <summary><c>APPLY_LEVEL</c>, accepted and ignored.</summary>
    public const int Level = 8;

    /// <summary><c>APPLY_AGE</c>, accepted and ignored.</summary>
    public const int Age = 9;

    /// <summary><c>APPLY_HEIGHT</c>, accepted and ignored.</summary>
    public const int Height = 10;

    /// <summary><c>APPLY_WEIGHT</c>, accepted and ignored.</summary>
    public const int Weight = 11;

    /// <summary><c>APPLY_MANA</c>: adds to the mana maximum.</summary>
    public const int Mana = 12;

    /// <summary><c>APPLY_HIT</c>: adds to the hit point maximum.</summary>
    public const int Hit = 13;

    /// <summary><c>APPLY_MOVE</c>: adds to the movement maximum.</summary>
    public const int Move = 14;

    /// <summary><c>APPLY_GOLD</c>, accepted and ignored.</summary>
    public const int Gold = 15;

    /// <summary><c>APPLY_EXP</c>, accepted and ignored.</summary>
    public const int Experience = 16;

    /// <summary><c>APPLY_AC</c>: adds to all four armour slots.</summary>
    public const int ArmorClass = 17;

    /// <summary><c>APPLY_HITROLL</c>.</summary>
    public const int HitRoll = 18;

    /// <summary><c>APPLY_DAMROLL</c>.</summary>
    public const int DamRoll = 19;

    /// <summary><c>APPLY_SAVES</c>, the same field as <see cref="SavingPara"/>.</summary>
    public const int Saves = 20;

    /// <summary><c>APPLY_SAVING_PARA</c>, the same field as <see cref="Saves"/>.</summary>
    public const int SavingPara = 20;

    /// <summary><c>APPLY_SAVING_ROD</c>.</summary>
    public const int SavingRod = 21;

    /// <summary><c>APPLY_SAVING_PETRI</c>.</summary>
    public const int SavingPetrification = 22;

    /// <summary><c>APPLY_SAVING_BREATH</c>.</summary>
    public const int SavingBreath = 23;

    /// <summary><c>APPLY_SAVING_SPELL</c>.</summary>
    public const int SavingSpell = 24;

    /// <summary><c>APPLY_SPELL_AFFECT</c>, accepted and ignored.</summary>
    public const int SpellAffect = 25;

    /// <summary>
    /// The name the <c>affects</c> command prints for a location, the
    /// <c>affect_loc_name</c> port.
    /// </summary>
    /// <param name="location">Location to name.</param>
    /// <returns>The phrase from <c>handler.c:2935</c>.</returns>
    public static ReadOnlySpan<char> NameOf(int location) => location switch
    {
        Strength => "strength",
        Dexterity => "dexterity",
        Intelligence => "intelligence",
        Wisdom => "wisdom",
        Constitution => "constitution",
        Sex => "sex",
        Class => "class",
        Level => "level",
        Age => "age",
        Height => "height",
        Weight => "weight",
        Mana => "mana",
        Hit => "hp",
        Move => "moves",
        Gold => "gold",
        Experience => "experience",
        ArmorClass => "armor class",
        HitRoll => "hit roll",
        DamRoll => "damage roll",
        Saves => "saves",
        SavingRod => "save vs rod",
        SavingPetrification => "save vs petrification",
        SavingBreath => "save vs breath",
        SavingSpell => "save vs spell",
        SpellAffect => "spell affect",
        _ => "none",
    };
}
