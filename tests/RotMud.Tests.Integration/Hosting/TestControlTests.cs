using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using RotMud.Core.Domain;
using RotMud.Server.Hosting;
using RotMud.Server.Net;

namespace RotMud.Tests.Integration;

/// <summary>
/// The gated test-control surface over a real host: state, deterministic seeding, and a reset that
/// removes a transient player and the objects it carried and restores the boot counts.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class TestControlTests
{
    [Fact]
    public async Task ResetRemovesTransientPlayersAndObjectsAndRestoresTheBootCounts()
    {
        using TestControlServerFactory server = new();
        using HttpClient client = server.CreateClient();
        _ = client;

        MudWorld world = server.Services.GetRequiredService<MudWorld>();
        SessionRegistry sessions = server.Services.GetRequiredService<SessionRegistry>();
        TimeProvider clock = server.Services.GetRequiredService<TimeProvider>();
        CancellationToken token = TestContext.Current.CancellationToken;

        TestControlState initial = await WaitForPopulatedWorldAsync(world, sessions, clock, token);
        Assert.True(initial.Characters >= 1_000, $"the boot left only {initial.Characters} characters.");

        // Reset once before the probe: the boot generator is shared, while reset uses the fixed
        // test seed, so this is the canonical state the second reset must reproduce exactly.
        IResult firstReset = await TestControlEndpoints.ResetAsync(world, sessions, clock, token);
        TestControlState baseline = await ReadStateAsync(firstReset);

        Assert.Equal(initial.Areas, baseline.Areas);
        Assert.Equal(initial.Rooms, baseline.Rooms);
        Assert.Equal(initial.Characters, baseline.Characters);

        Room room = world.Rooms[0];
        Character transient = new(world.NewCharacterId(), "TransientProbe")
        {
            Level = 10,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };
        world.AddCharacter(transient);
        room.AddCharacter(transient);

        GameObject item = new(new ObjectData
        {
            Vnum = 9999,
            Name = "probe object",
            ShortDescription = "a probe object",
            Description = "",
        });
        world.AddGameObject(item);
        transient.AddCarried(item);

        DefaultHttpContext seedRequest = Request("{\"seed\":123}");
        IResult seeded = await TestControlEndpoints.SeedAsync(seedRequest.Request, world, clock, token);

        Assert.Equal(StatusCodes.Status204NoContent, await StatusCodeAsync(seeded));
        Assert.Equal(new Random(123).Next(), world.Generator.Next());

        IResult reset = await TestControlEndpoints.ResetAsync(world, sessions, clock, token);
        TestControlState after = await ReadStateAsync(reset);

        Assert.Equal(baseline.Areas, after.Areas);
        Assert.Equal(baseline.Rooms, after.Rooms);
        Assert.Equal(baseline.Characters, after.Characters);
        Assert.Equal(baseline.Objects, after.Objects);
        Assert.DoesNotContain(world.Characters, character => character.Name == "TransientProbe");
    }

    private static async Task<TestControlState> WaitForPopulatedWorldAsync(
        MudWorld world,
        SessionRegistry sessions,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        TestControlState state = default!;

        for (int attempt = 0; attempt < 40; attempt++)
        {
            IResult result = await TestControlEndpoints.StateAsync(world, sessions, clock, cancellationToken);
            state = await ReadStateAsync(result);

            if (state.Characters >= 1_000)
            {
                return state;
            }

            await Task.Delay(100, cancellationToken);
        }

        return state;
    }

    private static DefaultHttpContext Request(string body)
    {
        DefaultHttpContext context = new();
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return context;
    }

    private static async Task<TestControlState> ReadStateAsync(IResult result)
    {
        using ServiceProvider services = new ServiceCollection().AddLogging().AddOptions().BuildServiceProvider();
        DefaultHttpContext context = new() { RequestServices = services };
        context.Response.Body = new MemoryStream();

        await result.ExecuteAsync(context);
        context.Response.Body.Position = 0;

        using JsonDocument document = await JsonDocument.ParseAsync(context.Response.Body);
        JsonElement root = document.RootElement;

        return new TestControlState(
            root.GetProperty("areas").GetInt32(),
            root.GetProperty("rooms").GetInt32(),
            root.GetProperty("characters").GetInt32(),
            root.GetProperty("objects").GetInt32(),
            root.GetProperty("sessions").GetInt32());
    }

    private static async Task<int> StatusCodeAsync(IResult result)
    {
        using ServiceProvider services = new ServiceCollection().AddLogging().AddOptions().BuildServiceProvider();
        DefaultHttpContext context = new() { RequestServices = services };
        context.Response.Body = new MemoryStream();

        await result.ExecuteAsync(context);
        return context.Response.StatusCode;
    }

    private sealed class TestControlServerFactory : ProbeServerFactory
    {
        protected override void ConfigureSettings(Dictionary<string, string?> settings)
        {
            settings["RotMud:AreasEnabled"] = "true";
            settings["RotMud:AllowAnyLogin"] = "true";
            settings["RotMud:TestControl:Enabled"] = "true";
            settings["RotMud:TestControl:Token"] = "secret";
        }
    }
}
