using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RotMud.Server.Hosting;

namespace RotMud.Tests.Unit;

/// <summary>
/// The file sink's filter: its own level is the floor, and an explicit Logging:LogLevel category
/// narrows it without the console's Default key dragging it down.
/// </summary>
/// <remarks>
/// The cases resolve the real logger factory over the real provider registration, so the filter
/// rules the composition adds are evaluated by the framework rather than inspected as a list.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FileLogFilterTests
{
    [Fact]
    public void TheFileSinkHonoursCategoryRulesAndItsOwnFloor()
    {
        IConfiguration configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["Logging:LogLevel:Default"] = "Warning",
            ["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning",
            ["Logging:LogLevel:Microsoft.AspNetCore.Routing"] = "Error",
            ["Logging:LogLevel:RotMud.Server.Loop"] = "Debug",
        });

        using ServiceProvider provider = BuildProvider(configuration);
        ILoggerFactory factory = provider.GetRequiredService<ILoggerFactory>();

        // The longer category rule wins over the shorter one the prefix also matches.
        ILogger routing = factory.CreateLogger("Microsoft.AspNetCore.Routing.EndpointMiddleware");
        Assert.False(routing.IsEnabled(LogLevel.Warning));
        Assert.True(routing.IsEnabled(LogLevel.Error));

        ILogger hosting = factory.CreateLogger("Microsoft.AspNetCore.Hosting.Diagnostics");
        Assert.False(hosting.IsEnabled(LogLevel.Information));
        Assert.True(hosting.IsEnabled(LogLevel.Warning));

        // A category below the file floor cannot lower it.
        ILogger loop = factory.CreateLogger("RotMud.Server.Loop.PulseLoop");
        Assert.False(loop.IsEnabled(LogLevel.Debug));
        Assert.True(loop.IsEnabled(LogLevel.Information));

        // Default is the console's base level, not a category, so the file floor stands in for it.
        ILogger commands = factory.CreateLogger("RotMud.Commands.Interp.CommandTable");
        Assert.True(commands.IsEnabled(LogLevel.Information));
        Assert.False(commands.IsEnabled(LogLevel.Debug));
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values)
    {
        values["Logging:File:Enabled"] = "true";
        values["Logging:File:Path"] = Path.Combine(Path.GetTempPath(), $"rotmud-filter-{Guid.NewGuid():N}.log");
        values["Logging:File:Level"] = "Information";

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static ServiceProvider BuildProvider(IConfiguration configuration)
    {
        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddOptions();
        services.AddSingleton<IHostEnvironment>(new FakeHostEnvironment());
        ServerComposition.AddFileLogging(services, configuration);

        return services.BuildServiceProvider();
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;

        public string ApplicationName { get; set; } = "RotMud.Tests";

        public string ContentRootPath { get; set; } = Path.GetTempPath();

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
