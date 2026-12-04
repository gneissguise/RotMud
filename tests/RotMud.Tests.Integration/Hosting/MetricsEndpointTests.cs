using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RotMud.Core.Domain;
using RotMud.Server.Diagnostics;
using RotMud.Server.Loop;
using RotMud.Server.Net;

namespace RotMud.Tests.Integration;

/// <summary>
/// The Prometheus scrape endpoint: it is mapped by default, exposes only the RotMud meter and source,
/// and disappears when the option turns it off.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class MetricsEndpointTests
{
    [Fact]
    public async Task MetricsEndpointCarriesTheAppFamiliesAfterAPulseAndCommand()
    {
        using TempDatabase database = new();
        using MetricsServer server = new(database.Path, enabled: true);
        using HttpClient client = server.CreateClient();

        RotMudTelemetry telemetry = server.Services.GetRequiredService<RotMudTelemetry>();
        MudWorld world = new();
        GameLoop loop = new(world, telemetry: telemetry);
        loop.Step();

        SessionRegistry registry = server.Services.GetRequiredService<SessionRegistry>();
        ConnectionChannel channel = new();
        using DescriptorData session = new(1, channel, new OutboundBuffer(), "probe");
        registry.Add(session);

        Character secret = new(world.NewCharacterId(), "MetricsSecretName");
        world.AddCharacter(secret);

        DescriptorRouter router = DescriptorRouter.ForStages(
            registry,
            world,
            new NullSink(),
            areas: null,
            stages: [],
            telemetry: telemetry);
        router.Dispatch(channel, "look");

        string body = await client.GetStringAsync("/metrics", TestContext.Current.CancellationToken);

        Assert.Contains("rotmud_sessions_active", body, StringComparison.Ordinal);
        Assert.Contains("rotmud_pulse_count_total", body, StringComparison.Ordinal);
        Assert.Contains("rotmud_commands_total", body, StringComparison.Ordinal);
        Assert.DoesNotContain("MetricsSecretName", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MetricsEndpointIsAbsentWhenDisabled()
    {
        using TempDatabase database = new();
        using MetricsServer server = new(database.Path, enabled: false);
        using HttpClient client = server.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/metrics", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private sealed class MetricsServer(string databasePath, bool enabled) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Development);
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RotMud:AreasEnabled"] = "false",
                    ["RotMud:AllowAnyLogin"] = "true",
                    ["RotMud:DatabasePath"] = databasePath,
                    ["RotMud:MetricsEnabled"] = enabled ? "true" : "false",
                    ["Logging:File:Enabled"] = "false",
                });
            });
        }
    }
}
