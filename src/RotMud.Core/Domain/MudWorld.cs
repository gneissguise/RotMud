using System.Collections.Concurrent;
using RotMud.Core.Domain.Notes;

namespace RotMud.Core.Domain;

/// <summary>
/// The live world: vnum indexes, entity lists, and the cross-thread action
/// queue. This is the port's replacement for the <c>db.c</c> globals and the
/// three 1024-bucket hash tables of ROT 1.4.
/// </summary>
/// <remarks>
/// <para>
/// Only the pulse thread mutates the world. The single exception is
/// <see cref="EnqueueAction"/>, which is safe from any thread: network readers,
/// the REPL listener, and background loaders post delegates there and the pulse
/// step drains them before doing anything else.
/// </para>
/// <para>
/// Iteration order is insertion order, not hash order, so runs stay
/// reproducible. Duplicate vnums are recorded in <see cref="Diagnostics"/> and
/// the first definition wins, which keeps a malformed corpus from aborting the
/// boot the way <c>bug()</c> plus <c>exit()</c> does in C.
/// </para>
/// </remarks>
public sealed class MudWorld
{
    /// <summary>
    /// Maximum number of queued actions drained by a single
    /// <see cref="DrainActions"/> call. The remainder stays queued for the next
    /// pulse, so a runaway producer cannot freeze the tick.
    /// </summary>
    public const int ActionDrainLimit = 4096;

    private readonly ConcurrentQueue<Action> _actions = new();
    private readonly Dictionary<int, Room> _roomsByVnum = [];
    private readonly Dictionary<int, List<GameObject>> _liveObjectsByVnum = [];
    private readonly Dictionary<int, MobileData> _mobilesByVnum = [];
    private readonly Dictionary<int, ObjectData> _objectsByVnum = [];
    private readonly List<Area> _areas = [];
    private readonly List<Room> _rooms = [];
    private readonly List<Character> _characters = [];
    private readonly List<GameObject> _gameObjects = [];
    private readonly Dictionary<int, int> _mobileCounts = [];
    private readonly Dictionary<int, int> _objectCounts = [];
    private readonly Dictionary<int, ShopData> _shopsByKeeper = [];
    private readonly List<HelpData> _helps = [];
    private readonly List<SocialData> _socials = [];
    private readonly List<string> _diagnostics = [];
    private long _lastCharacterId;

    /// <summary>Areas in load order.</summary>
    public IReadOnlyList<Area> Areas => _areas;

    /// <summary>Rooms in load order.</summary>
    public IReadOnlyList<Room> Rooms => _rooms;

    /// <summary>Instanced characters in creation order.</summary>
    public IReadOnlyList<Character> Characters => _characters;

    /// <summary>Instanced objects in creation order.</summary>
    public IReadOnlyList<GameObject> GameObjects => _gameObjects;

    /// <summary>
    /// Finds a compiled MobProg by vnum, or null when no area was compiled or the program does
    /// not exist.
    /// </summary>
    /// <remarks>
    /// A delegate rather than a dictionary because the compiled programs live in
    /// <c>RotMud.Scripting</c>, which Core may not reference: the host installs its per-area
    /// program sets here and the command layer's triggers call one vnum at a time. The same
    /// delegate is what a runtime hands to <c>mob call</c>.
    /// </remarks>
    public Func<int, Action<ProgContext>?>? Programs { get; set; }

    /// <summary>How many mobile prototypes are loaded, the <c>top_mob_index</c> count.</summary>
    public int MobilePrototypeCount => _mobilesByVnum.Count;

    /// <summary>How many object prototypes are loaded, the <c>top_obj_index</c> count.</summary>
    public int ObjectPrototypeCount => _objectsByVnum.Count;

    /// <summary>How many shopkeepers are loaded, the <c>top_shop</c> count.</summary>
    public int ShopCount => _shopsByKeeper.Count;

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

    /// <summary>Load problems that were tolerated, one line each.</summary>
    public IReadOnlyList<string> Diagnostics => _diagnostics;

