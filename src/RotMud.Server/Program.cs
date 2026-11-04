using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.IO.Area;
using RotMud.Scripting.MobProg;
using RotMud.Server.Configuration;
using RotMud.Server.Logging;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Repl;
using RotMud.Server.Security;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// A .env beside the content root is the developer's way to hand the process a secret without
// putting it in a shell profile or the repository. It is read before anything binds, and it never
// overwrites a variable the environment already defines.
DotEnvResult dotEnv = DotEnv.Load(builder.Environment.ContentRootPath);

if (dotEnv.Applied > 0)
{
    builder.Configuration.AddEnvironmentVariables();
}

// .env spells the development password ADMIN_PASS. The options surface stays under RotMud, so the
// one name is joined to the other here rather than in the binder.
if (builder.Configuration["ADMIN_PASS"] is { Length: > 0 } adminPass
    && string.IsNullOrEmpty(builder.Configuration[$"{ServerOptions.SectionName}:AdminPassword"]))
{
    builder.Configuration[$"{ServerOptions.SectionName}:AdminPassword"] = adminPass;
}

// The options are resolved from the finished configuration rather than bound here, because
// sources a test host adds are merged after CreateBuilder returns. A singleton rather than a
// bound copy keeps one instance for the whole process.
builder.Services.AddSingleton(sp => BindOptions(sp.GetRequiredService<IConfiguration>()));

// Logging goes to the console (the framework default) and to a file beside it, so an operator
// still has the shutdown trail after the terminal has scrolled. Both the provider and its level
// are resolved through DI rather than at builder time, because a test host merges its own
// configuration after CreateBuilder returns and must be able to switch the sink off.
builder.Services.Configure<FileLogOptions>(builder.Configuration.GetSection(FileLogOptions.SectionName));
builder.Services.AddSingleton<ILoggerProvider>(sp => BuildFileLogger(sp));

// A provider-specific rule makes Logging:File:Level a floor for this sink alone, so the file can
// be more verbose than the console. Category rules under Logging:LogLevel still narrow both.
builder.Services.AddOptions<LoggerFilterOptions>()
    .Configure<IOptions<FileLogOptions>>((filters, fileLog) =>
    {
        FileLogOptions options = fileLog.Value;

        if (options.Enabled)
        {
            filters.Rules.Add(new LoggerFilterRule(
                typeof(FileLoggerProvider).FullName,
                categoryName: null,
                options.Level,
                filter: null));
        }
    });

builder.Services.AddSingleton<SessionRegistry>();
builder.Services.AddSingleton<IConnectionDirectory, SessionDirectory>();

