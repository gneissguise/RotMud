using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// OBJ_INDEX_DATA: an object prototype. Fields mirror the <c>#OBJECTS</c> and
/// <c>#OBJOLD</c> columns; runtime counts and graph pointers are not part of the
/// record.
/// </summary>
/// <remarks>
/// Every column <c>oedit</c> writes is settable, because the editor mutates the prototype in
/// place and the area writer serialises the same object back out. <see cref="Vnum"/> is the
/// identity and stays fixed, and <see cref="NewFormat"/> records which file format the record
/// came from.
/// </remarks>
public sealed record ObjectData
{
    /// <summary>Slot count in <see cref="Value"/>, matching <c>value[5]</c>.</summary>
    public const int ValueCount = 5;

    /// <summary>Object vnum.</summary>
    public required int Vnum { get; init; }

    /// <summary>Space-delimited keyword phrase used by <c>is_name</c>.</summary>
    public required string Name { get; set; }

    /// <summary>Short description used in inventory and combat lines.</summary>
    public required string ShortDescription { get; set; }

    /// <summary>Description shown by <c>look</c> at the object.</summary>
    public required string Description { get; set; }

    /// <summary>Material word.</summary>
    public string Material { get; set; } = "";

    /// <summary>Item type from <c>item_lookup</c>.</summary>
    public int ItemType { get; set; }

    /// <summary><c>ITEM_*</c> extra bits.</summary>
    public ExtraFlags ExtraFlags { get; set; }

    /// <summary><c>ITEM_*</c> wear bits.</summary>
    public WearFlags WearFlags { get; set; }

    /// <summary>Item values; the layout depends on <see cref="ItemType"/>.</summary>
    public int[] Value { get; set; } = new int[ValueCount];

    /// <summary>Level.</summary>
    public int Level { get; set; }

    /// <summary>
    /// Weight in tenths of a pound, the unit used by <c>can_carry_w</c> and by
    /// the object's own <c>weight</c> field.
    /// </summary>
    public int Weight { get; set; }

    /// <summary>Base cost in silver.</summary>
    public int Cost { get; set; }

    /// <summary>Condition percentage, 0 to 100.</summary>
    public int Condition { get; set; } = 100;

    /// <summary>Applies from <c>A</c> and <c>F</c> blocks.</summary>
    public List<AffectData> Affects { get; set; } = [];

    /// <summary>Extra descriptions from <c>E</c> blocks.</summary>
    public List<ExtraDescription> ExtraDescriptions { get; set; } = [];

    /// <summary>Clan number from <c>clan_lookup</c>.</summary>
    public int Clan { get; set; }

    /// <summary>Class number from <c>class_lookup</c>.</summary>
    public int Class { get; set; }

    /// <summary>
    /// True for <c>#OBJECTS</c> records and false for <c>#OBJOLD</c>. Legacy
    /// objects remain pre-conversion until Phase 2.4 world assembly.
    /// </summary>
    public bool NewFormat { get; init; }
}
