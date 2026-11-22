namespace RotMud.Core.Domain;

// The vnum indexes and live counts: the port's replacement for the source's
// 1024-bucket hash tables and the count fields on each index record.
public sealed partial class MudWorld
{
    private readonly Dictionary<int, Room> _roomsByVnum = [];
    private readonly Dictionary<int, List<GameObject>> _liveObjectsByVnum = [];
    private readonly Dictionary<int, MobileData> _mobilesByVnum = [];
    private readonly Dictionary<int, ObjectData> _objectsByVnum = [];
    private readonly Dictionary<int, int> _mobileCounts = [];
    private readonly Dictionary<int, int> _objectCounts = [];
    private readonly Dictionary<int, ShopData> _shopsByKeeper = [];

    /// <summary>How many mobile prototypes are loaded, the <c>top_mob_index</c> count.</summary>
    public int MobilePrototypeCount => _mobilesByVnum.Count;

    /// <summary>How many object prototypes are loaded, the <c>top_obj_index</c> count.</summary>
    public int ObjectPrototypeCount => _objectsByVnum.Count;

    /// <summary>How many shopkeepers are loaded, the <c>top_shop</c> count.</summary>
    public int ShopCount => _shopsByKeeper.Count;

    /// <summary>
    /// Looks up the shop a mobile keeps, the <c>pIndexData-&gt;pShop</c> lookup.
    /// </summary>
    /// <param name="keeperVnum">Mobile prototype vnum.</param>
    /// <returns>The shop settings, or null when that mobile keeps no shop.</returns>
    /// <remarks>
    /// The source hangs the table off the mobile prototype, so anything that can name a
    /// prototype can ask whether it trades. Indexing by vnum here keeps the prototypes
    /// immutable and still answers in one lookup.
    /// </remarks>
    public ShopData? GetShop(int keeperVnum) => _shopsByKeeper.GetValueOrDefault(keeperVnum);

    /// <summary>Looks up a room by vnum.</summary>
    /// <param name="vnum">Room vnum.</param>
    /// <param name="room">The room, or null when the vnum is unknown.</param>
    public bool TryGetRoom(int vnum, out Room room) => _roomsByVnum.TryGetValue(vnum, out room!);

    /// <summary>Looks up a room by vnum.</summary>
    /// <param name="vnum">Room vnum.</param>
    /// <returns>The room, or null when the vnum is unknown.</returns>
    public Room? GetRoom(int vnum) => _roomsByVnum.GetValueOrDefault(vnum);

    /// <summary>Looks up a mobile prototype by vnum.</summary>
    /// <param name="vnum">Mobile vnum.</param>
    /// <param name="mobile">The prototype, or null when the vnum is unknown.</param>
    public bool TryGetMobilePrototype(int vnum, out MobileData mobile) =>
        _mobilesByVnum.TryGetValue(vnum, out mobile!);

    /// <summary>Looks up a mobile prototype by vnum.</summary>
    /// <param name="vnum">Mobile vnum.</param>
    /// <returns>The prototype, or null when the vnum is unknown.</returns>
    public MobileData? GetMobilePrototype(int vnum) => _mobilesByVnum.GetValueOrDefault(vnum);

