using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.IO.Area;
using RotMud.Server.Boot;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The two-phase boot: the corpus first, the database over it.
/// </summary>
/// <remarks>
/// Every case works in a throwaway corpus holding one real area file, so the seed is a file the
/// loader already understands, and a throwaway database. The ordering rule is what is under test:
/// phase one reads files, phase two reads the database, and the database wins.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class WorldBootTests
{
    [Fact]
    public void Boot_ReadsTheCorpusAndLeavesItAloneWhenTheDatabaseIsEmpty()
    {
        using TempDirectory root = new();
        SeedCorpus(root.Path);
        using TempDatabase database = new();

        WorldBootResult result = Boot(root.Path, database);

        Assert.Equal(1, result.CorpusAreas);
        Assert.Equal(0, result.DatabaseAreas);
        Assert.Equal(0, result.Notes);
        Assert.Equal(0, result.Wizards);
        Assert.Single(result.World.Areas);
        Assert.False(result.World.Areas[0].FromDatabase);
        Assert.NotEmpty(result.World.Rooms);
    }

    [Fact]
    public void Boot_LaysTheStoredAreaDocumentOverTheCorpusCopy()
    {
        using TempDirectory root = new();
        string path = SeedCorpus(root.Path);
        using TempDatabase database = new();

        string original = File.ReadAllText(path);
        AreaFile parsed = AreaLoader.Load(original.AsSpan(), "limbo.are");
        string edited = original.Replace(parsed.Rooms[0].Name + "~", "Renamed Hall~", StringComparison.Ordinal);

        Assert.NotEqual(original, edited);

        new AreaStore(database.Database).SaveArea(0, "limbo.are", edited);

        WorldBootResult result = Boot(root.Path, database);
        Room room = result.World.GetRoom(parsed.Rooms[0].Vnum)!;

        Assert.Equal(1, result.DatabaseAreas);
        Assert.True(result.World.Areas[0].FromDatabase);
        Assert.Equal("Renamed Hall", room.Name);
    }

    [Fact]
    public void Boot_ReadsTheBoardsAndRosterFromTheDatabase()
    {
        using TempDirectory root = new();
        SeedCorpus(root.Path);
        using TempDatabase database = new();

        NoteBook book = new();
        book.Board(NoteKind.Note).Add(new NoteEntry("Scribe", "d", 7, "all", "Stored", "Body."));
        NoteRepository.Save(book, database.Database);

        WizList roster = new();
        roster.Add("Zephyr", 108);
        WizListRepository.Save(roster.Entries, database.Database);

        WorldBootResult result = Boot(root.Path, database);

        Assert.Equal(1, result.Notes);
        Assert.Equal(1, result.Wizards);
        Assert.Equal("Stored", result.World.Boards.Board(NoteKind.Note).Notes[0].Subject);
        Assert.Single(result.World.Wizards.Entries);
    }

    [Fact]
    public void Boot_AppliesEveryStoreInTheSecondPhase()
    {
        using TempDirectory root = new();
        string path = SeedCorpus(root.Path);
        using TempDatabase database = new();

        string original = File.ReadAllText(path);
        AreaFile parsed = AreaLoader.Load(original.AsSpan(), "limbo.are");
        AreaStore areas = new(database.Database);

        areas.SaveArea(0, "limbo.are", original.Replace(
            parsed.Rooms[0].Name + "~",
            "Phase Two Hall~",
            StringComparison.Ordinal));
        areas.SaveList("limbo.are\n$\n");

        NoteBook book = new();
        book.Board(NoteKind.Idea).Add(new NoteEntry("Scribe", "d", 9, "all", "Phase two", "Body."));
        NoteRepository.Save(book, database.Database);

        WizList roster = new();
        roster.Add("Aurora", 110);
        WizListRepository.Save(roster.Entries, database.Database);

        WorldBootResult result = Boot(root.Path, database);

        // The stored document needs the file's area to match against, the note and the roster
        // arrive as rows, and the listing reorders what phase one read. All four are phase two,
        // which is what this test exists to keep true as stores are added.
        Assert.Equal(1, result.DatabaseAreas);
        Assert.Equal(1, result.Notes);
        Assert.Equal(1, result.Wizards);
        Assert.Equal("Phase Two Hall", result.World.GetRoom(parsed.Rooms[0].Vnum)!.Name);
        Assert.Equal("Phase two", result.World.Boards.Board(NoteKind.Idea).Notes[0].Subject);
        Assert.Equal("Aurora", result.World.Wizards.Entries[0].Name);
    }

    [Fact]
    public void Boot_FailsLoudlyWhenTheCorpusIsMissing()
    {
        using TempDirectory root = new();
        using TempDatabase database = new();
        string missing = Path.Combine(root.Path, "missing");

        Assert.Throws<DirectoryNotFoundException>(() =>
            WorldBoot.Run(Options(missing), new AreaStore(database.Database), database.Database, NullLoggerFactory.Instance));
    }

    [Fact]
    public void Boot_WithAreasDisabledStartsAnEmptyWorld()
    {
        using TempDirectory root = new();
        using TempDatabase database = new();

        WorldBootResult result = WorldBoot.Run(
            Options(Path.Combine(root.Path, "missing"), enabled: false),
            new AreaStore(database.Database),
            database.Database,
            NullLoggerFactory.Instance);

        Assert.Empty(result.World.Areas);
        Assert.Equal(0, result.CorpusAreas);
        Assert.Equal(0, result.DatabaseAreas);
        Assert.Equal(0, result.Notes);
        Assert.Equal(0, result.Wizards);
    }

    private static WorldBootResult Boot(string corpus, TempDatabase database) =>
        WorldBoot.Run(
            Options(corpus),
            new AreaStore(database.Database),
            database.Database,
            NullLoggerFactory.Instance);

    private static WorldBootOptions Options(string corpus, bool enabled = true) => new()
    {
        AreasEnabled = enabled,
        AreasDirectory = corpus,
        AreasListPath = Path.Combine(corpus, "area.lst"),
        LicensingHelpPath = Path.Combine(corpus, "licensing.are"),
        BoardsDirectory = Path.Combine(corpus, "boards"),
    };

    /// <summary>Copies one corpus area and writes the listing that names it.</summary>
    /// <param name="directory">Directory to seed.</param>
    /// <returns>Path of the copied area file.</returns>
    private static string SeedCorpus(string directory)
    {
        string source = CorpusFile("limbo.are");
        string target = Path.Combine(directory, "limbo.are");

        File.Copy(source, target);
        File.WriteAllText(Path.Combine(directory, "area.lst"), "limbo.are\n$\n");

        return target;
    }

    private static string CorpusFile(string name)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "rot14-src", "area", name);

            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not find rot14-src/area/{name}.");
    }
}
