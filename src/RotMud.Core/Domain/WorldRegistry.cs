namespace RotMud.Core.Domain;

// The content registries: areas, live rooms, characters, objects, help, and socials.
// Kept on the world so two worlds in one process never share a list.
public sealed partial class MudWorld
{
    private readonly List<Area> _areas = [];
    private readonly List<Room> _rooms = [];
    private readonly List<Character> _characters = [];
    private readonly LiveObjectList _gameObjects = new();
    private readonly List<HelpData> _helps = [];
    private readonly List<SocialData> _socials = [];
    private long _lastCharacterId;

    /// <summary>Areas in load order.</summary>
    public IReadOnlyList<Area> Areas => _areas;

    /// <summary>Rooms in load order.</summary>
    public IReadOnlyList<Room> Rooms => _rooms;

    /// <summary>Instanced characters in creation order.</summary>
    public IReadOnlyList<Character> Characters => _characters;

    /// <summary>Live objects in creation order, with constant-time removal.</summary>
    public LiveObjectList GameObjects => _gameObjects;

    /// <summary>
    /// Help entries in load order. <c>help</c> scans these by keyword, and
    /// <c>credits</c> resolves the <c>diku</c> entry, which is a licence
    /// obligation rather than a convenience.
    /// </summary>
    public IReadOnlyList<HelpData> Helps => _helps;

    /// <summary>Adds a help entry.</summary>
    /// <param name="help">Entry to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="help"/> is null.</exception>
    public void AddHelp(HelpData help)
    {
        ArgumentNullException.ThrowIfNull(help);

        _helps.Add(help);
    }

    /// <summary>Social records in load order, the social fallback table.</summary>
    public IReadOnlyList<SocialData> Socials => _socials;

    /// <summary>Adds a social record.</summary>
    /// <param name="social">Record to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="social"/> is null.</exception>
    public void AddSocial(SocialData social)
    {
        ArgumentNullException.ThrowIfNull(social);

        _socials.Add(social);
    }

    /// <summary>
    /// Registers an area and wraps each of its room prototypes in a
    /// <see cref="Room"/>. Call this after prototype conversion so the
    /// registered object prototypes are the converted ones.
    /// </summary>
    /// <param name="area">Area to register.</param>
    /// <exception cref="ArgumentNullException"><paramref name="area"/> is null.</exception>
    public void AddArea(Area area)
    {
        ArgumentNullException.ThrowIfNull(area);

        area.Vnum = _areas.Count;
        _areas.Add(area);

        foreach (RoomData prototype in area.Rooms)
        {
            if (_roomsByVnum.ContainsKey(prototype.Vnum))
            {
                AddDiagnostic(
                    $"Duplicate room vnum {prototype.Vnum} in area '{area.Name}'. The first definition wins.");
                continue;
            }

            Room room = new(prototype) { Area = area };
            _roomsByVnum.Add(prototype.Vnum, room);
            _rooms.Add(room);
        }

        foreach (MobileData prototype in area.Mobiles)
        {
            if (!_mobilesByVnum.TryAdd(prototype.Vnum, prototype))
            {
                AddDiagnostic(
                    $"Duplicate mobile vnum {prototype.Vnum} in area '{area.Name}'. The first definition wins.");
            }
        }

        foreach (ObjectData prototype in area.Objects)
        {
            if (!_objectsByVnum.TryAdd(prototype.Vnum, prototype))
            {
                AddDiagnostic(
                    $"Duplicate object vnum {prototype.Vnum} in area '{area.Name}'. The first definition wins.");
            }
        }

        foreach (ShopData shop in area.Shops)
        {
            if (!_shopsByKeeper.TryAdd(shop.Keeper, shop))
            {
                AddDiagnostic(
                    $"Duplicate shop for keeper {shop.Keeper} in area '{area.Name}'. The first definition wins.");
            }
        }

        _helps.AddRange(area.Helps);
        _socials.AddRange(area.Socials);
    }

