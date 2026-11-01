// Ported from RoT 1.4 (ROT1_4Src/src/db.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.World;

/// <summary>
/// The <c>randomize_entrances</c> port from <c>db.c:4073</c>: the moveable gates that fake a
/// door, and the drifting chain in <c>redferne.are</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A gate is an <c>ITEM_EXIT</c> object whose keywords name the direction it stands for and
/// whose <c>value[0]</c> is the room it leads to. <c>do_look</c> already reads one as a missing
/// exit and <c>enter</c> already reads one as a portal, so a gate is how a builder joins two
/// rooms that no area file connects.
/// </para>
/// <para>
/// The routine has two branches and three callers. The boot pass runs both and seeds the chain
/// counter; the tick runs the chain branch alone, and gives up half the time; <c>randclan</c>
/// asks for the clan branch alone. The clan branch cannot fire in the shipped table, because all
/// fifteen rows of <c>clan_table</c> have the altar as their entrance, but it is written because
/// a builder can move one.
/// </para>
/// <para>
/// Two of the source's loops are unbounded: it keeps drawing a random room until one passes the
/// flag filter, and keeps drawing a door until it finds a neighbour worth drifting to. The port
/// bounds both, the way <c>RandomRooms.Draw</c> bounds <c>get_random_room</c>, and gives up
/// rather than spinning when the data cannot satisfy the filter.
/// </para>
/// </remarks>
public static class Entrances
{
    /// <summary><c>OBJ_VNUM_EXIT</c>: the prototype a direction gate is copied from.</summary>
    public const int GateVnum = 52;

    /// <summary><c>OBJ_VNUM_CHAIN</c>: the prototype the drifting chain is copied from.</summary>
    public const int ChainVnum = 53;

    /// <summary><c>ROOM_VNUM_CHAIN</c>: the room the chain hangs over, which is also a code word.</summary>
    public const int ChainRoomVnum = 7914;

    /// <summary><c>ROOM_VNUM_CLANS</c>: the code word that asks for the clan branch alone.</summary>
    public const int ClansCode = 20000;

    /// <summary>The chain's bottom, the room a chain with nowhere to go falls back to.</summary>
    public const int ChainStartVnum = 3120;

    /// <summary>How many random rooms the clan branch tries before giving up.</summary>
    private const int RoomAttempts = 4000;

    /// <summary>How many random doors either branch tries before giving up.</summary>
    private const int DoorAttempts = 64;

    /// <summary>
    /// Runs <c>randomize_entrances</c>.
    /// </summary>
    /// <param name="world">World to place the gates in.</param>
    /// <param name="code">
    /// <c>0</c> for the boot pass, <see cref="ChainRoomVnum"/> for the tick, or
    /// <see cref="ClansCode"/> for <c>randclan</c>.
    /// </param>
    /// <param name="random">Gameplay generator.</param>
    /// <param name="sink">
    /// Output path for the two lines the chain drifts out with. A boot pass runs before anybody
    /// is connected, so it may pass <see langword="null"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="world"/> or <paramref name="random"/> is null.
    /// </exception>
    public static void Randomize(MudWorld world, int code, Random random, ICommandSink? sink = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(random);

        if (code == 0)
        {
            world.ChainRoom = ChainStartVnum;
        }

        if (code is 0 or ClansCode)
        {
            RandomizeClans(world, random);

            if (code != 0)
            {
                return;
            }
        }

        if (code is 0 or ChainRoomVnum)
        {
            RandomizeChain(world, code, random, sink);
        }
    }

    /// <summary>
    /// Rebuilds the gate pair for every clan hall, the clan half of <c>randomize_entrances</c>.
    /// </summary>
    /// <param name="world">World to work in.</param>
    /// <param name="random">Gameplay generator.</param>
    private static void RandomizeClans(MudWorld world, Random random)
    {
        Span<int> entrances = stackalloc int[ClanTable.Count];

        for (int clan = 0; clan < ClanTable.Count; clan++)
        {
            entrances[clan] = ClanTable.At(clan).Entrance;
        }

        RandomizeClans(world, entrances, random);
    }

    /// <summary>
    /// Rebuilds the gate pair for one hall per entry in <paramref name="entrances"/>.
    /// </summary>
    /// <param name="world">World to work in.</param>
    /// <param name="entrances">Hall room vnums; the altar is skipped.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <remarks>
    /// Public so a test, and an OLC editor that lets a builder move a hall, can name the halls
    /// itself: the shipped <c>clan_table</c> points all fifteen rows at the altar, so the branch
    /// that <c>randclan</c> reaches can never do anything.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void RandomizeClans(MudWorld world, ReadOnlySpan<int> entrances, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(random);

