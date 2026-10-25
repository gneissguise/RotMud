namespace RotMud.Core.Domain;

/// <summary>
/// A live area: the runtime half of <c>area_data</c> in
/// <c>ROT1_4Src/src/merc.h</c>. Holds the area's prototype lists plus the
/// bookkeeping <c>area_update</c> needs.
/// </summary>
/// <remarks>
/// The prototype lists are copies of the loader's lists, so world assembly can
/// replace converted object prototypes without mutating the parsed
/// <c>AreaFile</c>.
/// </remarks>
public sealed class Area
{
    /// <summary>Creates an area around its header.</summary>
    /// <param name="header">Area header from the area file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="header"/> is null.</exception>
    public Area(AreaHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);

        Header = header;
    }

    /// <summary>Area header, including the vnum range.</summary>
    public AreaHeader Header { get; }

    /// <summary>Area name.</summary>
    public string Name => Header.Name;

    /// <summary>Lowest vnum in the area's declared range.</summary>
    public int MinVnum => Header.MinVnum;

    /// <summary>Highest vnum in the area's declared range.</summary>
    public int MaxVnum => Header.MaxVnum;

    /// <summary>Mobile prototypes loaded for this area.</summary>
    public List<MobileData> Mobiles { get; init; } = [];

    /// <summary>Object prototypes loaded for this area, with legacy conversions applied.</summary>
    public List<ObjectData> Objects { get; init; } = [];

    /// <summary>Room prototypes loaded for this area.</summary>
    public List<RoomData> Rooms { get; init; } = [];

    /// <summary>Shops loaded for this area.</summary>
    public List<ShopData> Shops { get; init; } = [];

    /// <summary>MobProg code blocks loaded for this area.</summary>
    public List<MobProgData> MobProgs { get; init; } = [];

    /// <summary>Special procedure bindings loaded for this area, keyed by mobile vnum.</summary>
    public Dictionary<int, string> Specials { get; init; } = [];

    /// <summary>
    /// Area age in area ticks, from <c>area_data.age</c>. <c>area_update</c>
    /// increments it and repops when it reaches 15 or 31.
    /// </summary>
    public int Age { get; set; }

    /// <summary>Characters currently inside the area, from <c>area_data.nplayer</c>.</summary>
    public int PlayerCount { get; set; }

    /// <summary>Whether the area has been marked empty by <c>area_update</c>.</summary>
    public bool IsEmpty { get; set; }

    /// <summary>Whether <paramref name="vnum"/> falls inside this area's declared range.</summary>
    /// <param name="vnum">Virtual number to test.</param>
    public bool Contains(int vnum) => vnum >= MinVnum && vnum <= MaxVnum;
}
