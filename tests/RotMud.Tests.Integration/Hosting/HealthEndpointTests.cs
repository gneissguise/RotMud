using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using RotMud.Core.Domain;
using RotMud.Server.Hosting;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The health payload: the loop's counts beside the store's, as a deployment's probe reads them.
/// </summary>
/// <remarks>
/// The handler is called directly rather than over a socket, because the question is the document it
/// writes. A stored count needs a database, which is why this is a probe: the loop's half is built
/// from a <see cref="ServerMetrics"/> snapshot and would answer the same in the unit suite.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class HealthEndpointTests
{
    [Fact]
    public async Task AnswersTheStoreCountBesideTheLoopCounts()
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

    [Fact]
    public async Task ReportsWhatTheLoopLastPublished()
    {
        using TempDatabase database = new();
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));

        CharacterRepository repository = database.CreateRepository();
        ServerMetrics metrics = new();
        metrics.Publish(world, new SessionRegistry());

        IResult result = await ServerEndpoints.HealthAsync(metrics, repository);

        JsonElement json = await ReadJsonAsync(result);

        Assert.Equal(2, json.GetProperty("rooms").GetInt32());
        Assert.Equal(1, json.GetProperty("areas").GetInt32());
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
}
