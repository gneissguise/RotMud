using RotMud.Core.Domain;

namespace RotMud.IO.Area;

/// <summary>Flavor of an area file, used to choose the semantic normalization.</summary>
public enum AreaFlavor
{
    /// <summary>ROT 1.4 layout, including modern <c>#AREADATA</c> files.</summary>
    Rot14 = 0,

    /// <summary>Vintage ROM 2.4 layout with legacy flag meanings.</summary>
    Rom24 = 1,
}

/// <summary>
/// Everything one <c>.are</c> file supplies after parsing. Sections can appear
/// in any order; the loader resolves references before returning the file.
/// </summary>
public sealed record AreaFile
{
    /// <summary>Parsed header from <c>#AREADATA</c> or legacy <c>#AREA</c>.</summary>
    public required AreaHeader Header { get; init; }

    /// <summary>Detected source flavor. Normalized areas keep the original flavor.</summary>
    public AreaFlavor Flavor { get; init; } = AreaFlavor.Rot14;

    /// <summary>Mobile prototypes in file order.</summary>
    public List<MobileData> Mobiles { get; init; } = [];

    /// <summary>Object prototypes in file order.</summary>
    public List<ObjectData> Objects { get; init; } = [];

    /// <summary>Rooms in file order, each with any attached resets.</summary>
    public List<RoomData> Rooms { get; init; } = [];

    /// <summary>Shops in file order.</summary>
    public List<ShopData> Shops { get; init; } = [];

    /// <summary>MobProg code blocks, resolved into mobile bindings where possible.</summary>
    public List<MobProgData> MobProgs { get; init; } = [];

    /// <summary>Special procedure names from <c>#SPECIALS</c>, keyed by mobile vnum.</summary>
    public Dictionary<int, string> Specials { get; init; } = [];
}