// The prompt reads the world for one thing: room_is_dark's sun phase, which is what %r needs to
// agree with look about dusk.
builder.Services.AddSingleton(sp => new PromptWriter(sp.GetRequiredService<MudWorld>()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(Random.Shared);
builder.Services.AddSingleton(sp => BuildWorld(
    sp.GetRequiredService<ServerOptions>(),
    builder.Environment,
    sp.GetRequiredService<ILoggerFactory>(),
    sp.GetRequiredService<AreaStore>(),
    sp.GetRequiredService<SqliteDatabase>()));
builder.Services.AddSingleton<LoginOptions>();
builder.Services.AddSingleton(sp => BuildDatabase(
    sp.GetRequiredService<ServerOptions>(),
    builder.Environment,
    sp.GetRequiredService<ILoggerFactory>()));
builder.Services.AddSingleton<CharacterRepository>();
builder.Services.AddSingleton<CharacterSaver>();
builder.Services.AddSingleton<CharacterDeleter>();
builder.Services.AddSingleton<IServerControl, ServerControl>();
builder.Services.AddSingleton<BanStore>(sp => BuildBans(
    sp.GetRequiredService<SqliteDatabase>(),
    sp.GetRequiredService<ILoggerFactory>()));
builder.Services.AddSingleton<IBanControl>(sp => sp.GetRequiredService<BanStore>());
builder.Services.AddSingleton(sp => new BoardSaver(sp.GetRequiredService<SqliteDatabase>()));

// asave writes a row, not a file. The corpus is read-only ground truth and a container has one
// writable path, so an edited area is kept in area_documents and laid over the loaded corpus at
// boot. The saver only queues; AreaSaveWorker owns the write.
builder.Services.AddSingleton<AreaStore>();
builder.Services.AddSingleton<AreaSaver>();
builder.Services.AddSingleton<IAreaSaver>(sp => sp.GetRequiredService<AreaSaver>());
builder.Services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();
builder.Services.AddSingleton<ICharacterRegistrar, CharacterRegistrar>();
builder.Services.AddSingleton<Pager>();
builder.Services.AddSingleton<PasswordFlow>();

// The loopback C# session. Each client logs in with an immortal account, gets its own ScriptHost
// over the one world, and its Announce global reaches the staff channel through the wiznet
// broadcaster, because this is the only layer that can see both. The development account is a
// transient character in Development, and it is inert everywhere else.
builder.Services.AddSingleton(sp => sp.GetRequiredService<ServerOptions>().Repl);
builder.Services.AddSingleton(sp => new DevelopmentAdmin(
    sp.GetRequiredService<MudWorld>(),
    sp.GetRequiredService<ServerOptions>().StartRoomVnum,
    sp.GetRequiredService<ServerOptions>().AdminPassword,
    builder.Environment.IsDevelopment()));
builder.Services.AddSingleton(sp => new ReplLogin(
    sp.GetRequiredService<ILoginAuthenticator>(),
    sp.GetRequiredService<SessionRegistry>(),
    sp.GetRequiredService<DevelopmentAdmin>(),
    sp.GetRequiredService<ReplOptions>(),
    sp.GetRequiredService<ILogger<ReplLogin>>()));
builder.Services.AddSingleton(sp => new ReplServer(
    operatorCharacter => ScriptSessions.Create(
        sp.GetRequiredService<MudWorld>(),
        sp.GetRequiredService<ICommandSink>(),
        operatorCharacter),
    sp.GetRequiredService<ReplLogin>(),
    sp.GetRequiredService<ReplOptions>(),
    sp.GetRequiredService<ILogger<ReplServer>>()));
builder.Services.AddHostedService<ReplService>();

// eval reaches the same kind of session from inside the game, one per character, and queues its
// submission on the pulse loop rather than running it inside the dispatch.
builder.Services.AddSingleton<IScriptEvaluator, EvalConsole>();

// Shutdown drains the persistence queues, so the window has to cover writing every
// snapshot a halt queued: a bounded queue of 512 rows at local SQLite speed is well
// inside this, and a hung disk is abandoned rather than blocking the process forever.
builder.Services.Configure<HostOptions>(host => host.ShutdownTimeout = TimeSpan.FromSeconds(30));

// Kestrel's graceful stop waits for in-flight requests, and an upgraded WebSocket stays in
// flight for the life of the connection. The sockets have to be asked to close before that wait
// starts, not after the shutdown timeout has already expired.
builder.Services.AddHostedService<SessionShutdownService>();
builder.Services.AddHostedService<CharacterSaveWorker>();
builder.Services.AddHostedService<CharacterDeleteWorker>();
builder.Services.AddHostedService<BanSaveWorker>();
builder.Services.AddHostedService<BoardSaveWorker>();
builder.Services.AddHostedService<AreaSaveWorker>();
builder.Services.AddSingleton<IPulseHandler, AutosaveHandler>();
builder.Services.AddSingleton<ILoginAuthenticator>(sp => sp.GetRequiredService<ServerOptions>().AllowAnyLogin
    ? ActivatorUtilities.CreateInstance<DevelopmentAuthenticator>(sp)
    : ActivatorUtilities.CreateInstance<PersistentAuthenticator>(sp));
builder.Services.AddSingleton<LoginFlow>();
builder.Services.AddSingleton<Interpreter>();
builder.Services.AddSingleton<ICommandSink, SessionCommandSink>();
builder.Services.AddSingleton<ICharacterArchive, CharacterArchive>();
builder.Services.AddSingleton<ICommandExecutor, GameCommandExecutor>();
builder.Services.AddSingleton<IPulseHandler, SessionHeartbeatHandler>();
builder.Services.AddSingleton<IPulseHandler, AreaResetHandler>();
builder.Services.AddSingleton<IPulseHandler, CombatHandler>();
builder.Services.AddSingleton<IPulseHandler, TickHandler>();
builder.Services.AddSingleton<IPulseHandler, MobileUpdateHandler>();
builder.Services.AddSingleton<IPulseHandler, MusicHandler>();
builder.Services.AddSingleton<IPulseHandler, AggressionHandler>();
builder.Services.AddSingleton<DescriptorRouter>();

builder.Services.AddSingleton(sp =>
{
    SessionRegistry registry = sp.GetRequiredService<SessionRegistry>();
    PromptWriter writer = sp.GetRequiredService<PromptWriter>();
    DescriptorRouter router = sp.GetRequiredService<DescriptorRouter>();
    ILogger<GameLoop> logger = sp.GetRequiredService<ILogger<GameLoop>>();

    return new GameLoop(
        sp.GetRequiredService<MudWorld>(),
        handlers: sp.GetServices<IPulseHandler>(),
        dispatcher: router.Dispatch,
        flush: channel =>
        {
            if (registry.TryGet(channel, out DescriptorData session))
            {
                writer.Flush(session);
            }
        },
        reportError: (message, exception) => logger.LogError(exception, "{Message}", message));
});

builder.Services.AddHostedService<PulseLoopService>();

WebApplication app = builder.Build();

foreach (string warning in dotEnv.Warnings)
{
    app.Logger.LogWarning("{Warning}", warning);
}

if (dotEnv.Applied > 0)
{
    app.Logger.LogInformation("Loaded {Count} variables from {File}.", dotEnv.Applied, DotEnv.FileName);
}

ServerOptions options = app.Services.GetRequiredService<ServerOptions>();

if (options.AllowAnyLogin && !app.Environment.IsDevelopment())
{
    app.Logger.LogWarning(
        "RotMud:AllowAnyLogin is enabled outside Development; every login is accepted with a transient character that is never saved.");
}

if (options.AdminPassword.Length > 0)
{
    if (app.Environment.IsDevelopment())
    {
        app.Logger.LogWarning(
            "The development admin account is enabled: `admin` opens a C# session as a transient Implementor that is never saved.");
    }
    else
    {
        app.Logger.LogWarning(
            "RotMud:AdminPassword is set outside Development, where the admin account is refused; the value is being ignored. Unset it unless this host is meant to be Development.");
    }
}

app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = WebConstants.PingInterval });
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapRotMudWebSocket();

