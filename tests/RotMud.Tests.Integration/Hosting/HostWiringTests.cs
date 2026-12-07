using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using RotMud.Server.Boot;
using RotMud.Server.Configuration;
using RotMud.Server.Logging;

namespace RotMud.Tests.Integration;

/// <summary>
/// The shipped settings agree with the binder: the file in the tree is the one a deployment reads.
/// </summary>
/// <remarks>
/// The binder answers from memory in <c>ConfigurationTests</c> and the graph validates in
/// <c>CompositionTests</c>, both in the unit project. What is left here reads
/// <c>src/RotMud.Server/appsettings.json</c> from the tree, which is the line between a unit case and
/// a probe: a compiled default is only the deployment's default if the file agrees with it.
/// </remarks>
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
        Assert.Equal("content/area", options.AreasDirectory);
        Assert.Equal("content/area/area.lst", options.AreasListPath);
        Assert.Equal("content/licensing.are", options.LicensingHelpPath);
        Assert.False(options.AllowAnyLogin);
        Assert.Equal("content/data/rotmud.db", options.DatabasePath);
        Assert.Equal(3001, options.StartRoomVnum);
        Assert.Empty(options.AllowedOrigins);

        // The opt-in log file ships under content/ and stays off, so a deployment that never
        // touches it still writes only the database.
        Assert.Equal("content/logs/rotmud.log", configuration[$"{FileLogOptions.SectionName}:Path"]);
        Assert.False(bool.Parse(configuration[$"{FileLogOptions.SectionName}:Enabled"]!));
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = "RotMud.Tests";

        public string ContentRootPath { get; set; } = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