    /// <summary>
    /// Reorders the loaded areas to match a saved listing, the <c>asave list</c> order.
    /// </summary>
    /// <param name="fileNames">Area file names, in the order the listing gives them.</param>
    /// <remarks>
    /// <para>
    /// The corpus is read-only, so a builder's saved order cannot rewrite <c>area.lst</c>. It is
    /// applied here instead, over the world phase one assembled, which is why the boot reports it
    /// as persisted state rather than as a seed.
    /// </para>
    /// <para>
    /// A name the world does not hold is ignored, and an area the listing does not name keeps its
    /// relative order at the end: a saved listing can rearrange what the corpus holds, but it
    /// cannot delete it. Room, mobile, and object indexes are not touched, because only the area
    /// list and the OLC numbers that the editors print depend on this order.
    /// </para>
    /// </remarks>
    public void ReorderAreas(IReadOnlyList<string> fileNames)
    {
        ArgumentNullException.ThrowIfNull(fileNames);

        if (fileNames.Count == 0 || _areas.Count < 2)
        {
            return;
        }

        List<Area> ordered = new(_areas.Count);

        foreach (string raw in fileNames)
        {
            string name = NormalizeFileName(raw);

            foreach (Area area in _areas)
            {
                if (ordered.Contains(area)
                    || !string.Equals(NormalizeFileName(area.Header.FileName), name, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ordered.Add(area);
                break;
            }
        }

        if (ordered.Count == 0)
        {
            return;
        }

        foreach (Area area in _areas)
        {
            if (!ordered.Contains(area))
            {
                ordered.Add(area);
            }
        }

        _areas.Clear();
        _areas.AddRange(ordered);

        for (int index = 0; index < _areas.Count; index++)
        {
            _areas[index].Vnum = index;
        }
    }

    /// <summary>Reduces an area header or listing name to the file name the corpus uses.</summary>
    /// <param name="name">Area file name.</param>
    /// <returns>The name with an <c>.are</c> extension.</returns>
    private static string NormalizeFileName(string name)
    {
        string file = Path.GetFileName(name.Trim());

        return file.EndsWith(".are", StringComparison.OrdinalIgnoreCase) ? file : file + ".are";
    }

    /// <summary>
    /// Registers an object prototype, the <c>oedit create</c> path.
    /// </summary>
    /// <param name="area">Area that owns the object.</param>
    /// <param name="prototype">Prototype to add.</param>
    /// <returns>The prototype, or null when the vnum is taken.</returns>
    public ObjectData? AddObject(Area area, ObjectData prototype)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(prototype);

        if (!_objectsByVnum.TryAdd(prototype.Vnum, prototype))
        {
            return null;
        }

        area.Objects.Add(prototype);
        return prototype;
    }

    /// <summary>
    /// Registers a keeper's shop, the <c>shop assign</c> half of the area editor's bookkeeping.
    /// </summary>
    /// <param name="area">Area that owns the keeper.</param>
    /// <param name="shop">Shop record to add.</param>
    /// <returns><see langword="false"/> when that keeper already trades.</returns>
    public bool AddShop(Area area, ShopData shop)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(shop);

        if (!_shopsByKeeper.TryAdd(shop.Keeper, shop))
        {
            return false;
        }

        area.Shops.Add(shop);
        return true;
    }

    /// <summary>
    /// Drops a keeper's shop, the <c>shop remove</c> half of the same bookkeeping.
    /// </summary>
    /// <param name="area">Area that owns the keeper.</param>
    /// <param name="keeperVnum">Mobile prototype vnum that stops trading.</param>
    /// <returns>The record that was removed, or null when that keeper kept no shop.</returns>
    public ShopData? RemoveShop(Area area, int keeperVnum)
    {
        ArgumentNullException.ThrowIfNull(area);

        if (!_shopsByKeeper.Remove(keeperVnum, out ShopData? shop))
        {
            return null;
        }

        area.Shops.Remove(shop);
        return shop;
    }

