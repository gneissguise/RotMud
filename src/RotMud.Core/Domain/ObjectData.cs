using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// OBJ_INDEX_DATA: an object prototype. Fields mirror the <c>#OBJECTS</c> and
/// <c>#OBJOLD</c> columns; runtime counts and graph pointers are not part of the
/// record.
/// </summary>
public sealed record ObjectData
{
    /// <summary>Slot count in <see cref="Value"/>, matching <c>value[5]</c>.</summary>
    public const int ValueCount = 5;

    /// <summary>Object vnum.</summary>
    public required int Vnum { get; init; }

    /// <summary>Space-delimited keyword phrase used by <c>is_name</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Short description used in inventory and combat lines.</summary>
    public required string ShortDescription { get; init; }

    /// <summary>Description shown by <c>look</c> at the object.</summary>
    public required string Description { get; init; }

    /// <summary>Material word.</summary>
    public string Material { get; init; } = "";

    /// <summary>Item type from <c>item_lookup</c>.</summary>
    public int ItemType { get; init; }

    /// <summary><c>ITEM_*</c> extra bits.</summary>
    public ExtraFlags ExtraFlags { get; init; }

    /// <summary><c>ITEM_*</c> wear bits.</summary>
    public WearFlags WearFlags { get; init; }

    /// <summary>Item values; the layout depends on <see cref="ItemType"/>.</summary>
    public int[] Value { get; init; } = new int[ValueCount];

    /// <summary>Level.</summary>
    public int Level { get; init; }

    /// <summary>
    /// Weight in tenths of a pound, the unit used by <c>can_carry_w</c> and by
    /// the object's own <c>weight</c> field.
    /// </summary>
    public int Weight { get; init; }

    /// <summary>Base cost in silver.</summary>
    public int Cost { get; init; }

    /// <summary>Condition percentage, 0 to 100.</summary>
    public int Condition { get; init; } = 100;

    /// <summary>Applies from <c>A</c> and <c>F</c> blocks.</summary>
    public List<AffectData> Affects { get; init; } = [];

    /// <summary>Extra descriptions from <c>E</c> blocks.</summary>
    public List<ExtraDescription> ExtraDescriptions { get; init; } = [];

    /// <summary>Clan number from <c>clan_lookup</c>.</summary>
    public int Clan { get; init; }

    /// <summary>Class number from <c>class_lookup</c>.</summary>
    public int Class { get; init; }

    /// <summary>
    /// True for <c>#OBJECTS</c> records and false for <c>#OBJOLD</c>. Legacy
    /// objects remain pre-conversion until Phase 2.4 world assembly.
    /// </summary>
    public bool NewFormat { get; init; }
}
