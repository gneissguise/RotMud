using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Core.Resets;

/// <summary>
/// The <c>reset_area</c> and <c>reset_room</c> ports from <c>db.c:1637-1980</c>: the
/// routines that populate the world from the <c>#RESETS</c> section.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The letters are handled in the source's order with its <c>last</c> bookkeeping: an
/// <c>M</c> or <c>O</c> sets <c>last</c>, and <c>G</c>, <c>E</c>, and <c>P</c> only fire when
/// the command before them succeeded, which is how "give this to the mobile I just spawned"
/// is expressed. The limits read live instance counts from
/// <see cref="MudWorld.CountMobiles"/> and <see cref="MudWorld.CountObjects"/>.
/// </para>
/// <para>
/// A shopkeeper's <c>G</c> and <c>E</c> resets stock rather than carry: the object spawns at
/// level zero with <c>ITEM_INVENTORY</c> set, and the instance limit does not apply, so a keeper
/// always has something to sell. The source's old-format level ladder cannot fire on a port that
/// converts every prototype at load, which is why the level is the plain zero it reduces to.
/// MobProgs and specials still do not run on a reset.
/// </para>
/// </remarks>
public static class AreaReset
{
    /// <summary>Level cap for a reset-spawned object, <c>LEVEL_HERO - 1</c>.</summary>
    private const int ObjectLevelCap = Levels.Hero - 1;

    /// <summary>Resets every room of an area, the <c>reset_area</c> loop.</summary>
    /// <param name="world">World holding the prototypes and the instance lists.</param>
    /// <param name="area">Area to repopulate.</param>
    /// <param name="random">Gameplay generator, seeded in tests.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void ResetArea(MudWorld world, Area area, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(random);

