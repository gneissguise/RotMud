using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.TestKit;

/// <summary>Small world builders for command tests, kept as a facade over <c>RotMud.TestKit</c>.</summary>
public static class CommandFixtures
{
    /// <summary>Runs a line through a fresh interpreter and returns the recorded output.</summary>
    /// <param name="world">World to run in.</param>
    /// <param name="character">Acting character.</param>
    /// <param name="line">Command line.</param>
    /// <param name="generator">
    /// Gameplay generator, or null for the world's own, <see cref="MudWorld.Generator"/>. A case
    /// that leaves it out can still be deterministic by seeding the world first.
    /// </param>
    /// <returns>Recorded output text.</returns>
    public static string Run(MudWorld world, Character character, string line, Random? generator = null) =>
        TestCommandRunner.Run(world, character, line, generator);

    /// <summary>Builds a world from room prototypes.</summary>
    /// <param name="rooms">Room prototypes to register.</param>
    /// <returns>A world whose rooms are wrapped and indexed.</returns>
    public static MudWorld CreateWorld(params RoomData[] rooms) => TestWorldBuilder.CreateWorld(rooms);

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
        TestAreaBuilder.CreateRoomData(vnum, name, description, sectorType, flags, healRate, manaRate);

    /// <summary>Places a player character in a room.</summary>
    /// <param name="world">World to register the character in.</param>
    /// <param name="name">Character name.</param>
    /// <param name="room">Starting room.</param>
    /// <param name="level">Character level.</param>
    /// <returns>The placed character.</returns>
    public static Character CreatePlayer(MudWorld world, string name, Room room, int level = 1) =>
        TestCharacterBuilder.CreatePlayer(world, name, room, level);

    /// <summary>Instances a mobile character in a room.</summary>
    /// <param name="world">World to register the character in.</param>
    /// <param name="name">Keyword list.</param>
    /// <param name="shortDescription">Short description shown in room lists.</param>
    /// <param name="room">Starting room.</param>
    /// <returns>The placed mobile.</returns>
    public static Character CreateMobile(MudWorld world, string name, string shortDescription, Room room) =>
        TestCharacterBuilder.CreateMobile(world, name, shortDescription, room);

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
        int key = 0) =>
        TestWorldBuilder.Link(from, direction, to, keywords, flags, key);
}
