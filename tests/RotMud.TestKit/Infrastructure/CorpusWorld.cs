using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Server.Boot;
using RotMud.Server.Configuration;
using RotMud.Server.Persistence;

namespace RotMud.TestKit;

/// <summary>
/// The shipped corpus, booted into a throwaway database, for a case that has to run against the world
/// a player meets rather than the handful of rooms a fixture builds.
/// </summary>
/// <remarks>
/// <para>
/// A sweep and a bulk case need real areas: shops to buy in, boards to post on, quests to answer, and
/// rooms in the thousands. <see cref="WorldBoot"/> already does the two-phase load for the server, so
/// this wraps it rather than reimplementing it, and the corpus directory is only ever read:
/// <c>ROT1_4Src/</c> is ground truth and no case here writes to it.
/// </para>
/// <para>
/// Booting costs a few hundred milliseconds, so a class builds one of these once and shares it; a
/// case that mutates the world cleans up after itself by working on characters and rooms it created.
/// </para>
/// </remarks>
public sealed class CorpusWorld : IDisposable
{
    private readonly TempDirectory _root;
    private readonly TempDatabase _database;

    /// <summary>Boots the shipped corpus over an empty store.</summary>
    /// <exception cref="DirectoryNotFoundException">The repository has no corpus beside it.</exception>
    public CorpusWorld()
    {
        string root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);
        string corpus = Path.Combine(root, "ROT1_4Src", "area");

        if (!File.Exists(Path.Combine(corpus, "area.lst")))
        {
            throw new DirectoryNotFoundException($"No shipped corpus under {corpus}.");
        }

        _root = new TempDirectory();
        _database = new TempDatabase();

        Boot = WorldBoot.Run(
            new WorldBootOptions
            {
                AreasEnabled = true,
                AreasDirectory = corpus,
                AreasListPath = Path.Combine(corpus, "area.lst"),
                LicensingHelpPath = Path.Combine(corpus, "licensing.are"),
                BoardsDirectory = Path.Combine(_root.Path, "boards"),
            },
            new AreaStore(_database.Database),
            _database.Database,
            NullLoggerFactory.Instance);

        World = Boot.World;
    }

    /// <summary>The booted world.</summary>
    public MudWorld World { get; }

    /// <summary>What each phase produced, for a case that wants to assert the corpus arrived.</summary>
    public WorldBootResult Boot { get; }

    /// <summary>Puts a player in a room the corpus owns, at the level the case asks for.</summary>
    /// <param name="level">Character level.</param>
    /// <param name="name">Character name.</param>
    /// <returns>The placed character.</returns>
    public Character CreatePlayer(int level = 1, string name = "Tester")
    {
        Room room = FirstRoom();

        return TestCharacterBuilder.CreatePlayer(World, name, room, level);
    }

    /// <summary>The first runtime room the boot registered, which every corpus boot has.</summary>
    /// <returns>A room.</returns>
    public Room FirstRoom() => World.Rooms[0];

    /// <inheritdoc />
    public void Dispose()
    {
        _database.Dispose();
        _root.Dispose();
    }
}
