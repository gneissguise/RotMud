using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.IO.Area;
using RotMud.Scripting.MobProg;
using RotMud.Server.Boot;
using RotMud.Server.Configuration;
using RotMud.Server.Logging;
using RotMud.Server.Migrations;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;
using RotMud.Server.Repl;
using RotMud.Server.Security;

// A migration verb takes the process over: the switch and everything after it are removed from the
// host's arguments so the configuration binder never sees them, and the run exits before Kestrel is
// built. Everything before the switch still reaches the host, so --urls and friends still apply.
MigrationRequest migration = MigrateVerbs.Parse(args, out string[] hostArguments);

WebApplicationBuilder builder = WebApplication.CreateBuilder(hostArguments);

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

// Logging goes to the console, which is the only sink a container needs and the one its log driver
// collects. The file sink is opt-in: an operator who wants the shutdown trail after the terminal
// has scrolled sets Logging:File:Enabled, and the process then writes exactly one extra path. Both
// the provider and its level are resolved through DI rather than at builder time, because a test
// host merges its own configuration after CreateBuilder returns and must be able to switch the
// sink either way.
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
builder.Services.AddSingleton<ServerMetrics>();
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
    sp.GetRequiredService<MudWorld>(),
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
    MudWorld world = sp.GetRequiredService<MudWorld>();
    ServerMetrics metrics = sp.GetRequiredService<ServerMetrics>();

    // One reporter for every tolerated fault: the loop's own hooks and anything a command or a
    // compiled MobProg reports through the world land in the same server log.
    world.ErrorReporter = (message, exception) => logger.LogError(exception, "{Message}", message);

    return new GameLoop(
        world,
        handlers: sp.GetServices<IPulseHandler>(),
        dispatcher: router.Dispatch,
        flush: channel =>
        {
            if (registry.TryGet(channel, out DescriptorData session))
            {
                writer.Flush(session);
            }
        },
        reportError: (message, exception) => logger.LogError(exception, "{Message}", message),
        stepCompleted: () => metrics.Publish(world, registry));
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

if (migration.Handled)
{
    string migrationRoot = LocateRepositoryRoot(app.Environment.ContentRootPath);

    return MigrateVerbs.Run(
        migration,
        Resolve(options.DatabasePath, migrationRoot),
        Resolve(options.MigrationsDirectory, migrationRoot),
        Console.Out,
        Console.Error);
}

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

app.MapGet("/healthz", async (ServerMetrics metrics, CharacterRepository characters) => Results.Json(new
{
    status = "ok",

    // Read from the loop's own snapshot: the live lists belong to the pulse thread and a request
    // thread must not walk them, even to count.
    areas = metrics.Areas,
    rooms = metrics.Rooms,
    characters = metrics.Characters,
    connections = metrics.Connections,
    storedCharacters = await characters.CountAsync(),
}));

app.Run();

// The migration verbs return their own code above; a served run reaches here and ends at the stop
// signal, which is a clean exit.
return 0;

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
    string root = LocateRepositoryRoot(environment.ContentRootPath);

    WorldBootOptions boot = new()
    {
        AreasEnabled = options.AreasEnabled,
        AreasDirectory = Resolve(options.AreasDirectory, root),
        AreasListPath = Resolve(options.AreasListPath, root),
        LicensingHelpPath = Resolve(options.LicensingHelpPath, root),
        ExtraHelpPath = string.IsNullOrEmpty(options.ExtraHelpPath) ? null : Resolve(options.ExtraHelpPath, root),
        BoardsDirectory = Resolve(options.BoardsDirectory, root),
    };

    return WorldBoot.Run(boot, areaStore, database, loggers).World;
}

static string Resolve(string path, string root) => Path.IsPathRooted(path) ? path : Path.Combine(root, path);


static SqliteDatabase BuildDatabase(ServerOptions options, IWebHostEnvironment environment, ILoggerFactory loggers)
{
    string root = LocateRepositoryRoot(environment.ContentRootPath);
    SqliteDatabase database = new(Resolve(options.DatabasePath, root));
    ILogger log = loggers.CreateLogger("RotMud.Server.Persistence");

    MigrationReport migrations = database.Initialize(
        MigrationCatalog.Load(Resolve(options.MigrationsDirectory, root)),
        log);

    // One line for the ledger, before either boot phase reads a store, so an operator can see the
    // schema move without reading the store line below.
    log.LogInformation(
        "Migrations: {Applied} applied, {Pending} pending, at version {Version}.",
        migrations.Applied,
        migrations.Pending,
        migrations.Version);

    log.LogInformation(
        "Character store ready at {Path} (schema {Version}).",
        database.DatabasePath,
        migrations.Version);

    // A seeded staff row still accepts the password the repository publishes until somebody saves
    // it. Say so at boot, because the alternative is a deployment nobody notices is wide open.
    foreach (string name in SeedNotice.UntouchedStaff(database))
    {
        log.LogWarning(
            "The seeded staff account '{Name}' has not been changed since its snapshot ran. Set a "
            + "new password, or delete the row, before this server is reachable.",
            name);
    }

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
