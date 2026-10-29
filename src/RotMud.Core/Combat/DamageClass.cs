// Ported from RoT 1.4 (ROT1_4Src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Combat;

/// <summary>
/// The <c>DAM_*</c> constants from <c>merc.h:700</c>: what a blow is made of, which
/// decides both the armour slot it tests and the immunity bit it consults.
/// </summary>
/// <remarks>
/// Kept as constants rather than an enum because the value arrives as a plain
/// <see cref="int"/> from the attack table, and because the first four are also the
/// <c>AC_*</c> armour slots, in the same order.
/// </remarks>
public static class DamageClass
{
    /// <summary><c>DAM_NONE</c>: untyped damage, which no immunity applies to.</summary>
    public const int None = 0;

    /// <summary><c>DAM_BASH</c>.</summary>
    public const int Bash = 1;

    /// <summary><c>DAM_PIERCE</c>.</summary>
    public const int Pierce = 2;

    /// <summary><c>DAM_SLASH</c>.</summary>
    public const int Slash = 3;

    /// <summary><c>DAM_FIRE</c>.</summary>
    public const int Fire = 4;

    /// <summary><c>DAM_COLD</c>.</summary>
    public const int Cold = 5;

    /// <summary><c>DAM_LIGHTNING</c>.</summary>
    public const int Lightning = 6;

    /// <summary><c>DAM_ACID</c>.</summary>
    public const int Acid = 7;

    /// <summary><c>DAM_POISON</c>.</summary>
    public const int Poison = 8;

    /// <summary><c>DAM_NEGATIVE</c>.</summary>
    public const int Negative = 9;

    /// <summary><c>DAM_HOLY</c>.</summary>
    public const int Holy = 10;

    /// <summary><c>DAM_ENERGY</c>.</summary>
    public const int Energy = 11;

    /// <summary><c>DAM_MENTAL</c>.</summary>
    public const int Mental = 12;

    /// <summary><c>DAM_DISEASE</c>.</summary>
    public const int Disease = 13;

    /// <summary><c>DAM_DROWNING</c>.</summary>
    public const int Drowning = 14;

    /// <summary><c>DAM_LIGHT</c>.</summary>
    public const int Light = 15;

    /// <summary><c>DAM_OTHER</c>, <c>DAM_HARM</c>, <c>DAM_CHARM</c>, and <c>DAM_SOUND</c>.</summary>
    public const int Other = 16;

    /// <summary>The first magic class, matching <c>DAM_HARM</c>.</summary>
    public const int Harm = 17;

    /// <summary><c>DAM_CHARM</c>.</summary>
    public const int Charm = 18;

    /// <summary><c>DAM_SOUND</c>.</summary>
    public const int Sound = 19;

    /// <summary>
    /// Whether a blow counts as a weapon attack for the <c>IMM_WEAPON</c> and
    /// <c>IMM_MAGIC</c> split, which <c>check_immune</c> takes at <c>dam_type &lt;= 3</c>.
    /// </summary>
    /// <param name="damageClass">Damage class to test.</param>
    /// <returns>Whether the blow is physical.</returns>
    public static bool IsWeaponAttack(int damageClass) => damageClass is >= Bash and <= Slash;
}
