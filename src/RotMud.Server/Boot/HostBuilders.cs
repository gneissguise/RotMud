using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RotMud.Core.Domain;
using RotMud.Server.Configuration;
using RotMud.Server.Logging;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Server.Boot;

/// <summary>
/// The host-side builders the composition root registers as factories.
/// </summary>
/// <remarks>
/// These were static local functions in <c>Program.cs</c>. They live here so a test can bind the
/// options, build the database, and build the world without starting a host.
/// </remarks>
public static class HostBuilders
{
    /// <summary>Binds the <c>RotMud</c> section from the finished configuration.</summary>
    /// <param name="configuration">Host configuration.</param>
    /// <returns>The bound options.</returns>
    public static ServerOptions BindOptions(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        ServerOptions options = new();
        configuration.GetSection(ServerOptions.SectionName).Bind(options);

        options.AllowedOrigins = configuration
            .GetSection($"{ServerOptions.SectionName}:Web:AllowedOrigins")
            .Get<string[]>() ?? [];

        return options;
    }

    /// <summary>Builds the opt-in file log provider.</summary>
    /// <param name="services">Root provider.</param>
    /// <returns>The file provider, or a null provider when the sink is off.</returns>
    public static ILoggerProvider BuildFileLogger(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        FileLogOptions options = services.GetRequiredService<IOptions<FileLogOptions>>().Value;

        if (!options.Enabled)
        {
            return NullLoggerProvider.Instance;
        }

        string contentRoot = services.GetRequiredService<IHostEnvironment>().ContentRootPath;

        // A relative log path is a shipped-tree path like the database, so it resolves against the
        // repository root rather than the project directory. A published bundle has no marker above
        // it, and LocateRepositoryRoot falls back to the content root there.
        string root = ContentPaths.LocateRepositoryRoot(contentRoot);

        return new FileLoggerProvider(
            options,
            options.ResolvePath(root),
            services.GetService<TimeProvider>());
    }

    /// <summary>Boots the world from the corpus and the stored overlay.</summary>
    /// <param name="options">Bound options.</param>
    /// <param name="environment">Host environment the content root comes from.</param>
    /// <param name="loggers">Logger factory for the boot phases.</param>
    /// <param name="areaStore">Stored area documents.</param>
    /// <param name="database">Database the boards, reports, and roster are read from.</param>
    /// <returns>The assembled world.</returns>
    public static MudWorld BuildWorld(
        ServerOptions options,
        IHostEnvironment environment,
        ILoggerFactory loggers,
        AreaStore areaStore,
        IDatabase database)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(loggers);
        ArgumentNullException.ThrowIfNull(areaStore);
        ArgumentNullException.ThrowIfNull(database);

        string root = ContentPaths.LocateRepositoryRoot(environment.ContentRootPath);

        WorldBootOptions boot = new()
        {
            AreasEnabled = options.AreasEnabled,
            AreasDirectory = ContentPaths.Resolve(options.AreasDirectory, root),
            AreasListPath = ContentPaths.Resolve(options.AreasListPath, root),
            LicensingHelpPath = ContentPaths.Resolve(options.LicensingHelpPath, root),
            ExtraHelpPath = string.IsNullOrEmpty(options.ExtraHelpPath)
                ? null
                : ContentPaths.Resolve(options.ExtraHelpPath, root),
            BoardsDirectory = ContentPaths.Resolve(options.BoardsDirectory, root),
        };

        return WorldBoot.Run(boot, areaStore, database, loggers).World;
    }

    /// <summary>Creates and migrates the SQLite database.</summary>
    /// <param name="options">Bound options.</param>
    /// <param name="environment">Host environment the content root comes from.</param>
    /// <param name="loggers">Logger factory for the ledger and seed notices.</param>
    /// <returns>The initialised database.</returns>
    public static SqliteDatabase BuildDatabase(
        ServerOptions options,
        IHostEnvironment environment,
        ILoggerFactory loggers)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(loggers);

        string root = ContentPaths.LocateRepositoryRoot(environment.ContentRootPath);
        SqliteDatabase database = new(ContentPaths.Resolve(options.DatabasePath, root));
        ILogger log = loggers.CreateLogger("RotMud.Server.Persistence");

        MigrationReport migrations = database.Initialize(
            MigrationCatalog.Load(ContentPaths.Resolve(options.MigrationsDirectory, root)),
            log);

        // One line for the ledger, before either boot phase reads a store, so an operator can see
        // the schema move without reading the store line below.
        log.LogInformation(
            "Migrations: {Applied} applied, {Pending} pending, at version {Version}.",
            migrations.Applied,
            migrations.Pending,
            migrations.Version);

        log.LogInformation(
            "Character store ready at {Path} (schema {Version}).",
            database.DatabasePath,
            migrations.Version);

        // A staff row an earlier snapshot seeded still accepts the password that snapshot carried
        // until somebody saves it. Say so at boot, because the alternative is a deployment nobody
        // notices is wide open.
        foreach (string name in SeedNotice.UntouchedStaff(database))
        {
            log.LogWarning(
                "The seeded staff account '{Name}' has not been changed since its snapshot ran. Set a "
                + "new password, or delete the row, before this server is reachable.",
                name);
        }

        return database;
    }

    /// <summary>Loads the ban list from the database.</summary>
    /// <param name="database">Database the list lives in.</param>
    /// <param name="loggers">Logger factory for the load line.</param>
    /// <returns>The loaded store.</returns>
    public static BanStore BuildBans(IDatabase database, ILoggerFactory loggers)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(loggers);

        BanStore store = new(database);
        int count = store.Load();

        loggers.CreateLogger("RotMud.Server.Persistence").LogInformation(
            "Ban list ready with {Records} records.",
            count);

        return store;
    }
}
