using System.Globalization;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using RotMud.Commands.Interp;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Server.Backups;
using RotMud.Server.Boot;
using RotMud.Server.Configuration;
using RotMud.Server.Diagnostics;
using RotMud.Server.Logging;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Net.Routing;
using RotMud.Server.Persistence;
using RotMud.Server.Scripting;
using RotMud.Server.Security;

namespace RotMud.Server.Hosting;

/// <summary>
/// Registers the server's services on a host.
/// </summary>
/// <remarks>
/// <para>
/// Extracted from <c>Program.cs</c> so a test can build the container with
/// <see cref="ServiceProviderOptions.ValidateOnBuild"/> and
/// <see cref="ServiceProviderOptions.ValidateScopes"/> and so configuration binding has a named
/// entry point. Registration only: nothing here boots the world, opens the database, or binds a
/// socket.
/// </para>
/// <para>
/// The options singleton resolves <see cref="IConfiguration"/> from the provider rather than
/// capturing the configuration passed in, because a test host merges its own sources after the
/// builder is created.
/// </para>
/// </remarks>
public static class ServerComposition
{
    /// <summary>Adds the opt-in file log sink and its filter rules.</summary>
    /// <remarks>
    /// The file sink is opt-in: an operator who wants the shutdown trail after the terminal has
    /// scrolled sets <c>Logging:File:Enabled</c>, and the process then writes exactly one extra path.
    /// Both the provider and its level resolve through DI rather than at builder time, because a test
    /// host merges its own configuration after the builder is created and must be able to switch the
    /// sink either way.
    /// </remarks>
    /// <param name="services">Service collection.</param>
    /// <param name="configuration">Configuration the host will resolve.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static void AddFileLogging(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        // Bind the four settings explicitly. The configuration binder generator intercepts
        // Configure<TOptions>(IConfiguration) with a callsite interceptor, and the design-time
        // compilation cannot always match it for this file. These reads are AOT-safe and keep the
        // deferred timing: the action runs when the options are first resolved, after a test host
        // has merged its own configuration.
        services.Configure<FileLogOptions>(options => BindFileLogOptions(configuration, options));
        services.AddSingleton<ILoggerProvider>(HostBuilders.BuildFileLogger);

