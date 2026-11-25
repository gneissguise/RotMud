using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.TestKit;

/// <summary>Area and room prototypes for a test world.</summary>
public static class TestAreaBuilder
{
    /// <summary>Builds one room prototype.</summary>
    /// <param name="vnum">Room vnum.</param>
    /// <param name="name">Room title.</param>
    /// <param name="description">Room description.</param>
    /// <param name="sectorType">Sector type.</param>
    /// <param name="flags">Room flags.</param>
    /// <param name="healRate">Health and movement regeneration rate in ninetieths.</param>
    /// <param name="manaRate">Mana regeneration rate in ninetieths.</param>
    /// <returns>A room prototype.</returns>
    public static RoomData CreateRoomData(
        int vnum,
        string name = "The Test Room",
        string description = "A plain room.\n\r",
        int sectorType = Sectors.Inside,
        RoomFlags flags = RoomFlags.None,
        int healRate = 100,
        int manaRate = 100) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            Description = description,
            SectorType = sectorType,
            Flags = flags,
            HealRate = healRate,
            ManaRate = manaRate,
        };

    /// <summary>Builds the test area and its rooms.</summary>
    /// <param name="rooms">Room prototypes to register.</param>
    /// <returns>An unregistered area.</returns>
    public static Area CreateArea(params RoomData[] rooms) =>
        CreateArea("test.are", "Test", 3000, 3999, rooms);

    /// <summary>Builds an area that holds one room, one mobile, and one object per vnum.</summary>
    /// <param name="minVnum">Lowest vnum the area declares.</param>
    /// <param name="maxVnum">Highest vnum the area declares.</param>
    /// <returns>An unregistered area covering the range with every prototype kind.</returns>
    /// <remarks>
    /// The shape a world test needs to see all three registries and all three vnum indexes filled at
    /// once. The names are the same at every vnum on purpose: the cases that use it are about the
    /// indexes rather than about what a room is called.
    /// </remarks>
    public static Area CreateRange(int minVnum, int maxVnum)
    {
        Area area = CreateArea(
            $"test{minVnum}.are",
            $"Test {minVnum}",
            minVnum,
            maxVnum);

        for (int vnum = minVnum; vnum <= maxVnum; vnum++)
        {
            area.Rooms.Add(new RoomData { Vnum = vnum, Name = "A room", Description = "" });
            area.Mobiles.Add(new MobileData
            {
                Vnum = vnum,
                PlayerName = "mob",
                ShortDescription = "a mob",
                LongDescription = "A mob stands here.",
                Description = "",
            });
            area.Objects.Add(new ObjectData
            {
                Vnum = vnum,
                Name = "obj",
                ShortDescription = "an object",
                Description = "",
            });
        }

        return area;
    }

    /// <summary>Builds a named area and its rooms.</summary>
    /// <param name="fileName">Area file name.</param>
    /// <param name="name">Area name.</param>
    /// <param name="minVnum">Lowest vnum the area declares.</param>
    /// <param name="maxVnum">Highest vnum the area declares.</param>
    /// <param name="rooms">Room prototypes to register.</param>
    /// <returns>An unregistered area.</returns>
    public static Area CreateArea(
        string fileName,
        string name,
        int minVnum,
        int maxVnum,
        params RoomData[] rooms) =>
        new(new AreaHeader
        {
            FileName = fileName,
            Name = name,
            MinVnum = minVnum,
            MaxVnum = maxVnum,
        })
        {
            Rooms = [.. rooms],
        };
}