    /// <summary>
    /// Outdoor light phase, matching <c>weather_info.sunlight</c>. The clock phase writes it,
    /// and darkness, area resets, and the login greeting read it.
    /// </summary>
    public Sunlight Sunlight
    {
        get => Weather.Sunlight;
        set => Weather.Sunlight = value;
    }

    /// <summary>The game clock, the <c>time_info</c> the tick advances one hour at a time.</summary>
    public WorldTime Time { get; } = new();

    /// <summary>Pressure, sky, and sun phase, the <c>weather_info</c> the tick walks.</summary>
    public Weather Weather { get; } = new();

    /// <summary>
    /// The mayor's walking state, the <c>spec_mayor</c> file-scope statics.
    /// </summary>
    /// <remarks>
    /// The C keeps the route, the position on it, and the moving flag in <c>static</c>
    /// variables, so every mayor in the world shares one walk. The port keeps that sharing on
    /// the world rather than in a static field, so a test gets a fresh mayor with a fresh
    /// world and two servers in one process cannot tread on each other.
    /// </remarks>
    public MayorRoute Mayor { get; } = new();

    /// <summary>
    /// The loaded song list, the <c>song_table</c> global <c>load_songs</c> fills and <c>play</c>
    /// reads.
    /// </summary>
    /// <remarks>
    /// Settable because the songs are loaded during boot, after the world exists. A world that
    /// never loads a song file keeps the empty book, and <c>play</c> then reports that nothing
    /// is available, which is what the source does with an unreadable <c>music.txt</c>.
    /// </remarks>
    public SongBook Songs { get; set; } = SongBook.Empty;

    /// <summary>
    /// The loud channel's song queue, the <c>channel_songs</c> global.
    /// </summary>
    /// <remarks>
    /// One per world rather than one per process, so a test gets a fresh channel with a fresh
    /// world and the queue cannot leak between worlds in one process.
    /// </remarks>
    public SongChannel Channel { get; } = new();

    /// <summary>
    /// Clock the display commands read for their wall-clock lines, such as the system time
    /// <c>time</c> reports, and the one the player clock takes its stamps from.
    /// </summary>
    /// <remarks>
    /// The game's own clock is <see cref="WorldTime"/> and does not read this: a real minute is a
    /// game hour whatever the host says. Nothing else in the simulation may read it.
    /// </remarks>
    public TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>
    /// The clock as Unix epoch seconds, the port's stand-in for the source's
    /// <c>current_time</c> global.
    /// </summary>
    /// <remarks>
    /// Every reader of played time and board stamps wants seconds since the epoch, and
    /// <c>GET_AGE</c>, <c>advance_level</c>, and <c>fwrite_char</c> all take them from
    /// <c>current_time</c> the same way.
    /// </remarks>
    public long NowSeconds => Clock.GetUtcNow().ToUnixTimeSeconds();

    /// <summary>
    /// When the server started, the <c>str_boot_time</c> that <c>time</c> reports. The default
    /// is the Unix epoch, which is what a test world without a server reports.
    /// </summary>
    public DateTimeOffset BootTime { get; set; } = DateTimeOffset.UnixEpoch;

    /// <summary>
    /// Whether an <c>act</c> line may start a MobProg, the <c>MOBtrigger</c> global from
    /// <c>mob_cmds.c</c>.
    /// </summary>
    /// <remarks>
    /// <c>do_mpasound</c> clears it around its six echoes so an echo cannot fire the neighbouring
    /// room's <c>act</c> trigger. It lives on the world rather than in a process static so two
    /// worlds in one process do not share it; on the pulse thread the two behave the same way.
    /// </remarks>
    public bool MobTriggerEnabled { get; set; } = true;

    /// <summary>
    /// Whether a global quest is running, the <c>global_quest</c> flag the <c>quest</c> command
    /// sets and clears.
    /// </summary>
    public bool GlobalQuest { get; set; }

    /// <summary>
    /// Highest simultaneous player count seen since startup, the
    /// <c>max_on</c> figure the <c>who</c> list reports.
    /// </summary>
    /// <remarks>
    /// ROT resets this when the host clock passes noon, which <c>do_who</c> reads with
    /// <c>localtime</c> rather than from <c>time_info</c>. The port keeps the peak until a
    /// restart instead of reading the wall clock for it.
    /// </remarks>
    public int PeakPlayers { get; set; }