app.MapGet("/healthz", async (MudWorld world, SessionRegistry sessions, CharacterRepository characters) => Results.Json(new
{
    status = "ok",
    areas = world.Areas.Count,
    rooms = world.Rooms.Count,
    characters = world.Characters.Count,
    connections = sessions.Count,
    storedCharacters = await characters.CountAsync(),
}));

app.Run();

static ServerOptions BindOptions(IConfiguration configuration)
{
    ServerOptions options = new();
    configuration.GetSection(ServerOptions.SectionName).Bind(options);

    options.AllowedOrigins = configuration
        .GetSection($"{ServerOptions.SectionName}:Web:AllowedOrigins")
        .Get<string[]>() ?? [];

    return options;
}

static ILoggerProvider BuildFileLogger(IServiceProvider services)
{
    FileLogOptions options = services.GetRequiredService<IOptions<FileLogOptions>>().Value;

    if (!options.Enabled)
    {
        return NullLoggerProvider.Instance;
    }

    string contentRoot = services.GetRequiredService<IHostEnvironment>().ContentRootPath;

    return new FileLoggerProvider(options, options.ResolvePath(contentRoot));
}

static MudWorld BuildWorld(
    ServerOptions options,
    IWebHostEnvironment environment,
    ILoggerFactory loggers,
    AreaStore areaStore,
    SqliteDatabase database)
{
    if (!options.AreasEnabled)
    {
        loggers.CreateLogger("RotMud.IO.Area").LogWarning(
            "RotMud:AreasEnabled is off; starting with an empty world.");
        return new MudWorld { BootTime = TimeProvider.System.GetLocalNow() };
    }

    string root = LocateRepositoryRoot(environment.ContentRootPath);
    string directory = Resolve(options.AreasDirectory, root);
    string listPath = Resolve(options.AreasListPath, root);

    IReadOnlyList<AreaFile> files = LoadCorpus(listPath, directory, areaStore, loggers);

    MudWorld world = WorldAssembler.Assemble(files);
    world.BootTime = TimeProvider.System.GetLocalNow();

    // The merc, rom, and rot help entries are licence material rather than game
    // content, so they live beside the engine instead of inside the read-only
    // ROT1_4Src corpus. help.are already supplies the diku entry that credits
    // resolves.
    const string LicensingHelpPath = "content/licensing.are";
    string licensingPath = Resolve(LicensingHelpPath, root);

    if (File.Exists(licensingPath))
    {
        foreach (HelpData help in AreaLoader.Load(licensingPath).Helps)
        {
            world.AddHelp(help);
        }
    }
    else
    {
        loggers.CreateLogger("RotMud.IO.Area").LogWarning(
            "Licence help file {Path} is missing; the merc, rom, and rot help entries required by the licence will not be available.",
            licensingPath);
    }

    string boards = Resolve(options.BoardsDirectory, root);
    ILogger boardLog = loggers.CreateLogger("RotMud.Server.Persistence");
    int notes = NoteRepository.Load(world.Boards, database);
    int wizards = WizListRepository.Load(world.Wizards, database);

    // The legacy files are read once, when their table is still empty. After that the database is
    // the source and the directory is never touched again.
    notes += LegacyImport.Boards(world.Boards, database, boards, boardLog);
    wizards += LegacyImport.Wizards(world.Wizards, database, boards, boardLog);

    boardLog.LogInformation(
        "Loaded {Notes} notes and {Wizards} immortals from the database.", notes, wizards);

    // Compiled last, because a program's checks reach the world the rest of this method fills in.
    // The library is what a mobile's bindings run through; nothing installs it if the corpus
    // carries no programs, which is the shipped case.
    MobProgLibrary programs = MobProgLibrary.Compile(world);
    world.Programs = programs.Find;

    if (programs.Count > 0)
    {
        loggers.CreateLogger("RotMud.Scripting.MobProg").LogInformation(
            "Compiled {Programs} MobProgs; {Failures} could not be built.",
            programs.Count,
            programs.Failures.Count);
    }

    foreach (string failure in programs.Failures)
    {
        loggers.CreateLogger("RotMud.Scripting.MobProg").LogWarning(
            "A MobProg could not be built and is disabled: {Failure}", failure);
    }

    // The song file sits beside the area files, which is where the source reads it from.
    string songsPath = Path.Combine(directory, SongLimits.FileName);

    if (File.Exists(songsPath))
    {
        world.Songs = SongFile.Load(songsPath);
    }
    else
    {
        loggers.CreateLogger("RotMud.IO.Area").LogWarning(
            "Song file {Path} is missing; the jukebox and the loud channel will report that no songs are available.",
            songsPath);
    }

    loggers.CreateLogger("RotMud.IO.Area").LogInformation(
        "Loaded {Areas} areas, {Rooms} rooms, {HelpEntries} help entries, {Socials} socials, {Songs} songs, {Diagnostics} diagnostics.",
        world.Areas.Count,
        world.Rooms.Count,
        world.Helps.Count,
        world.Socials.Count,
        world.Songs.Count,
        world.Diagnostics.Count);

    return world;
}

