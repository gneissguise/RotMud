using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.TestKit;

/// <summary>Characters placed in a test world.</summary>
public static class TestCharacterBuilder
{
    /// <summary>Places a player character in a room.</summary>
    /// <param name="world">World to register the character in.</param>
    /// <param name="name">Character name.</param>
    /// <param name="room">Starting room.</param>
    /// <param name="level">Character level.</param>
    /// <returns>The placed character.</returns>
    public static Character CreatePlayer(MudWorld world, string name, Room room, int level = 1)
    {
        Character character = new(world.NewCharacterId(), name)
        {
            Level = level,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        world.AddCharacter(character);
        room.AddCharacter(character);
        return character;
    }

    /// <summary>Instances a mobile character in a room.</summary>
    /// <param name="world">World to register the character in.</param>
    /// <param name="name">Keyword list.</param>
    /// <param name="shortDescription">Short description shown in room lists.</param>
    /// <param name="room">Starting room.</param>
    /// <returns>The placed mobile.</returns>
    public static Character CreateMobile(MudWorld world, string name, string shortDescription, Room room)
    {
        Character character = new(world.NewCharacterId(), name)
        {
            Act = ActFlags.IsNpc,
            ShortDescription = shortDescription,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        world.AddCharacter(character);
        room.AddCharacter(character);
        return character;
    }
}
