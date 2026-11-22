using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.TestKit;

/// <summary>A world with rooms, ready for command tests.</summary>
public static class TestWorldBuilder
{
    /// <summary>Builds a world from room prototypes.</summary>
    /// <param name="rooms">Room prototypes to register.</param>
    /// <returns>A world whose rooms are wrapped and indexed.</returns>
    public static MudWorld CreateWorld(params RoomData[] rooms)
    {
        MudWorld world = new();
        world.AddArea(TestAreaBuilder.CreateArea(rooms));
        return world;
    }

    /// <summary>Wires an exit between two runtime rooms.</summary>
    /// <param name="from">Source room.</param>
    /// <param name="direction">Direction index.</param>
    /// <param name="to">Destination room.</param>
    /// <param name="keywords">Door keywords.</param>
    /// <param name="flags">Door state.</param>
    /// <param name="key">Key vnum, or zero for a door with no lock.</param>
    public static void Link(
        Room from,
        int direction,
        Room to,
        string keywords = "door",
        ExitFlags flags = ExitFlags.None,
        int key = 0)
    {
        from.Exits[direction] = new Exit(new DoorData
        {
            Direction = direction,
            Keywords = keywords,
            Description = "",
            ExitInfo = flags,
            Key = key,
        })
        {
            ToRoom = to,
        };
    }
}