static string Resolve(string path, string root) => Path.IsPathRooted(path) ? path : Path.Combine(root, path);

/// <summary>
/// Reads the corpus, then lays every stored area document over it.
/// </summary>
/// <remarks>
/// The listing comes from the database when a builder saved one with <c>asave list</c>, and from
/// the file on disk otherwise. The overlay runs before assembly, so a saved area replaces its
/// file before any prototype is registered and nothing is indexed twice.
/// </remarks>
static IReadOnlyList<AreaFile> LoadCorpus(
    string listPath,
    string directory,
    AreaStore store,
    ILoggerFactory loggers)
{
    ILogger log = loggers.CreateLogger("RotMud.IO.Area");
    string? storedList = store.LoadList();
    IReadOnlyList<AreaFile> files;

    if (storedList is not null)
    {
        IReadOnlyList<string> names = AreaCorpusLoader.ParseAreaList(storedList);
        List<AreaFile> listed = new(names.Count);

        foreach (string name in names)
        {
            string path = Path.Combine(directory, name);

            if (!File.Exists(path))
            {
                log.LogWarning(
                    "The stored area listing names {File}, which the corpus no longer has; skipped.",
                    name);
                continue;
            }

            listed.Add(AreaLoader.Load(path));
        }

        log.LogInformation("Read the stored area listing with {Files} files.", listed.Count);
        files = listed;
    }
    else if (File.Exists(listPath))
    {
        files = AreaCorpusLoader.Load(listPath, directory);
    }
    else
    {
        files = AreaCorpusLoader.LoadDirectory(directory);
    }

    IReadOnlyList<AreaFile> merged = AreaOverlay.Apply(files, store, log);
    int stored = 0;

    foreach (AreaFile file in merged)
    {
        stored += file.FromDatabase ? 1 : 0;
    }

    if (stored > 0)
    {
        log.LogInformation(
            "{Areas} stored area documents replaced their corpus copies.",
            stored);
    }

    return merged;
}

static SqliteDatabase BuildDatabase(ServerOptions options, IWebHostEnvironment environment, ILoggerFactory loggers)
{
    string root = LocateRepositoryRoot(environment.ContentRootPath);
    SqliteDatabase database = new(Resolve(options.DatabasePath, root));

    database.Initialize();

    loggers.CreateLogger("RotMud.Server.Persistence").LogInformation(
        "Character store ready at {Path} (schema {Version}).",
        database.DatabasePath,
        SqliteDatabase.SchemaVersion);

    return database;
}

static BanStore BuildBans(SqliteDatabase database, ILoggerFactory loggers)
{
    BanStore store = new(database);
    int count = store.Load();

    loggers.CreateLogger("RotMud.Server.Persistence").LogInformation(
        "Ban list ready with {Records} records.",
        count);

    return store;
}

static string LocateRepositoryRoot(string contentRoot)
{
    foreach (string start in new[] { contentRoot, Directory.GetCurrentDirectory() })
    {
        DirectoryInfo? current = new(start);

        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "RotMud.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }
    }

    return contentRoot;
}

/// <summary>Exposed so the WebSocket integration probes can host the real pipeline.</summary>
public partial class Program;
