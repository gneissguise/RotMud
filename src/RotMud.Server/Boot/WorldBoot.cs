using RotMud.Core.Domain;
using RotMud.IO.Area;
using RotMud.MobProg;
using RotMud.Server.Persistence;

namespace RotMud.Server.Boot;

/// <summary>The paths and switches one boot needs.</summary>
public sealed class WorldBootOptions
{
    /// <summary>Whether the corpus is loaded at all. Off starts an empty world.</summary>
    public bool AreasEnabled { get; init; } = true;

    /// <summary>Directory the area corpus is read from, which is never written.</summary>
    public required string AreasDirectory { get; init; }

    /// <summary>Path of the corpus <c>area.lst</c>.</summary>
    public required string AreasListPath { get; init; }

    /// <summary>Path of the licence help file that supplies the merc, rom, and rot entries.</summary>
    public required string LicensingHelpPath { get; init; }

    /// <summary>
    /// Path of the help file carrying entries the corpus does not list, or null to skip it. It is
    /// optional so a test that only cares about the corpus does not have to name a file.
    /// </summary>
    public string? ExtraHelpPath { get; init; }

    /// <summary>Directory legacy board and roster files are imported from, once.</summary>
    public required string BoardsDirectory { get; init; }

    /// <summary>Where the corpus and the files beside it are read from.</summary>
    public IAreaFileSource AreaFiles { get; init; } = FileSystemAreaFileSource.Instance;

    /// <summary>Clock the boot stamp comes from.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;
}

/// <summary>What one boot produced, which the startup log and the tests both read.</summary>
/// <param name="World">The assembled world.</param>
/// <param name="CorpusAreas">Area files phase one read.</param>
/// <param name="DatabaseAreas">Stored area documents phase two applied.</param>
/// <param name="Notes">Notes loaded or imported.</param>
/// <param name="Wizards">Roster entries loaded or imported.</param>
public sealed record WorldBootResult(
    MudWorld World,
    int CorpusAreas,
    int DatabaseAreas,
    int Notes,
    int Wizards);

/// <summary>
/// Boots the world in two named phases: the immutable corpus first, the database over it second.
/// </summary>
/// <remarks>
/// <para>
/// Phase one reads only files: the area corpus in its listing order, the licence help file beside
/// the engine, and the song file beside the corpus. A corpus that is not there fails the boot
/// loudly, because an empty world that starts anyway hides a broken deployment.
/// </para>
/// <para>
/// Phase two reads only the database: it lays the stored area documents over the parsed corpus,
/// assembles the world once, applies a saved load order, loads the boards, reports, and roster,
/// and compiles the MobProgs against the finished prototypes. Nothing is registered twice,
/// because assembly happens after the overlay.
/// </para>
/// <para>
/// The order is deliberate and is the whole point of this type. A store added later has to pick a
/// phase, and putting it in phase one means it can never see what phase two applied; putting it
/// in phase two means it arrives after the corpus and can override it. Characters are the one
/// store outside both phases: a character is read when its session logs in, which is phase two
/// applied per login.
/// </para>
/// </remarks>
public static class WorldBoot
{
    /// <summary>Runs both phases.</summary>
    /// <param name="options">Paths and switches for this boot.</param>
    /// <param name="areas">Store the area documents are applied from.</param>
    /// <param name="database">Database the boards, reports, and roster are read from.</param>
    /// <param name="loggers">Logger factory for the two phase lines.</param>
    /// <returns>The world and what each phase produced.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="DirectoryNotFoundException">The corpus directory does not exist.</exception>
    public static WorldBootResult Run(
        WorldBootOptions options,
        AreaStore areas,
        IDatabase database,
        ILoggerFactory loggers)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(areas);
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(loggers);

        ILogger log = loggers.CreateLogger("RotMud.Server.Boot");

        if (!options.AreasEnabled)
        {
            log.LogWarning("RotMud:AreasEnabled is off; starting with an empty world.");

            return new WorldBootResult(
                new MudWorld { BootTime = TimeProvider.System.GetLocalNow() },
                CorpusAreas: 0,
                DatabaseAreas: 0,
                Notes: 0,
                Wizards: 0);
        }

