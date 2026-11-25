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
/// The two things about the host that need a file or a database: the shipped settings agree with the
/// binder, and the health endpoint reports the stored count beside the loop's.
/// </summary>
/// <remarks>
/// The graph itself validates in <c>CompositionTests</c> and the binder answers from memory in
/// <c>ConfigurationTests</c>, both in the unit project. What is left here reads
/// <c>src/RotMud.Server/appsettings.json</c> from the tree or opens a temporary database, which is the
/// line between a unit case and a probe.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class HostWiringTests
{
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

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = "RotMud.Tests";

        public string ContentRootPath { get; set; } = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