    /// <summary>
    /// Registers a room prototype the OLC room editor just created, the
    /// <c>new_room_index</c> and hash insert of <c>redit_create</c>.
    /// </summary>
    /// <param name="area">Area the room belongs to.</param>
    /// <param name="prototype">Room prototype to add.</param>
    /// <returns>The live room, or null when that vnum is already taken.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public Room? AddRoom(Area area, RoomData prototype)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(prototype);

        if (_roomsByVnum.ContainsKey(prototype.Vnum))
        {
            return null;
        }

        Room room = new(prototype) { Area = area };

        _roomsByVnum.Add(prototype.Vnum, room);
        _rooms.Add(room);
        area.Rooms.Add(prototype);

        return room;
    }

    /// <summary>
    /// Registers a mobile prototype, the <c>medit create</c> path.
    /// </summary>
    /// <param name="area">Area that owns the mobile.</param>
    /// <param name="prototype">Prototype to add.</param>
    /// <returns>The prototype, or null when the vnum is taken.</returns>
    /// <remarks>
    /// A prototype is its own runtime record, so unlike <see cref="AddRoom"/> there is nothing to
    /// instance: the mobile index entry is the record a builder then edits.
    /// </remarks>
    public MobileData? AddMobile(Area area, MobileData prototype)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(prototype);

        if (!_mobilesByVnum.TryAdd(prototype.Vnum, prototype))
        {
            return null;
        }

        area.Mobiles.Add(prototype);
        return prototype;
    }

    /// <summary>Reserves the next character identifier.</summary>
    /// <returns>A unique, strictly increasing identifier.</returns>
    public long NewCharacterId() => ++_lastCharacterId;

    /// <summary>Adds a live character to the world list.</summary>
    /// <param name="character">Character to track.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public void AddCharacter(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        _characters.Add(character);

        if (character.Prototype is MobileData prototype)
        {
            CountUp(_mobileCounts, prototype.Vnum);
        }
    }

    /// <summary>Removes a live character from the world list.</summary>
    /// <param name="character">Character to forget.</param>
    /// <returns>Whether the character was tracked.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public bool RemoveCharacter(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (!_characters.Remove(character))
        {
            return false;
        }

        if (character.Prototype is MobileData prototype)
        {
            CountDown(_mobileCounts, prototype.Vnum);
        }

        return true;
    }

    /// <summary>Adds a live object to the world list.</summary>
    /// <param name="item">Object to track.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void AddGameObject(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!_gameObjects.Add(item))
        {
            return;
        }

        if (!_liveObjectsByVnum.TryGetValue(item.Vnum, out List<GameObject>? live))
        {
            live = [];
            _liveObjectsByVnum[item.Vnum] = live;
        }

        live.Add(item);
        CountUp(_objectCounts, item.Vnum);
    }

    /// <summary>
    /// Removes an object from the world list, which happens when a character logs out and
    /// its carried objects are discarded.
    /// </summary>
    /// <param name="item">Object to stop tracking.</param>
    /// <returns>Whether the object was tracked.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public bool RemoveGameObject(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!_gameObjects.Remove(item))
        {
            return false;
        }

        if (_liveObjectsByVnum.TryGetValue(item.Vnum, out List<GameObject>? live))
        {
            live.Remove(item);

            if (live.Count == 0)
            {
                _liveObjectsByVnum.Remove(item.Vnum);
            }
        }

        CountDown(_objectCounts, item.Vnum);
        return true;
    }

    /// <summary>
    /// Finds every character that follows <paramref name="leader"/>. ROT has no
    /// <c>follower</c> field, so the engine scans the character list.
    /// </summary>
    /// <param name="leader">Character to find followers for.</param>
    /// <returns>Followers in creation order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="leader"/> is null.</exception>
    public IEnumerable<Character> FollowersOf(Character leader)
    {
        ArgumentNullException.ThrowIfNull(leader);

        foreach (Character character in _characters)
        {
            if (ReferenceEquals(character.Leader, leader))
            {
                yield return character;
            }
        }
    }
}