        // Phase one: the immutable corpus and everything that ships beside it.
        IReadOnlyList<AreaFile> corpus = ReadCorpus(options, loggers);
        List<HelpData> licensing = ReadLicensing(options.LicensingHelpPath, options.AreaFiles, loggers);
        List<HelpData> extra = ReadExtraHelp(options.ExtraHelpPath, options.AreaFiles, loggers);
        SongBook songs = ReadSongs(options.AreasDirectory, options.AreaFiles, loggers);

        if (extra.Count > 0)
        {
            log.LogInformation(
                "Boot phase 1 read {Helps} extra help entries from {Path}.",
                extra.Count,
                options.ExtraHelpPath);
        }

        log.LogInformation(
            "Boot phase 1 read {Areas} area files, {Helps} licence help entries, and {Songs} songs from {Path}.",
            corpus.Count,
            licensing.Count,
            songs.Count,
            options.AreasDirectory);

        // Phase two: everything the database holds, applied over phase one.
        IReadOnlyList<AreaFile> merged = AreaOverlay.Apply(
            corpus,
            areas,
            loggers.CreateLogger("RotMud.Server.Persistence"));

        int storedAreas = 0;

        foreach (AreaFile file in merged)
        {
            storedAreas += file.FromDatabase ? 1 : 0;
        }

        MudWorld world = WorldAssembler.Assemble(merged);
        world.BootTime = options.Clock.GetLocalNow();
        world.Songs = songs;

        // Help lookup is first match wins over this list, so the order is the priority order: the
        // corpus owns every topic it defines, the licence file is required regardless, and the
        // extra file is last so it can only fill gaps.
        foreach (HelpData help in licensing)
        {
            world.AddHelp(help);
        }

        foreach (HelpData help in extra)
        {
            world.AddHelp(help);
        }

        if (areas.LoadList() is { } storedList)
        {
            world.ReorderAreas(AreaCorpusLoader.ParseAreaList(storedList));
        }

        ILogger boardLog = loggers.CreateLogger("RotMud.Server.Persistence");
        int notes = NoteRepository.Load(world.Boards, database);
        int wizards = WizListRepository.Load(world.Wizards, database);

        // The legacy files are read once, when their table is still empty. After that the
        // database is the source and the directory is never touched again.
        notes += LegacyImport.Boards(world.Boards, database, options.BoardsDirectory, boardLog);
        wizards += LegacyImport.Wizards(world.Wizards, database, options.BoardsDirectory, boardLog);

        CompileMobProgs(world, loggers);

        log.LogInformation(
            "Boot phase 2 applied {Areas} stored area documents and read {Notes} notes and {Wizards} immortals from {Path}.",
            storedAreas,
            notes,
            wizards,
            database.DatabasePath);

        log.LogInformation(
            "World ready with {Areas} areas, {Rooms} rooms, {HelpEntries} help entries, {Socials} socials, {Songs} songs, {Diagnostics} diagnostics.",
            world.Areas.Count,
            world.Rooms.Count,
            world.Helps.Count,
            world.Socials.Count,
            world.Songs.Count,
            world.Diagnostics.Count);