    /// <summary>
    /// Whether the host clock was last seen in the afternoon, the <c>is_pm</c> static from
    /// <c>act_info.c</c>.
    /// </summary>
    /// <remarks>
    /// <c>count</c> sets it every time it runs and reads it to find the one moment the clock
    /// crosses noon, which is when the peak counter rolls over. ROT keeps it in a file static; the
    /// port keeps it on the world so a test can put it in either state.
    /// </remarks>
    public bool IsPm { get; set; }

    /// <summary>
    /// The room the drifting chain currently hangs over, the <c>chain</c> global from <c>db.c</c>.
    /// </summary>
    /// <remarks>
    /// <c>randomize_entrances</c> moves it every tick and <c>do_look</c> reads it to describe the
    /// chain in the room the player is standing in. It starts at the chain's own vnum, which is
    /// what a world that never ran the routine reports.
    /// </remarks>
    public int ChainRoom { get; set; } = 3120;

    /// <summary>
    /// The six note boards, matching the source's six note list globals.
    /// </summary>
    public NoteBook Boards { get; } = new();

    /// <summary>
    /// The immortal roster the <c>wizlist</c> banner prints, the <c>wiz_list</c> global.
    /// </summary>
    public WizList Wizards { get; } = new();

    /// <summary>
    /// Whether every command is written to the server log, the <c>fLogAll</c> switch that
    /// <c>log all</c> toggles.
    /// </summary>
    /// <remarks>
    /// The interpreter reads it for every line, which is why it lives on the world rather than
    /// on a staff character: it is one global in the source too.
    /// </remarks>
    public bool LogAllCommands { get; set; }

    /// <summary>Records a tolerated load problem.</summary>
    /// <param name="message">One-line description.</param>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
    public void AddDiagnostic(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        _diagnostics.Add(message);
    }

    /// <summary>
    /// Host sink for a tolerated runtime fault, wired to the server log by the host.
    /// </summary>
    /// <remarks>
    /// A queued action, a pulse handler, or a compiled MobProg runs code that a player or a
    /// builder can influence. The C source would take the process down with it; the port keeps
    /// the world running and reports instead, which needs somewhere to report to. The property is
    /// null in a unit test, where the outcome is asserted directly.
    /// </remarks>
    public Action<string, Exception?>? ErrorReporter { get; set; }

    /// <summary>Reports a fault that was contained rather than thrown.</summary>
    /// <param name="message">What failed.</param>
    /// <param name="error">The exception, or null when there is none.</param>
    /// <remarks>
    /// Silently swallowed when no host wired <see cref="ErrorReporter"/>, which keeps a test
    /// world free of an unbounded diagnostic list.
    /// </remarks>
    public void ReportError(string message, Exception? error = null) => ErrorReporter?.Invoke(message, error);

    /// <summary>Number of queued actions not yet drained.</summary>
    public int PendingActionCount => _actions.Count;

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

    /// <summary>Queues a delegate for the next pulse. Safe to call from any thread.</summary>
    /// <param name="action">Work to run inside the pulse step.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    public void EnqueueAction(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        _actions.Enqueue(action);
    }

    /// <summary>Runs queued actions in order, up to <paramref name="maxActions"/>.</summary>
    /// <param name="maxActions">Upper bound for this pulse. Defaults to <see cref="ActionDrainLimit"/>.</param>
    /// <param name="onError">
    /// Sink for an action that throws, or null to swallow. A faulting action must not stop the rest
    /// of the queue: teardown, login continuations, and archive replies all share it.
    /// </param>
    /// <returns>The number of actions that ran.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxActions"/> is negative.</exception>
    public int DrainActions(int maxActions = ActionDrainLimit, Action<string, Exception?>? onError = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxActions);

        int drained = 0;
        while (drained < maxActions && _actions.TryDequeue(out Action? action))
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                onError?.Invoke("A queued action failed.", exception);
            }

            drained++;
        }

        return drained;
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

        _gameObjects.Add(item);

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
