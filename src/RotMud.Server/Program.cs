using RotMud.Core.Domain;
using RotMud.IO.Area;
using RotMud.Server.Configuration;
using RotMud.Server.Loop;
using RotMud.Server.Net;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

ServerOptions options = new();
builder.Configuration.GetSection(ServerOptions.SectionName).Bind(options);
options.AllowedOrigins = builder.Configuration
    .GetSection($"{ServerOptions.SectionName}:Web:AllowedOrigins")
    .Get<string[]>() ?? [];
builder.Services.AddSingleton(options);

builder.Services.AddSingleton<SessionRegistry>();
builder.Services.AddSingleton<PromptWriter>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(sp => BuildWorld(options, builder.Environment, sp.GetRequiredService<ILoggerFactory>()));
builder.Services.AddSingleton(new LoginOptions { StartRoomVnum = options.StartRoomVnum });
builder.Services.AddSingleton<ILoginAuthenticator>(sp => options.AllowAnyLogin
    ? ActivatorUtilities.CreateInstance<DevelopmentAuthenticator>(sp)
    : new RejectingAuthenticator());
builder.Services.AddSingleton<LoginFlow>();
builder.Services.AddSingleton<ICommandExecutor, PlaceholderCommandExecutor>();
builder.Services.AddSingleton<DescriptorRouter>();

builder.Services.AddSingleton(sp =>
{
    SessionRegistry registry = sp.GetRequiredService<SessionRegistry>();
    PromptWriter writer = sp.GetRequiredService<PromptWriter>();
    DescriptorRouter router = sp.GetRequiredService<DescriptorRouter>();
    ILogger<GameLoop> logger = sp.GetRequiredService<ILogger<GameLoop>>();

    return new GameLoop(
        sp.GetRequiredService<MudWorld>(),
        handlers: null,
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

if (options.AllowAnyLogin && !app.Environment.IsDevelopment())
{
    app.Logger.LogWarning(
        "RotMud:AllowAnyLogin is enabled outside Development; every login is accepted with a transient character.");
}

app.UseWebSockets();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapRotMudWebSocket();

app.MapGet("/healthz", (MudWorld world, SessionRegistry sessions) => Results.Json(new
{
    status = "ok",
    areas = world.Areas.Count,
    rooms = world.Rooms.Count,
    characters = world.Characters.Count,
    connections = sessions.Count,
}));

app.Run();

static MudWorld BuildWorld(ServerOptions options, IWebHostEnvironment environment, ILoggerFactory loggers)
{
    if (!options.AreasEnabled)
    {
        loggers.CreateLogger("RotMud.IO.Area").LogWarning(
            "RotMud:AreasEnabled is off; starting with an empty world.");
        return new MudWorld();
    }

    string root = LocateRepositoryRoot(environment.ContentRootPath);
    string directory = Resolve(options.AreasDirectory, root);
    string listPath = Resolve(options.AreasListPath, root);

    IReadOnlyList<AreaFile> files = File.Exists(listPath)
        ? AreaCorpusLoader.Load(listPath, directory)
        : AreaCorpusLoader.LoadDirectory(directory);

    MudWorld world = WorldAssembler.Assemble(files);

    loggers.CreateLogger("RotMud.IO.Area").LogInformation(
        "Loaded {Areas} areas, {Rooms} rooms, {Diagnostics} diagnostics.",
        world.Areas.Count,
        world.Rooms.Count,
        world.Diagnostics.Count);

    return world;
}

static string Resolve(string path, string root) => Path.IsPathRooted(path) ? path : Path.Combine(root, path);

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
