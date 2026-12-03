using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RotMud.Commands.Interp;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Scripting.MobProg;
using RotMud.Server.Boot;
using RotMud.Server.Configuration;
using RotMud.Server.Logging;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Net.Routing;
using RotMud.Server.Persistence;
using RotMud.Server.Repl;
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

        // Logging goes to the console, which is the only sink a container needs and the one its
        // log driver collects. The file sink is opt-in: an operator who wants the shutdown trail
        // after the terminal has scrolled sets Logging:File:Enabled, and the process then writes
        // exactly one extra path. Both the provider and its level are resolved through DI rather
        // than at builder time, because a test host merges its own configuration after the
        // builder is created and must be able to switch the sink either way.
        services.Configure<FileLogOptions>(configuration.GetSection(FileLogOptions.SectionName));
        services.AddSingleton<ILoggerProvider>(sp => HostBuilders.BuildFileLogger(sp));

        // A provider-specific rule makes Logging:File:Level a floor for this sink alone, so the
        // file can be more verbose than the console. Category rules under Logging:LogLevel still
        // narrow both.
        services.AddOptions<LoggerFilterOptions>()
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
        services.AddSingleton<ICharacterRegistrar, CharacterRegistrar>();
        services.AddSingleton<Pager>();
        services.AddSingleton<IPager>(sp => sp.GetRequiredService<Pager>());
        services.AddSingleton<PasswordFlow>();
        services.AddSingleton<IPasswordGate>(sp => sp.GetRequiredService<PasswordFlow>());

        // The loopback C# session. Each client logs in with an immortal account, gets its own
        // ScriptHost over the one world, and its Announce global reaches the staff channel through
        // the wiznet broadcaster, because this is the only layer that can see both. The
        // development account is a transient character in Development, and it is inert everywhere
        // else.
        services.AddSingleton(sp => sp.GetRequiredService<ServerOptions>().Repl);
        services.AddSingleton(sp => new DevelopmentAdmin(
            sp.GetRequiredService<MudWorld>(),
            sp.GetRequiredService<ServerOptions>().StartRoomVnum,
            sp.GetRequiredService<ServerOptions>().AdminPassword,
            environment.IsDevelopment()));
        services.AddSingleton(sp => new ReplLogin(
            sp.GetRequiredService<ILoginAuthenticator>(),
            sp.GetRequiredService<MudWorld>(),
            sp.GetRequiredService<SessionRegistry>(),
            sp.GetRequiredService<DevelopmentAdmin>(),
            sp.GetRequiredService<ReplOptions>(),
            sp.GetRequiredService<ILogger<ReplLogin>>()));
        services.AddSingleton(sp => new ReplServer(
            operatorCharacter => ScriptSessions.Create(
                sp.GetRequiredService<MudWorld>(),
                sp.GetRequiredService<ICommandSink>(),
                operatorCharacter),
            sp.GetRequiredService<ReplLogin>(),
            sp.GetRequiredService<ReplOptions>(),
            sp.GetRequiredService<ILogger<ReplServer>>()));
        services.AddHostedService<ReplService>();

        // eval reaches the same kind of session from inside the game, one per character, and
        // queues its submission on the pulse loop rather than running it inside the dispatch.
        services.AddSingleton<IScriptEvaluator, EvalConsole>();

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
        services.AddSingleton<IPulseHandler, AutosaveHandler>();
        services.AddSingleton<ILoginAuthenticator>(sp => sp.GetRequiredService<ServerOptions>().AllowAnyLogin
            ? ActivatorUtilities.CreateInstance<DevelopmentAuthenticator>(sp)
            : ActivatorUtilities.CreateInstance<PersistentAuthenticator>(sp));
        services.AddSingleton<LoginFlow>();
        services.AddSingleton<ILoginGate>(sp => sp.GetRequiredService<LoginFlow>());
        services.AddSingleton<Interpreter>();
        services.AddSingleton<ICommandSink, SessionCommandSink>();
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
                clock: sp.GetRequiredService<TimeProvider>());
        });

        services.AddHostedService<PulseLoopService>();
    }
}