        // The area's own room list, not its declared vnum range: the range walk costs one
        // iteration per declared number, which a corrupt header can put in the billions.
        foreach (RoomData prototype in area.Rooms)
        {
            if (world.TryGetRoom(prototype.Vnum, out Room room))
            {
                ResetRoom(world, room, random);
            }
        }
    }

    /// <summary>Resets one room, the <c>reset_room</c> port.</summary>
    /// <param name="world">World holding the prototypes and the instance lists.</param>
    /// <param name="room">Room to repopulate.</param>
    /// <param name="random">Gameplay generator, seeded in tests.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void ResetRoom(MudWorld world, Room room, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(random);

        ResetExits(room);

        Character? lastMob = null;
        GameObject? lastObject = null;
        int level = 0;
        bool last = false;

        foreach (ResetData reset in room.Prototype.Resets)
        {
            switch (reset.Command)
            {
                case 'M':
                    last = ResetMobile(world, room, reset, random, ref lastMob, ref level);
                    break;

                case 'O':
                    last = ResetObject(world, room, reset, random, level, ref lastObject);
                    break;

                case 'P':
                    last = ResetObjectInside(world, room, reset, random, last, ref lastObject);
                    break;

                case 'G':
                case 'E':
                    last = ResetObjectOnMobile(world, reset, random, last, lastMob, level);
                    break;

                case 'D':
                    // Door states are applied when the area loads, and ResetExits has
                    // already restored them.
                    break;

                case 'R':
                    ShuffleExits(world, reset, random);
                    break;

                default:
                    last = false;
                    break;
            }
        }
    }

    /// <summary>
    /// Restores every exit's flags to its prototype state, the
    /// <c>pExit-&gt;exit_info = pExit-&gt;rs_flags</c> step, including the far side.
    /// </summary>
    /// <param name="room">Room whose exits are restored.</param>
    private static void ResetExits(Room room)
    {
        for (int direction = 0; direction < room.Exits.Length; direction++)
        {
            if (room.Exits[direction] is not Exit exit)
            {
                continue;
            }

            exit.Flags = exit.Prototype.ExitInfo;

            Room? destination = exit.ToRoom;

            if (destination is null)
            {
                continue;
            }

            int reverse = Directions.Reverse(direction);

            if ((uint)reverse < (uint)destination.Exits.Length
                && destination.Exits[reverse] is Exit back)
            {
                back.Flags = back.Prototype.ExitInfo;
            }
        }
    }

    private static bool ResetMobile(
        MudWorld world,
        Room room,
        ResetData reset,
        Random random,
        ref Character? lastMob,
        ref int level)
    {
        if (world.GetMobilePrototype(reset.Arg1) is not MobileData prototype)
        {
            return false;
        }

        if (!world.TryGetRoom(reset.Arg3, out Room target))
        {
            return false;
        }

        if (world.CountMobiles(prototype.Vnum) >= reset.Arg2)
        {
            return false;
        }

        int present = 0;

        for (Character? occupant = target.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            if (ReferenceEquals(occupant.Prototype, prototype))
            {
                present++;

                if (present >= reset.Arg4)
                {
                    return false;
                }
            }
        }

        Character mobile = Character.FromPrototype(prototype, world.NewCharacterId(), random);

        if (RoomIsDark(target, world))
        {
            mobile.AffectedBy |= AffectedBy.Infrared;
        }

        if (PetShopBefore(target, world))
        {
            mobile.Act |= ActFlags.Pet;
        }

        world.AddCharacter(mobile);
        target.AddCharacter(mobile);

        lastMob = mobile;
        level = Math.Clamp(mobile.Level - 2, 0, Levels.Hero - 1);
        return true;
    }

    private static bool ResetObject(
        MudWorld world,
        Room room,
        ResetData reset,
        Random random,
        int level,
        ref GameObject? lastObject)
    {
        if (world.GetObjectPrototype(reset.Arg1) is not ObjectData prototype)
        {
            return false;
        }

        if (!world.TryGetRoom(reset.Arg3, out Room target))
        {
            return false;
        }

        if (room.Area?.PlayerCount > 0 || CountObjectsIn(prototype.Vnum, target.Contents) > 0)
        {
            return false;
        }

        GameObject item = Spawn(world, prototype, Math.Min(Roll.Fuzzy(random, level), ObjectLevelCap));

        // reset_room zeroes a spawned object's cost, so it is worth nothing until a shop
        // prices it and the scavenger does not chase it.
        item.Cost = 0;
        target.AddObject(item);

        lastObject = item;
        return true;
    }

    private static bool ResetObjectInside(
        MudWorld world,
        Room room,
        ResetData reset,
        Random random,
        bool last,
        ref GameObject? lastObject)
    {
        // The source freezes a container refill while players stand in the area, exactly as the
        // 'O' branch does (db.c:1783 against :1750), and it tests that first of all.
        if (room.Area?.PlayerCount > 0)
        {
            return false;
        }

        if (world.GetObjectPrototype(reset.Arg1) is not ObjectData prototype
            || world.GetObjectPrototype(reset.Arg3) is not ObjectData containerPrototype)
        {
            return false;
        }

        int limit = reset.Arg2 switch
        {
            > 50 => 6,
            -1 => 999,
            _ => reset.Arg2,
        };

        // get_obj_type searches every live object, not just the one this reset made, so a
        // container placed by an earlier reset is still a valid target.
        GameObject? container = FindObjectOfType(world, containerPrototype.Vnum);

        if (container is null || (container.InRoom is null && !last))
        {
            return false;
        }

        if (world.CountObjects(prototype.Vnum) >= limit)
        {
            return false;
        }

        int present = CountObjectsIn(prototype.Vnum, container.Contains);

        if (present > reset.Arg4)
        {
            return false;
        }

        while (present < reset.Arg4)
        {
            GameObject item = Spawn(world, prototype, Roll.Fuzzy(random, container.Level));
            container.AddContent(item);
            present++;

            if (world.CountObjects(prototype.Vnum) >= limit)
            {
                break;
            }
        }

        // The source restores the container's lock state after filling it.
        if (container.Value.Length > 1 && containerPrototype.Value.Length > 1)
        {
            container.Value[1] = containerPrototype.Value[1];
        }

        lastObject = container;
        return true;
    }

    private static bool ResetObjectOnMobile(
        MudWorld world,
        ResetData reset,
        Random random,
        bool last,
        Character? lastMob,
        int level)
    {
        if (world.GetObjectPrototype(reset.Arg1) is not ObjectData prototype)
        {
            return false;
        }

        if (!last || lastMob is null)
        {
            return false;
        }

        // A shopkeeper stocks rather than scavenges: the source gives a keeper's reset stock
        // level zero and the ITEM_INVENTORY flag, which is what the corpse code destroys instead
        // of burying, and skips the instance limit so a keeper always has something to sell.
        if (lastMob.Prototype is MobileData keeper && world.GetShop(keeper.Vnum) is not null)
        {
            GameObject stock = Spawn(world, prototype, 0);

            stock.ExtraFlags |= ExtraFlags.Inventory;
            lastMob.AddCarried(stock);

            if (reset.Command == 'E')
            {
                lastMob.Wear(stock, reset.Arg3);
            }

            return true;
        }

        int limit = reset.Arg2 switch
        {
            > 50 => 6,
            -1 or 0 => 999,
            _ => reset.Arg2,
        };

        if (world.CountObjects(prototype.Vnum) >= limit && Roll.Range(random, 0, 4) != 0)
        {
            return false;
        }

        GameObject item = Spawn(world, prototype, Math.Min(Roll.Fuzzy(random, level), ObjectLevelCap));
        lastMob.AddCarried(item);

        if (reset.Command == 'E')
        {
            lastMob.Wear(item, reset.Arg3);
        }

        return true;
    }

    private static void ShuffleExits(MudWorld world, ResetData reset, Random random)
    {
        if (!world.TryGetRoom(reset.Arg1, out Room room))
        {
            return;
        }

        int count = Math.Min(reset.Arg2, room.Exits.Length);

        for (int index = 0; index < count - 1; index++)
        {
            int swap = Roll.Range(random, index, count - 1);
            (room.Exits[index], room.Exits[swap]) = (room.Exits[swap], room.Exits[index]);
        }
    }

    private static GameObject Spawn(MudWorld world, ObjectData prototype, int level)
    {
        GameObject item = GameObject.FromPrototype(prototype);
        item.Level = level;
        world.AddGameObject(item);
        return item;
    }

    private static GameObject? FindObjectOfType(MudWorld world, int vnum)
    {
        foreach (GameObject item in world.GameObjects)
        {
            if (item.Vnum == vnum)
            {
                return item;
            }
        }

        return null;
    }

    private static int CountObjectsIn(int vnum, GameObject? list)
    {
        int count = 0;

        for (GameObject? item = list; item is not null; item = item.NextContent)
        {
            if (item.Vnum == vnum)
            {
                count++;
            }
        }

        return count;
    }

    private static bool PetShopBefore(Room room, MudWorld world) =>
        world.TryGetRoom(room.Vnum - 1, out Room previous)
        && (previous.Flags & RoomFlags.PetShop) != 0;

    /// <summary>
    /// The <c>room_is_dark</c> port: a lit room is never dark, a flagged dark room always
    /// is, and an indoor or city sector is never dark.
    /// </summary>
    /// <param name="room">Room to test.</param>
    /// <param name="world">World supplying the outdoor light phase.</param>
    /// <returns>Whether the room is dark.</returns>
    private static bool RoomIsDark(Room room, MudWorld world)
    {
        if (room.Light > 0)
        {
            return false;
        }

        if ((room.Flags & RoomFlags.Dark) != 0)
        {
            return true;
        }

        if (room.Prototype.SectorType is Sectors.Inside or Sectors.City)
        {
            return false;
        }

        return world.Sunlight is Sunlight.Dusk or Sunlight.Dark;
    }
}
