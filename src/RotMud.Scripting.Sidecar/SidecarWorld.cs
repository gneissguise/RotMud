using RotMud.Core.Domain;
using RotMud.IO.Area;

namespace RotMud.Scripting.Sidecar;

/// <summary>
/// The world a sidecar session scripts against.
/// </summary>
/// <remarks>
/// The sidecar is a JIT process, so it can load the same shipped corpus the server reads. It is
/// still a separate world: a submission cannot reach the AOT server's live characters or rooms
/// through this object graph. The default character exists so a submission has a <c>Self</c> and
/// a room to inspect.
/// </remarks>
public sealed class SidecarWorld
{
    private readonly Dictionary<string, Character> _characters;

    private SidecarWorld(MudWorld world, Character defaultCharacter, Dictionary<string, Character> characters)
    {
        World = world;
        DefaultCharacter = defaultCharacter;
        _characters = characters;
    }

    /// <summary>The assembled world.</summary>
    public MudWorld World { get; }

    /// <summary>The character used when a request names nobody the sidecar knows.</summary>
    public Character DefaultCharacter { get; }

    /// <summary>Builds a world from a corpus directory.</summary>
    /// <param name="corpusDirectory">Directory holding the area files.</param>
    /// <param name="startRoomVnum">Room the default character stands in.</param>
    /// <param name="characterName">Name of the default character.</param>
    /// <returns>The sidecar world.</returns>
    /// <exception cref="DirectoryNotFoundException">The corpus directory is missing.</exception>
    /// <exception cref="InvalidOperationException">The start room is missing.</exception>
    public static SidecarWorld Load(string corpusDirectory, int startRoomVnum = 3001, string characterName = "Sidecar")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(corpusDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(characterName);

        if (!Directory.Exists(corpusDirectory))
        {
            throw new DirectoryNotFoundException($"The sidecar corpus directory is missing: {corpusDirectory}.");
        }

        IReadOnlyList<AreaFile> files = AreaCorpusLoader.LoadDirectory(corpusDirectory);
        MudWorld world = WorldAssembler.Assemble(files);
        Room room = world.GetRoom(startRoomVnum)
            ?? throw new InvalidOperationException($"The corpus has no start room {startRoomVnum}.");

        Character character = new(world.NewCharacterId(), characterName)
        {
            Level = 1,
            Class = 0,
            Race = 1,
            Sex = 1,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
            ShortDescription = "the scripting sidecar",
            LongDescription = "A scripting sidecar stands here.",
            Description = "A scripting sidecar.",
        };

        world.AddCharacter(character);
        room.AddCharacter(character);

        Dictionary<string, Character> characters = new(StringComparer.OrdinalIgnoreCase)
        {
            [character.Name] = character,
        };

        foreach (Character candidate in world.Characters)
        {
            characters.TryAdd(candidate.Name, candidate);
        }

        return new SidecarWorld(world, character, characters);
    }

    /// <summary>Finds a character by name, or returns the default character.</summary>
    /// <param name="name">Name carried by the request, or null.</param>
    public Character Find(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? DefaultCharacter
            : _characters.GetValueOrDefault(name, DefaultCharacter);
}