    /// <summary>
    /// Whether any loaded mobile already answers to a name, the <c>mob_index_hash</c> sweep at the
    /// tail of <c>check_parse_name</c> (<c>comm.c:2740</c>).
    /// </summary>
    /// <param name="name">Candidate player name.</param>
    /// <returns>Whether a mobile's keywords start with it.</returns>
    /// <remarks>
    /// The source walks the whole hash table on every attempt rather than keeping a lookup, because
    /// the test is a prefix of a keyword rather than an equality and a builder can add a mobile at
    /// any time. This walks <see cref="Areas"/> for the same reason: an index would have to be
    /// invalidated by <c>medit create</c>, by an area reload, and by the OLC writer, and the corpus
    /// is small enough that the walk is a few microseconds on a login.
    /// </remarks>
    public bool MatchesMobileKeyword(ReadOnlySpan<char> name)
    {
        foreach (Area area in _areas)
        {
            foreach (MobileData prototype in area.Mobiles)
            {
                if (NameRules.MatchesKeywordList(name, prototype.PlayerName))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Looks up an object prototype by vnum.</summary>
    /// <param name="vnum">Object vnum.</param>
    /// <param name="prototype">The prototype, or null when the vnum is unknown.</param>
    public bool TryGetObjectPrototype(int vnum, out ObjectData prototype) =>
        _objectsByVnum.TryGetValue(vnum, out prototype!);

    /// <summary>Looks up an object prototype by vnum.</summary>
    /// <param name="vnum">Object vnum.</param>
    /// <returns>The prototype, or null when the vnum is unknown.</returns>
    public ObjectData? GetObjectPrototype(int vnum) => _objectsByVnum.GetValueOrDefault(vnum);

    /// <summary>
    /// Registers one object prototype outside an area load, which is how a world assembled
    /// incrementally or a test fixture adds an object.
    /// </summary>
    /// <param name="prototype">Prototype to index.</param>
    /// <returns><see langword="false"/> when the vnum is already taken; the first wins.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="prototype"/> is null.</exception>
    public bool AddObjectPrototype(ObjectData prototype)
    {
        ArgumentNullException.ThrowIfNull(prototype);

        return _objectsByVnum.TryAdd(prototype.Vnum, prototype);
    }

    /// <summary>
    /// Finds the area whose declared vnum range contains <paramref name="vnum"/>.
    /// The scan is linear over the loaded areas, which is fine for a few dozen of
    /// them and keeps gaps between ranges honest.
    /// </summary>
    /// <param name="vnum">Virtual number to place.</param>
    /// <returns>The owning area, or null when no range covers the vnum.</returns>
    public Area? GetAreaForVnum(int vnum)
    {
        foreach (Area area in _areas)
        {
            if (area.Contains(vnum))
            {
                return area;
            }
        }

        return null;
    }

    /// <summary>
    /// The first live object with a vnum, the <c>get_obj_type</c> scan the <c>'P'</c> reset makes.
    /// </summary>
    /// <param name="vnum">Object vnum.</param>
    /// <returns>The first live instance in creation order, or null when none exist.</returns>
    /// <remarks>
    /// The index exists because the reset engine used to walk every live object in the world for
    /// each container it filled. The list keeps creation order, so a world with two instances of
    /// one prototype answers with the older one, as the source's list walk did.
    /// </remarks>
    public GameObject? GetFirstObjectOfVnum(int vnum) =>
        _liveObjectsByVnum.TryGetValue(vnum, out List<GameObject>? live) && live.Count > 0 ? live[0] : null;

    /// <summary>
    /// How many live mobiles a prototype has, the <c>mob_index_data.count</c> the reset
    /// engine limits against.
    /// </summary>
    /// <param name="vnum">Mobile vnum.</param>
    /// <returns>The instance count, or 0 when none are alive.</returns>
    public int CountMobiles(int vnum) => _mobileCounts.GetValueOrDefault(vnum);

    /// <summary>
    /// How many live objects a prototype has, the <c>obj_index_data.count</c> the reset
    /// engine limits against.
    /// </summary>
    /// <param name="vnum">Object vnum.</param>
    /// <returns>The instance count, or 0 when none exist.</returns>
    public int CountObjects(int vnum) => _objectCounts.GetValueOrDefault(vnum);

    private static void CountUp(Dictionary<int, int> counts, int vnum) =>
        counts[vnum] = counts.GetValueOrDefault(vnum) + 1;

    private static void CountDown(Dictionary<int, int> counts, int vnum)
    {
        if (counts.TryGetValue(vnum, out int count) && count > 1)
        {
            counts[vnum] = count - 1;
        }
        else
        {
            counts.Remove(vnum);
        }
    }
}
