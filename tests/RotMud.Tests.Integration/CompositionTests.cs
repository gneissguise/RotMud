using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using RotMud.Core.Domain;
using RotMud.Server.Boot;
using RotMud.Server.Configuration;
using RotMud.Server.Hosting;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The composition root, the configuration binder, and the path resolver, tested without a host.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class CompositionTests
{
    [Fact]
    public void ServerComposition_RegistersAServiceGraphThatValidates()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RotMud:AreasEnabled"] = "false",
                ["Logging:File:Enabled"] = "false",
            })
            .Build();

        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddOptions();
        services.AddSingleton<IHostEnvironment>(new FakeHostEnvironment());
        services.AddSingleton<IHostApplicationLifetime>(new FakeHostApplicationLifetime());

        ServerComposition.AddRotMudServer(services, configuration, new FakeHostEnvironment());

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        Assert.Same(configuration, provider.GetRequiredService<IConfiguration>());
    }

    [Fact]
    public void HostBuilders_BindOptions_ReadsTheSectionAndOrigins()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RotMud:AreasEnabled"] = "false",
                ["RotMud:DatabasePath"] = "/tmp/test.db",
                ["RotMud:StartRoomVnum"] = "4242",
                ["RotMud:Web:AllowedOrigins:0"] = "https://example.test",
                ["RotMud:Web:AllowedOrigins:1"] = "https://other.test",
            })
            .Build();

        ServerOptions options = HostBuilders.BindOptions(configuration);

        Assert.False(options.AreasEnabled);
        Assert.Equal("/tmp/test.db", options.DatabasePath);
        Assert.Equal(4242, options.StartRoomVnum);
        Assert.Equal(new[] { "https://example.test", "https://other.test" }, options.AllowedOrigins);
    }

    [Fact]
    public void HostBuilders_BindOptions_DefaultsMatchTheShippedSettings()
    {
        string root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);
        string path = Path.Combine(root, "src", "RotMud.Server", "appsettings.json");

        Assert.True(File.Exists(path), $"Expected the shipped settings at {path}.");

        IConfiguration configuration = new ConfigurationBuilder()
            .AddJsonFile(path)
            .Build();

        ServerOptions options = HostBuilders.BindOptions(configuration);

        Assert.True(options.AreasEnabled);
        Assert.Equal("ROT1_4Src/area", options.AreasDirectory);
        Assert.Equal("ROT1_4Src/area/area.lst", options.AreasListPath);
        Assert.Equal("content/licensing.are", options.LicensingHelpPath);
        Assert.False(options.AllowAnyLogin);
        Assert.Equal("data/rotmud.db", options.DatabasePath);
        Assert.Equal(3001, options.StartRoomVnum);
        Assert.Empty(options.AllowedOrigins);
    }

    [Fact]
    public void ContentPaths_Resolve_JoinsRelativeAndKeepsAbsolute()
    {
        Assert.Equal("/srv/rotmud/data/rotmud.db", ContentPaths.Resolve("data/rotmud.db", "/srv/rotmud"));
        Assert.Equal("/var/db/rotmud.db", ContentPaths.Resolve("/var/db/rotmud.db", "/srv/rotmud"));
    }

    [Fact]
    public void ContentPaths_LocateRepositoryRoot_FindsTheSolutionMarker()
    {
        string root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

        Assert.True(File.Exists(Path.Combine(root, "RotMud.slnx")), $"Expected RotMud.slnx under {root}.");
    }

    [Fact]
    public void HealthSnapshot_FromCarriesThePublishedCounts()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        SessionRegistry sessions = new();
        ServerMetrics metrics = new();
        metrics.Publish(world, sessions);

        HealthSnapshot snapshot = HealthSnapshot.From(metrics, storedCharacters: 7);

        Assert.Equal("ok", snapshot.Status);
        Assert.Equal(1, snapshot.Areas);
        Assert.Equal(1, snapshot.Rooms);
        Assert.Equal(0, snapshot.Characters);
        Assert.Equal(0, snapshot.Connections);
        Assert.Equal(7, snapshot.StoredCharacters);
    }

    [Fact]
    public async Task HealthEndpoint_AnswersTheStoreCountBesideTheLoopCounts()
    {
        using TempDatabase database = new();
        ServerMetrics metrics = new();
        CharacterRepository repository = database.CreateRepository();

        IResult result = await ServerEndpoints.HealthAsync(metrics, repository);

        JsonElement json = await ReadJsonAsync(result);

        Assert.Equal("ok", json.GetProperty("status").GetString());
        Assert.Equal(0, json.GetProperty("areas").GetInt32());
        Assert.Equal(0, json.GetProperty("rooms").GetInt32());
        Assert.Equal(0, json.GetProperty("characters").GetInt32());
        Assert.Equal(0, json.GetProperty("connections").GetInt32());
        Assert.Equal(0, json.GetProperty("storedCharacters").GetInt32());
    }

    private static async Task<JsonElement> ReadJsonAsync(IResult result)
    {
        using ServiceProvider services = new ServiceCollection().AddLogging().AddOptions().BuildServiceProvider();
        DefaultHttpContext context = new() { RequestServices = services };
        context.Response.Body = new MemoryStream();

        await result.ExecuteAsync(context);
        context.Response.Body.Position = 0;

        using JsonDocument document = await JsonDocument.ParseAsync(context.Response.Body);
        return document.RootElement.Clone();
    }

    private sealed class FakeHostApplicationLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => CancellationToken.None;

        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication()
        {
        }
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = "RotMud.Tests";

        public string ContentRootPath { get; set; } = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