        // A provider-specific rule makes Logging:File:Level the default for this sink alone, so the
        // file can be more verbose than the console. Category rules under Logging:LogLevel still
        // narrow it: each explicit category becomes a provider rule at the stricter of the two
        // levels, because a rule with a provider name is selected ahead of the wildcard-provider
        // rule the same category would otherwise match. The Default key is the console's base
        // level rather than a category, so the sink's own floor stands in for it.
        services.AddOptions<LoggerFilterOptions>()
            .Configure<IOptions<FileLogOptions>>((filters, fileLog) =>
            {
                FileLogOptions options = fileLog.Value;

                if (!options.Enabled)
                {
                    return;
                }

                string provider = typeof(FileLoggerProvider).FullName!;

                filters.Rules.Add(new LoggerFilterRule(
                    provider,
                    categoryName: null,
                    options.Level,
                    filter: null));

                foreach (IConfigurationSection category in configuration.GetSection("Logging:LogLevel").GetChildren())
                {
                    if (string.Equals(category.Key, "Default", StringComparison.OrdinalIgnoreCase)
                        || !Enum.TryParse(category.Value, ignoreCase: true, out LogLevel level))
                    {
                        continue;
                    }

                    filters.Rules.Add(new LoggerFilterRule(
                        provider,
                        category.Key,
                        level > options.Level ? level : options.Level,
                        filter: null));
                }
            });
    }

    /// <summary>Adds the RotMud services.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="configuration">Configuration the host will resolve.</param>
    /// <param name="environment">Host environment.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static void AddRotMudServer(
        IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddSingleton(sp => HostBuilders.BindOptions(sp.GetRequiredService<IConfiguration>()));

        AddFileLogging(services, configuration);

        services.AddSingleton<SessionRegistry>();
        services.AddSingleton<IConnectionDirectory, SessionDirectory>();

        // The prompt reads the world for one thing: room_is_dark's sun phase, which is what %r
        // needs to agree with look about dusk.
        services.AddSingleton(sp => new PromptWriter(sp.GetRequiredService<MudWorld>()));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<Random>(sp =>
        {
            ServerOptions options = sp.GetRequiredService<ServerOptions>();
            return options.ParitySeed is int seed
                ? new ParityRandom(seed, options.ParityTracePath)
                : GameplayRandom.Shared;
        });
        services.AddSingleton(sp =>
        {
            MudWorld world = HostBuilders.BuildWorld(
                sp.GetRequiredService<ServerOptions>(),
                environment,
                sp.GetRequiredService<ILoggerFactory>(),
                sp.GetRequiredService<AreaStore>(),
                sp.GetRequiredService<IDatabase>());

            // Command contexts default to the world generator, so a parity run needs the
            // same seeded stream here as the pulse handlers receive.
            world.Generator = sp.GetRequiredService<Random>();
            return world;
        });
        services.AddSingleton<LoginOptions>();
        services.AddSingleton(sp => HostBuilders.BuildDatabase(
            sp.GetRequiredService<ServerOptions>(),
            environment,
            sp.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<CharacterRepository>();
        services.AddSingleton<CharacterSaver>();
        services.AddSingleton<CharacterDeleter>();
        services.AddSingleton<ServerMetrics>();
        services.AddSingleton<RotMudTelemetry>();
        services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics
                .AddMeter(RotMudTelemetry.MeterName)
                .AddPrometheusExporter())
            .WithTracing(tracing => tracing
                .AddSource(RotMudTelemetry.ActivitySourceName));
        services.AddSingleton<IServerControl, ServerControl>();
        services.AddSingleton<IDatabase>(sp => sp.GetRequiredService<SqliteDatabase>());
        services.AddSingleton(sp => HostBuilders.BuildBans(
            sp.GetRequiredService<IDatabase>(),
            sp.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IBanControl>(sp => sp.GetRequiredService<BanStore>());
        services.AddSingleton(sp => new BoardSaver(sp.GetRequiredService<IDatabase>()));

        // asave writes a row, not a file. The corpus is read-only ground truth and a container has
        // one writable path, so an edited area is kept in area_documents and laid over the loaded
        // corpus at boot. The saver only queues; AreaSaveWorker owns the write.
        services.AddSingleton<AreaStore>();
        services.AddSingleton<AreaSaver>();
        services.AddSingleton<IAreaSaver>(sp => sp.GetRequiredService<AreaSaver>());
        Argon2Options argonOptions = Argon2Options.Production;
        Argon2Options.ValidateProduction(argonOptions);
        services.AddSingleton(argonOptions);
        services.AddSingleton<IPasswordHasher>(sp => new Argon2idPasswordHasher(sp.GetRequiredService<Argon2Options>()));

        // The default password is hashed once here, so a login against an empty hash runs the same
        // Argon2id verification as a stored one and the plaintext never lives in the repository.
        services.AddSingleton(sp => new CharacterCredentialVerifier(
            sp.GetRequiredService<IPasswordHasher>(),
            sp.GetRequiredService<ServerOptions>().DefaultPassword));
        services.AddSingleton<ICharacterRegistrar, CharacterRegistrar>();
        services.AddSingleton<Pager>();
        services.AddSingleton<IPager>(sp => sp.GetRequiredService<Pager>());
        services.AddSingleton<PasswordFlow>();
        services.AddSingleton<IPasswordGate>(sp => sp.GetRequiredService<PasswordFlow>());

        // The evaluator seam is always present so the command layer can answer `eval`. The
        // interpreter has two modes: disabled, and in-process over the live world.
        services.AddSingleton(sp => sp.GetRequiredService<ServerOptions>().Scripting);
        services.AddSingleton<IScriptEvaluator>(sp =>
        {
            ServerScriptingOptions scripting = sp.GetRequiredService<ServerScriptingOptions>();
            MudWorld world = sp.GetRequiredService<MudWorld>();

            return scripting.Mode switch
            {
                ScriptingMode.InProcess => new InProcessScriptEvaluator(
                    world,
                    sp.GetRequiredService<ICommandSink>()),
                _ => new DisabledScriptEvaluator(world),
            };
        });

        // Shutdown drains the persistence queues, so the window has to cover writing every
        // snapshot a halt queued: a bounded queue of 512 rows at local SQLite speed is well
        // inside this, and a hung disk is abandoned rather than blocking the process forever.
        services.Configure<HostOptions>(host => host.ShutdownTimeout = TimeSpan.FromSeconds(30));

        // Kestrel's graceful stop waits for in-flight requests, and an upgraded WebSocket stays in
        // flight for the life of the connection. The sockets have to be asked to close before that
        // wait starts, not after the shutdown timeout has already expired.
        services.AddHostedService<SessionShutdownService>();
        services.AddHostedService<CharacterSaveWorker>();
        services.AddHostedService<CharacterDeleteWorker>();
        services.AddHostedService<BanSaveWorker>();
        services.AddHostedService<BoardSaveWorker>();
        services.AddHostedService<AreaSaveWorker>();

        // The backup schedule is part of the shipped defaults: one consistent copy a day at 09:00
        // UTC, beside the database. It uses the online backup API, so it needs no sqlite3 binary on
        // the host and no stop of the world, and RotMud:Backup:Enabled=false turns it off.
        services.AddHostedService(sp => new BackupWorker(
            sp.GetRequiredService<SqliteDatabase>(),
            sp.GetRequiredService<ServerOptions>().Backup,
            ContentPaths.LocateRepositoryRoot(sp.GetRequiredService<IHostEnvironment>().ContentRootPath),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<BackupWorker>>()));
        services.AddSingleton<IPulseHandler, AutosaveHandler>();
        services.AddSingleton<ILoginAuthenticator>(sp =>
        {
            ServerOptions options = sp.GetRequiredService<ServerOptions>();

            if (!options.AllowAnyLogin)
            {
                return new PersistentAuthenticator(
                    sp.GetRequiredService<CharacterRepository>(),
                    sp.GetRequiredService<CharacterCredentialVerifier>(),
                    sp.GetRequiredService<ILogger<PersistentAuthenticator>>());
            }

            bool reuse = options.ReuseDevelopmentCharacters
                && sp.GetRequiredService<IHostEnvironment>().IsDevelopment();

            return new DevelopmentAuthenticator(sp.GetRequiredService<TimeProvider>(), reuse);
        });
        services.AddSingleton<LoginFlow>();
        services.AddSingleton<ILoginGate>(sp => sp.GetRequiredService<LoginFlow>());
        services.AddSingleton<Interpreter>();
        services.AddSingleton<ICommandSink, SessionCommandSink>();

        // The admin REPL is off unless RotMud:Repl:Enabled is true, and it refuses to start
        // without a token. It shares the live world with the pulse loop rather than owning one.
        services.AddSingleton(sp => sp.GetRequiredService<ServerOptions>().Repl);
        services.AddSingleton<ReplListener>();
        services.AddHostedService<ReplHostedService>();
        services.AddSingleton<ICharacterArchive, CharacterArchive>();
        services.AddSingleton<ICommandExecutor, GameCommandExecutor>();
        services.AddSingleton<IPulseHandler, SessionHeartbeatHandler>();
        services.AddSingleton<IPulseHandler, AreaResetHandler>();
        services.AddSingleton<IPulseHandler, CombatHandler>();
        services.AddSingleton<IPulseHandler, TickHandler>();
        services.AddSingleton<IPulseHandler, MobileUpdateHandler>();
        services.AddSingleton<IPulseHandler, MusicHandler>();
        services.AddSingleton<IPulseHandler, AggressionHandler>();
        services.AddSingleton<DescriptorRouter>();

        services.AddSingleton(sp =>
        {
            SessionRegistry registry = sp.GetRequiredService<SessionRegistry>();
            PromptWriter writer = sp.GetRequiredService<PromptWriter>();
            DescriptorRouter router = sp.GetRequiredService<DescriptorRouter>();
            ILogger<GameLoop> logger = sp.GetRequiredService<ILogger<GameLoop>>();
            MudWorld world = sp.GetRequiredService<MudWorld>();
            ServerMetrics metrics = sp.GetRequiredService<ServerMetrics>();
            RotMudTelemetry telemetry = sp.GetRequiredService<RotMudTelemetry>();

            // One reporter for every tolerated fault: the loop's own hooks and anything a command
            // or a compiled MobProg reports through the world land in the same server log.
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
                countsPublished: () => metrics.Publish(world, registry),
                clock: sp.GetRequiredService<TimeProvider>(),
                telemetry: telemetry);
        });

        services.AddHostedService<PulseLoopService>();
    }

    private static void BindFileLogOptions(IConfiguration configuration, FileLogOptions options)
    {
        IConfigurationSection section = configuration.GetSection(FileLogOptions.SectionName);

        options.Enabled = ReadBool(section, nameof(FileLogOptions.Enabled), options.Enabled);
        options.Path = section[nameof(FileLogOptions.Path)] ?? options.Path;
        options.Level = ReadLevel(section, options.Level);
        options.QueueCapacity = ReadInt(section, nameof(FileLogOptions.QueueCapacity), options.QueueCapacity);
    }

    private static bool ReadBool(IConfigurationSection section, string key, bool fallback)
    {
        string? raw = section[key];

        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        return bool.TryParse(raw, out bool value)
            ? value
            : throw new InvalidOperationException($"{section.Path}:{key} must be true or false, not '{raw}'.");
    }

    private static int ReadInt(IConfigurationSection section, string key, int fallback)
    {
        string? raw = section[key];

        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : throw new InvalidOperationException($"{section.Path}:{key} must be an integer, not '{raw}'.");
    }

    private static LogLevel ReadLevel(IConfigurationSection section, LogLevel fallback)
    {
        string? raw = section[nameof(FileLogOptions.Level)];

        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        return Enum.TryParse(raw, ignoreCase: true, out LogLevel level)
            ? level
            : throw new InvalidOperationException(
                $"{section.Path}:{nameof(FileLogOptions.Level)} must name a log level, not '{raw}'.");
    }
}
