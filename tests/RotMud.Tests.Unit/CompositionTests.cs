using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RotMud.Core.Domain;
using RotMud.Server.Hosting;
using RotMud.Server.Loop;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

/// <summary>
/// The composition root, assembled with nothing behind it: the service graph has to validate, and the
/// metrics a request thread reads have to be built from the world rather than from a live walk.
/// </summary>
/// <remarks>
/// The host itself is not started. A validated <see cref="ServiceProvider"/> is the strong statement
/// about the graph, because it resolves every registration's constructor on the way out, so a
/// missing dependency fails here instead of at the first login on a running server. What needs a
/// database, an endpoint, or the shipped settings file lives with the probes that can supply one.
/// </remarks>
[Trait("Suite", "Unit")]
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
        Assert.NotNull(provider.GetRequiredService<GameLoop>());
        Assert.NotNull(provider.GetRequiredService<SessionRegistry>());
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

        public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