        return new WorldBootResult(world, corpus.Count, storedAreas, notes, wizards);
    }

    /// <summary>Reads the corpus, which is phase one's largest piece.</summary>
    /// <param name="options">Boot options.</param>
    /// <param name="loggers">Logger factory.</param>
    /// <returns>Parsed areas in listing order.</returns>
    /// <exception cref="DirectoryNotFoundException">The corpus directory does not exist.</exception>
    private static IReadOnlyList<AreaFile> ReadCorpus(WorldBootOptions options, ILoggerFactory loggers)
    {
        if (options.AreaFiles is FileSystemAreaFileSource && !Directory.Exists(options.AreasDirectory))
        {
            throw new DirectoryNotFoundException(
                $"The area corpus at '{options.AreasDirectory}' does not exist. Bake it into the image, or set RotMud:AreasDirectory.");
        }

        if (options.AreaFiles.Exists(options.AreasListPath))
        {
            return AreaCorpusLoader.Load(options.AreaFiles, options.AreasListPath, options.AreasDirectory);
        }

        loggers.CreateLogger("RotMud.IO.Area").LogWarning(
            "Area list {Path} is missing; loading every file in {Directory}.",
            options.AreasListPath,
            options.AreasDirectory);

        return AreaCorpusLoader.LoadDirectory(options.AreaFiles, options.AreasDirectory);
    }

    /// <summary>Reads the licence help entries, which every build has to ship.</summary>
    /// <param name="path">Path of the licensing help file.</param>
    /// <param name="source">Area file source used to read it.</param>
    /// <param name="loggers">Logger factory.</param>
    /// <returns>The help entries, empty when the file is missing.</returns>
    private static List<HelpData> ReadLicensing(
        string path,
        IAreaFileSource source,
        ILoggerFactory loggers)
    {
        if (!source.Exists(path))
        {
            loggers.CreateLogger("RotMud.IO.Area").LogWarning(
                "Licence help file {Path} is missing; the merc, rom, and rot help entries required by the licence will not be available.",
                path);

            return [];
        }

        return AreaLoader.Load(source.ReadText(path), Path.GetFileName(path)).Helps;
    }

    /// <summary>Reads the help entries the corpus does not list.</summary>
    /// <param name="path">Path of the extra help file, or null.</param>
    /// <param name="source">Area file source used to read it.</param>
    /// <param name="loggers">Logger factory.</param>
    /// <returns>The help entries, empty when no file is configured or it is missing.</returns>
    private static List<HelpData> ReadExtraHelp(
        string? path,
        IAreaFileSource source,
        ILoggerFactory loggers)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return [];
        }

        if (!File.Exists(path))
        {
            loggers.CreateLogger("RotMud.IO.Area").LogWarning(
                "Extra help file {Path} is missing; the story and surrender topics and the three clan pages will answer 'No help on that word.'",
                path);

            return [];
        }

        return AreaLoader.Load(source.ReadText(path), Path.GetFileName(path)).Helps;
    }

    /// <summary>Reads the song file that sits beside the corpus.</summary>
    /// <param name="areaDirectory">Area corpus directory.</param>
    /// <param name="source">Area file source used to read it.</param>
    /// <param name="loggers">Logger factory.</param>
    /// <returns>The songs, empty when the file is missing.</returns>
    private static SongBook ReadSongs(
        string areaDirectory,
        IAreaFileSource source,
        ILoggerFactory loggers)
    {
        string path = Path.Combine(areaDirectory, SongLimits.FileName);

        if (!source.Exists(path))
        {
            loggers.CreateLogger("RotMud.IO.Area").LogWarning(
                "Song file {Path} is missing; the jukebox and the loud channel will report that no songs are available.",
                path);

            return SongBook.Empty;
        }

        return SongFile.Parse(source.ReadText(path));
    }

    /// <summary>
    /// Compiles every area's MobProgs against the finished world, the last step of phase two.
    /// </summary>
    /// <param name="world">Assembled world.</param>
    /// <param name="loggers">Logger factory.</param>
    private static void CompileMobProgs(MudWorld world, ILoggerFactory loggers)
    {
        MobProgLibrary programs = MobProgLibrary.Compile(world);
        world.Programs = programs.Find;

        if (programs.Count > 0)
        {
            loggers.CreateLogger("RotMud.MobProg").LogInformation(
                "Compiled {Programs} MobProgs; {Failures} could not be built.",
                programs.Count,
                programs.Failures.Count);
        }

        foreach (string failure in programs.Failures)
        {
            loggers.CreateLogger("RotMud.MobProg").LogWarning(
                "A MobProg could not be built and is disabled: {Failure}", failure);
        }
    }
}
