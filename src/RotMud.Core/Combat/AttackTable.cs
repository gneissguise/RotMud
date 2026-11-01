// Ported from RoT 1.4 (ROT1_4Src/src/const.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Combat;

/// <summary>
/// The <c>attack_table</c> from <c>const.c:147</c>: every way a blow can be described,
/// with the noun the damage message uses and the damage class it deals.
/// </summary>
/// <remarks>
/// <para>
/// A mobile's attack type is an index into this table, read from the area file as a word
/// like <c>claw</c> or <c>bite</c>. A weapon carries the same kind of index in
/// <c>value[3]</c>, and a bare-handed blow falls back to the character's own
/// <c>dam_type</c>.
/// </para>
/// <para>
/// The engine addresses a damage message either by skill slot (below <see cref="TypeHit"/>)
/// or by <c>TYPE_HIT + attack index</c> (at or above it), which is why
/// <see cref="TypeHit"/> exists as a constant rather than a table row.
/// </para>
/// </remarks>
public static class AttackTable
{
    /// <summary><c>TYPE_UNDEFINED</c>: derive the attack from the weapon in hand.</summary>
    public const int TypeUndefined = -1;

    /// <summary><c>TYPE_HIT</c>: the base of the attack-index range in a damage message.</summary>
    public const int TypeHit = 1000;

    /// <summary>
    /// <c>MAX_DAMAGE_MESSAGE</c>: how far past <see cref="TypeHit"/> a damage message
    /// index may go. The table itself carries one row more than this, because the C table
    /// ends with a <c>typo</c> row that the range check excludes.
    /// </summary>
    public const int MaxDamageMessage = 40;

    /// <summary>Rows in the table, one more than <see cref="MaxDamageMessage"/>.</summary>
    public const int Rows = 41;

    // Index order is the C table's order; never reorder.
    private static readonly string[] Names =
    [
        "none", "slice", "stab", "slash", "whip", "claw", "blast", "pound", "crush",
        "grep", "bite", "pierce", "suction", "beating", "digestion", "charge", "slap",
        "punch", "wrath", "magic", "divine", "cleave", "scratch", "peck", "peckb",
        "chop", "sting", "smash", "shbite", "flbite", "frbite", "acbite", "chomp",
        "drain", "thrust", "slime", "shock", "thwack", "flame", "chill", "typo",
    ];

    private static readonly string[] Nouns =
    [
        "hit", "slice", "stab", "slash", "whip", "claw", "blast", "pound", "crush",
        "grep", "bite", "pierce", "suction", "beating", "digestion", "charge", "slap",
        "punch", "wrath", "magic", "divine power", "cleave", "scratch", "peck", "peck",
        "chop", "sting", "smash", "shocking bite", "flaming bite", "freezing bite",
        "acidic bite", "chomp", "life drain", "thrust", "slime", "shock", "thwack",
        "flame", "chill", "typo",
    ];

    // -1 means "no damage class", which the C table uses for the plain hit row and which
    // damage() then turns into DAM_BASH.
    private static readonly sbyte[] Classes =
    [
        -1, DamageClass.Slash, DamageClass.Pierce, DamageClass.Slash, DamageClass.Slash,
        DamageClass.Slash, DamageClass.Bash, DamageClass.Bash, DamageClass.Bash,
        DamageClass.Slash, DamageClass.Pierce, DamageClass.Pierce, DamageClass.Bash,
        DamageClass.Bash, DamageClass.Acid, DamageClass.Bash, DamageClass.Bash,
        DamageClass.Bash, DamageClass.Energy, DamageClass.Energy, DamageClass.Holy,
        DamageClass.Slash, DamageClass.Pierce, DamageClass.Pierce, DamageClass.Bash,
        DamageClass.Slash, DamageClass.Pierce, DamageClass.Bash, DamageClass.Lightning,
        DamageClass.Fire, DamageClass.Cold, DamageClass.Acid, DamageClass.Pierce,
        DamageClass.Negative, DamageClass.Pierce, DamageClass.Acid, DamageClass.Lightning,
        DamageClass.Bash, DamageClass.Fire, DamageClass.Cold, DamageClass.Slash,
    ];

    /// <summary>The bare name of an attack, the <c>name</c> column.</summary>
    /// <param name="index">Attack index from a mobile prototype or a weapon.</param>
    /// <returns>The name, or <c>hit</c> when the index is out of range.</returns>
    public static ReadOnlySpan<char> NameOf(int index) =>
        (uint)index < (uint)Names.Length ? Names[index] : Nouns[0];

    /// <summary>The noun the damage message uses, the <c>noun</c> column.</summary>
    /// <param name="index">Attack index from a mobile prototype or a weapon.</param>
    /// <returns>The noun, or <c>hit</c> when the index is out of range.</returns>
    public static ReadOnlySpan<char> NounOf(int index) =>
        (uint)index < (uint)Nouns.Length ? Nouns[index] : Nouns[0];

    /// <summary>
    /// The damage class of an attack, the <c>damage</c> column. The table's <c>-1</c> slot
    /// becomes <see cref="DamageClass.Bash"/>, exactly as <c>one_hit</c> does before it
    /// computes armour.
    /// </summary>
    /// <param name="index">Attack index from a mobile prototype or a weapon.</param>
    /// <returns>A <see cref="DamageClass"/> value.</returns>
    public static int ClassOf(int index)
    {
        if ((uint)index >= (uint)Classes.Length)
        {
            return DamageClass.Bash;
        }

        sbyte value = Classes[index];
        return value < 0 ? DamageClass.Bash : value;
    }

    /// <summary>
    /// Resolves an attack name the way <c>attack_lookup</c> does: a case-insensitive prefix
    /// match with the first character required, in table order.
    /// </summary>
    /// <param name="name">Word read from an area file or typed by a builder.</param>
    /// <returns>The attack index, or zero (<c>none</c>) when nothing matched.</returns>
    public static int Lookup(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return 0;
        }

        for (int index = 0; index < Names.Length; index++)
        {
            if (Names[index].Length != 0
                && char.ToLowerInvariant(Names[index][0]) == char.ToLowerInvariant(name[0])
                && Names[index].AsSpan().StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return 0;
    }

    /// <summary>
    /// Resolves a damage type the way <c>one_hit</c> does when it builds a message: an
    /// undefined type takes the weapon's index, or the character's own, plus
    /// <see cref="TypeHit"/>.
    /// </summary>
    /// <param name="damageType">Type the caller passed, possibly <see cref="TypeUndefined"/>.</param>
    /// <param name="attackIndex">Weapon attack index, or the attacker's own.</param>
    /// <returns>A skill slot or a <c>TYPE_HIT</c> offset.</returns>
    public static int Resolve(int damageType, int attackIndex) =>
        damageType == TypeUndefined ? TypeHit + attackIndex : damageType;
}
