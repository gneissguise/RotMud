// Ported from RoT 1.4 (rot14-src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Combat;

/// <summary>
/// The weapon type column of <c>weapon_table</c> (<c>const.c:102</c>) and the skill each
/// type is practised through, the pair that <c>get_weapon_sn</c> returns
/// (<c>handler.c:525</c>).
/// </summary>
/// <remarks>
/// The type is stored in a weapon's <c>value[0]</c>. Anything the table does not name is
/// exotic, which ROT treats as skill slot -1: a mobile fights it at three times its level
/// and a player never improves at it.
/// </remarks>
public static class WeaponTypes
{
    /// <summary><c>WEAPON_EXOTIC</c>.</summary>
    public const int Exotic = 0;

    /// <summary><c>WEAPON_SWORD</c>.</summary>
    public const int Sword = 1;

    /// <summary><c>WEAPON_DAGGER</c>.</summary>
    public const int Dagger = 2;

    /// <summary><c>WEAPON_SPEAR</c>, which also covers staves.</summary>
    public const int Spear = 3;

    /// <summary><c>WEAPON_MACE</c>.</summary>
    public const int Mace = 4;

    /// <summary><c>WEAPON_AXE</c>.</summary>
    public const int Axe = 5;

    /// <summary><c>WEAPON_FLAIL</c>.</summary>
    public const int Flail = 6;

    /// <summary><c>WEAPON_WHIP</c>.</summary>
    public const int Whip = 7;

    /// <summary><c>WEAPON_POLEARM</c>.</summary>
    public const int Polearm = 8;

    /// <summary>
    /// The skill slot a weapon type practises, the <c>switch</c> in <c>get_weapon_sn</c>.
    /// </summary>
    /// <param name="weaponType">Weapon type from <c>value[0]</c>.</param>
    /// <returns>A skill slot, or -1 for an exotic weapon.</returns>
    public static int SkillOf(int weaponType) => weaponType switch
    {
        Sword => CombatSkills.Sword,
        Dagger => CombatSkills.Dagger,
        Spear => CombatSkills.Spear,
        Mace => CombatSkills.Mace,
        Axe => CombatSkills.Axe,
        Flail => CombatSkills.Flail,
        Whip => CombatSkills.Whip,
        Polearm => CombatSkills.Polearm,
        _ => -1,
    };

    /// <summary>The name the weapon selection lists show.</summary>
    /// <param name="weaponType">Weapon type from <c>value[0]</c>.</param>
    /// <returns>The word from <c>weapon_table</c>, or an empty span when unknown.</returns>
    public static ReadOnlySpan<char> NameOf(int weaponType) => weaponType switch
    {
        Sword => "sword",
        Dagger => "dagger",
        Spear => "spear",
        Mace => "mace",
        Axe => "axe",
        Flail => "flail",
        Whip => "whip",
        Polearm => "polearm",
        _ => default,
    };
}

/// <summary>
/// The <c>WEAPON_*</c> bits of a weapon's <c>value[4]</c> (<c>merc.h:1163</c>).
/// </summary>
/// <remarks>
/// Only <see cref="Sharp"/> has a consumer so far, because the elemental bits need the
/// affect system to apply and wear off.
/// </remarks>
[Flags]
public enum WeaponFlags
{
    /// <summary>No special behaviour.</summary>
    None = 0,

    /// <summary><c>WEAPON_FLAMING</c>.</summary>
    Flaming = 1 << 0,

    /// <summary><c>WEAPON_FROST</c>.</summary>
    Frost = 1 << 1,

    /// <summary><c>WEAPON_VAMPIRIC</c>.</summary>
    Vampiric = 1 << 2,

    /// <summary><c>WEAPON_SHARP</c>: the critical that doubles a blow.</summary>
    Sharp = 1 << 3,

    /// <summary><c>WEAPON_VORPAL</c>.</summary>
    Vorpal = 1 << 4,

    /// <summary><c>WEAPON_TWO_HANDS</c>.</summary>
    TwoHands = 1 << 5,

    /// <summary><c>WEAPON_SHOCKING</c>.</summary>
    Shocking = 1 << 6,

    /// <summary><c>WEAPON_POISON</c>.</summary>
    Poison = 1 << 7,
}
