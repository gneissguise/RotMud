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

    /// <summary>
    /// Whether this area came from a stored area document rather than from the corpus file.
    /// </summary>
    /// <remarks>
    /// Set by the overlay that applies a builder's save at boot, and carried onto the live
    /// <see cref="Area"/> so <c>alist</c> can show which copy is live.
    /// </remarks>
    public bool FromDatabase { get; init; }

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

    /// <summary>Help entries from <c>#HELPS</c>, in file order.</summary>
    public List<HelpData> Helps { get; init; } = [];

    /// <summary>Social records from <c>#SOCIALS</c>, in file order.</summary>
    public List<SocialData> Socials { get; init; } = [];

    /// <summary>
    /// Resets whose target room lives in another file. <c>load_resets</c> can join
    /// these because earlier areas are already loaded, so world assembly attaches
    /// them after every room exists.
    /// </summary>
    public List<OrphanReset> OrphanResets { get; init; } = [];

    /// <summary>Door resets whose target room lives in another file.</summary>
    public List<OrphanDoorReset> OrphanDoorResets { get; init; } = [];
}

/// <summary>A reset that could not be attached while its own file was loading.</summary>
/// <param name="RoomVnum">Room that owns the reset.</param>
/// <param name="Reset">The reset record.</param>
public sealed record OrphanReset(int RoomVnum, ResetData Reset);

/// <summary>A door reset that could not be attached while its own file was loading.</summary>
/// <param name="RoomVnum">Room that owns the door.</param>
/// <param name="Door">Door number, from 0 to 5.</param>
/// <param name="LockState">Lock state from the file: 1 closed, 2 closed and locked.</param>
public sealed record OrphanDoorReset(int RoomVnum, int Door, int LockState);
