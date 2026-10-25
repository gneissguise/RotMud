namespace RotMud.Core.Domain;

/// <summary>
/// <c>TO_*</c> target vectors for an affect, matching <c>merc.h</c>.
/// </summary>
public enum AffectWhere
{
    Affects = 0,
    Object = 1,
    Immune = 2,
    Resist = 3,
    Vulnerable = 4,
    Weapon = 5,
    Shields = 6,
}

/// <summary>
/// AFFECT_DATA: one affect read from an object's <c>A</c> or <c>F</c> block.
/// The C list pointers and <c>valid</c> flag are runtime state and stay out of
/// the record.
/// </summary>
public sealed record AffectData
{
    /// <summary>Vector the affect targets.</summary>
    public required AffectWhere Where { get; init; }

    /// <summary>Skill or spell number, or -1 for an object apply.</summary>
    public int Type { get; init; } = -1;

    /// <summary>Level at which the affect was applied.</summary>
    public int Level { get; init; }

    /// <summary>Duration in ticks, or -1 for a permanent object apply.</summary>
    public int Duration { get; init; } = -1;

    /// <summary><c>APPLY_*</c> location number.</summary>
    public int Location { get; init; }

    /// <summary>Amount applied at <see cref="Location"/>.</summary>
    public int Modifier { get; init; }

    /// <summary>
    /// Flag bits when <see cref="Where"/> is <see cref="AffectWhere.Immune"/>,
    /// <see cref="AffectWhere.Resist"/>, <see cref="AffectWhere.Vulnerable"/>,
    /// or <see cref="AffectWhere.Shields"/>.
    /// </summary>
    public ulong BitVector { get; init; }
}