        foreach (int entrance in entrances)
        {
            if (entrance == RoomVnums.Altar || world.GetRoom(entrance) is not Room hall)
            {
                continue;
            }

            for (int door = 0; door < 6; door++)
            {
                if (FindGate(hall, Directions.Name(door)) is not GameObject gate)
                {
                    continue;
                }

                if (world.GetRoom(gate.Value[0]) is Room far)
                {
                    Destroy(world, FindGate(far, Directions.Name(PairedDoor(door))));
                }

                Destroy(world, gate);
            }

            BuildClanGate(world, hall, random);
        }
    }

    /// <summary>
    /// Puts one fresh gate pair on a clan hall, the second half of the clan branch.
    /// </summary>
    /// <param name="world">World to work in.</param>
    /// <param name="hall">Clan hall to hang the gates on.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <remarks>
    /// The far side has to keep both its own direction and its evil-aligned twin clear, because
    /// <c>move_char</c> prefers the second slot underground, and a gate in one without the other
    /// would leave half the traffic walking into nothing.
    /// </remarks>
    private static void BuildClanGate(MudWorld world, Room hall, Random random)
    {
        for (int attempt = 0; attempt < DoorAttempts; attempt++)
        {
            int door = Roll.Range(random, 0, 5);

            if (hall.Exits[door] is not null)
            {
                continue;
            }

            int partner = PairedDoor(door);

            if (RandomLanding(world, partner, random) is not Room far)
            {
                continue;
            }

            PlaceGate(world, hall, door, far.Vnum);
            PlaceGate(world, far, partner, hall.Vnum);
            return;
        }
    }

    /// <summary>
    /// Draws a room a clan gate may lead into, applying the source's ten flag refusals.
    /// </summary>
    /// <param name="world">World to search.</param>
    /// <param name="partner">Door the far side has to keep clear.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <returns>The room, or <see langword="null"/> when nothing passes the filter.</returns>
    /// <remarks>
    /// The source draws a vnum across the whole number space and rejects the gaps. The port draws
    /// a loaded room instead, which lands on the same distribution over rooms that exist and
    /// cannot spin over the gaps.
    /// </remarks>
    private static Room? RandomLanding(MudWorld world, int partner, Random random)
    {
        if (world.Rooms.Count == 0)
        {
            return null;
        }

        for (int attempt = 0; attempt < RoomAttempts; attempt++)
        {
            Room room = world.Rooms[Roll.Range(random, 0, world.Rooms.Count - 1)];

            if (MayHostClanGate(room)
                && room.Exits[partner] is null
                && room.Exits[partner + 6] is null)
            {
                return room;
            }
        }

        return null;
    }

    /// <summary>Whether a room is plain enough for a clan gate to land in.</summary>
    /// <param name="room">Room to test.</param>
    /// <returns>Whether none of the source's ten refused flags is set.</returns>
    private static bool MayHostClanGate(Room room) =>
        (room.Flags & (RoomFlags.Private
            | RoomFlags.Safe
            | RoomFlags.Solitary
            | RoomFlags.ImpOnly
            | RoomFlags.GodsOnly
            | RoomFlags.HeroesOnly
            | RoomFlags.NewbiesOnly
            | RoomFlags.Law
            | RoomFlags.Nowhere
            | RoomFlags.Locked)) == 0
        && room.Vnum != ChainRoomVnum;

    /// <summary>
    /// Moves the chain, the branch the tick runs and the one a player can feel.
    /// </summary>
    /// <param name="world">World to work in.</param>
    /// <param name="code">The code the caller passed, which decides the half roll.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <param name="sink">Output path for the two drift lines.</param>
    private static void RandomizeChain(MudWorld world, int code, Random random, ICommandSink? sink)
    {
        if (code == ChainRoomVnum && Roll.Range(random, 0, 1000) < 500)
        {
            return;
        }

        if (world.GetRoom(ChainRoomVnum) is not Room anchor)
        {
            return;
        }

        int from = ChainStartVnum;

        if (FindGate(anchor, Directions.Name(Directions.Down)) is GameObject down)
        {
            from = down.Value[0];

            if (world.GetRoom(from) is Room old)
            {
                Destroy(world, FindGate(old, "chain"));
            }

            Destroy(world, down);
        }
        else
        {
            world.ChainRoom = ChainStartVnum;
        }

        if (world.GetRoom(from) is not Room here
            || !TryDrawChainLanding(here, random, out int door, out int landing))
        {
            return;
        }

        Announce(sink, here, "The chain drifts off to the ", door);
        Announce(sink, world.GetRoom(landing), "A chain drifts in from the ", PairedDoor(door));

        world.ChainRoom = landing;
        PlaceGate(world, anchor, Directions.Down, landing);

        if (world.GetRoom(landing) is Room arrival)
        {
            PlaceChain(world, arrival);
        }
    }

    /// <summary>
    /// Draws a door out of the chain's current room that leads somewhere the chain may drift to.
    /// </summary>
    /// <param name="room">Room the chain currently hangs in.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <param name="door">Door the draw settled on.</param>
    /// <param name="landing">Destination vnum behind that door.</param>
    /// <returns>Whether a qualifying door was found.</returns>
    private static bool TryDrawChainLanding(Room room, Random random, out int door, out int landing)
    {
        for (int attempt = 0; attempt < DoorAttempts; attempt++)
        {
            door = Roll.Range(random, 0, 3);

            if (room.Exits[door]?.ToRoom is Room ahead && MayHangChain(ahead.Vnum))
            {
                landing = ahead.Vnum;
                return true;
            }
        }

        door = 0;
        landing = 0;
        return false;
    }

    /// <summary>Whether the chain may drift into a room, the source's vnum whitelist.</summary>
    /// <param name="vnum">Room vnum.</param>
    /// <returns>Whether the vnum is one of the castle's.</returns>
    private static bool MayHangChain(int vnum) =>
        (vnum is >= 3100 and <= 3141 && vnum is not (3106 or 3110 or 3114 or 3137 or 3138))
        || vnum is >= 3270 and <= 3273
        || vnum is 3144 or 3255;

    /// <summary>Writes a drift line to every occupant of a room, the source's raw send loop.</summary>
    /// <param name="sink">Output path, or <see langword="null"/> at boot.</param>
    /// <param name="room">Room to speak to.</param>
    /// <param name="lead">Text before the direction word.</param>
    /// <param name="door">Door the direction comes from.</param>
    private static void Announce(ICommandSink? sink, Room? room, string lead, int door)
    {
        if (sink is null || room is null)
        {
            return;
        }

        string line = lead + Directions.Name(door) + ".\n\r";

        for (Character? occupant = room.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            sink.SendLine(occupant, line);
        }
    }

    /// <summary>
    /// Places an <c>ITEM_EXIT</c> gate for one direction, the source's <c>create_object</c> dance.
    /// </summary>
    /// <param name="world">World to register the instance in.</param>
    /// <param name="room">Room the gate stands in.</param>
    /// <param name="door">Direction the gate answers to.</param>
    /// <param name="destination">Room vnum it leads to.</param>
    private static void PlaceGate(MudWorld world, Room room, int door, int destination)
    {
        if (world.GetObjectPrototype(GateVnum) is not ObjectData prototype)
        {
            return;
        }

        string direction = Directions.Name(door);
        GameObject gate = new(prototype)
        {
            Keywords = "exit " + direction,
            ShortDescription = direction,
        };

        gate.Value[0] = destination;
        world.AddGameObject(gate);
        gate.MoveToRoom(room);
    }

    /// <summary>Places the chain itself, which <c>do_look</c> and <c>enter chain</c> both read.</summary>
    /// <param name="world">World to register the instance in.</param>
    /// <param name="room">Room the chain hangs in.</param>
    private static void PlaceChain(MudWorld world, Room room)
    {
        if (world.GetObjectPrototype(ChainVnum) is not ObjectData prototype)
        {
            return;
        }

        GameObject chain = new(prototype);

        world.AddGameObject(chain);
        chain.MoveToRoom(room);
    }

    /// <summary>Finds a gate by keyword in a room, the <c>get_obj_exit</c> port.</summary>
    /// <param name="room">Room to search.</param>
    /// <param name="keyword">Keyword to match.</param>
    /// <returns>The first gate that answers to the keyword, or <see langword="null"/>.</returns>
    private static GameObject? FindGate(Room room, string keyword)
    {
        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            if (item.Prototype.ItemType == ItemTypes.Exit && KeywordMatch(keyword, item.Keywords))
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>Removes one object from the world, the <c>extract_obj</c> half the routine needs.</summary>
    /// <param name="world">World to unregister from.</param>
    /// <param name="item">Object to destroy, or <see langword="null"/> for nothing.</param>
    private static void Destroy(MudWorld world, GameObject? item)
    {
        if (item is null)
        {
            return;
        }

        item.Detach();
        world.RemoveGameObject(item);
    }

    /// <summary>
    /// The source's door pairing: north with south, east with west, up with down.
    /// </summary>
    /// <param name="door">Door from 0 to 5.</param>
    /// <returns>The door that faces back.</returns>
    private static int PairedDoor(int door) => door switch
    {
        5 => 4,
        4 => 5,
        < 2 => door + 2,
        _ => door - 2,
    };

    /// <summary>
    /// <c>is_name</c>, kept local because the world layer owns no keyword resolver.
    /// </summary>
    /// <param name="query">Word to look for.</param>
    /// <param name="keywords">Space delimited keyword list.</param>
    /// <returns>Whether any keyword starts with the word.</returns>
    private static bool KeywordMatch(string query, string keywords)
    {
        ReadOnlySpan<char> rest = keywords;

        while (true)
        {
            int space = rest.IndexOf(' ');
            ReadOnlySpan<char> word = space < 0 ? rest : rest[..space];

            if (!word.IsEmpty && word.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (space < 0)
            {
                return false;
            }

            rest = rest[(space + 1)..];
        }
    }
}
