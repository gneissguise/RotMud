using System.Collections.Concurrent;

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
    private readonly Dictionary<int, MobileData> _mobilesByVnum = [];
    private readonly Dictionary<int, ObjectData> _objectsByVnum = [];
    private readonly List<Area> _areas = [];
    private readonly List<Room> _rooms = [];
    private readonly List<Character> _characters = [];
    private readonly List<GameObject> _gameObjects = [];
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

    /// <summary>Load problems that were tolerated, one line each.</summary>
    public IReadOnlyList<string> Diagnostics => _diagnostics;

    /// <summary>Records a tolerated load problem.</summary>
    /// <param name="message">One-line description.</param>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
    public void AddDiagnostic(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        _diagnostics.Add(message);
    }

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
    /// <returns>The number of actions that ran.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxActions"/> is negative.</exception>
    public int DrainActions(int maxActions = ActionDrainLimit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxActions);

        int drained = 0;
        while (drained < maxActions && _actions.TryDequeue(out Action? action))
        {
            action();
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
    }

    /// <summary>Removes a live character from the world list.</summary>
    /// <param name="character">Character to forget.</param>
    /// <returns>Whether the character was tracked.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public bool RemoveCharacter(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return _characters.Remove(character);
    }

    /// <summary>Adds a live object to the world list.</summary>
    /// <param name="item">Object to track.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void AddGameObject(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        _gameObjects.Add(item);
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
