using Microsoft.Extensions.Configuration;
using RotMud.Server.Boot;
using RotMud.Scripting.Client;
using RotMud.Server.Configuration;

namespace RotMud.Tests.Unit;

/// <summary>
/// The option binder: which keys reach <see cref="ServerOptions"/> and what an unset key means.
/// </summary>
/// <remarks>
/// These cases bind a configuration built in memory, so the subject is the binder rather than the
/// deployment. The shipped <c>appsettings.json</c> agreeing with the same binder is a probe, because
/// it has to read a file from the tree.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ConfigurationTests
{
    [Fact]
    public void BindOptions_ReadsTheSectionAndTheOriginList()
    {
        IConfiguration configuration = Configuration(
            ("RotMud:AreasEnabled", "false"),
            ("RotMud:DatabasePath", "/tmp/test.db"),
            ("RotMud:StartRoomVnum", "4242"),
            ("RotMud:MetricsEnabled", "false"),
            ("RotMud:ReuseDevelopmentCharacters", "true"),
            ("RotMud:TestControl:Enabled", "true"),
            ("RotMud:TestControl:Token", "secret"),
            ("RotMud:Web:AllowedOrigins:0", "https://example.test"),
            ("RotMud:Web:AllowedOrigins:1", "https://other.test"));

        ServerOptions options = HostBuilders.BindOptions(configuration);

        Assert.False(options.AreasEnabled);
        Assert.Equal("/tmp/test.db", options.DatabasePath);
        Assert.Equal(4242, options.StartRoomVnum);
        Assert.False(options.MetricsEnabled);
        Assert.True(options.ReuseDevelopmentCharacters);
        Assert.True(options.TestControl.Enabled);
        Assert.Equal("secret", options.TestControl.Token);
        Assert.Equal(["https://example.test", "https://other.test"], options.AllowedOrigins);
    }

    [Fact]
    public void BindOptions_KeepsTheCompiledDefaultsForAnEmptyConfiguration()
    {
        ServerOptions options = HostBuilders.BindOptions(Configuration());

        // The same five answers the shipped file gives, read here without the file, so a changed
        // default is caught even on a machine whose appsettings.json is not the one in the tree.
        Assert.True(options.AreasEnabled);
        Assert.Equal("rot14-src/area", options.AreasDirectory);
        Assert.Equal("rot14-src/area/area.lst", options.AreasListPath);
        Assert.Equal("content/licensing.are", options.LicensingHelpPath);
        Assert.Equal("data/rotmud.db", options.DatabasePath);
        Assert.Equal(3001, options.StartRoomVnum);
        Assert.False(options.AllowAnyLogin);
        Assert.False(options.ReuseDevelopmentCharacters);
        Assert.True(options.MetricsEnabled);
        Assert.False(options.TestControl.Enabled);
        Assert.Equal("", options.TestControl.Token);
        Assert.Empty(options.AllowedOrigins);
    }

    [Fact]
    public void BindOptions_ReadsABooleanThatIsSpelledInEitherCase()
    {
        ServerOptions options = HostBuilders.BindOptions(Configuration(("RotMud:AreasEnabled", "True")));

        Assert.True(options.AreasEnabled);
    }


    [Fact]
    public void BindOptions_ReadsTheScriptingSidecarSettings()
    {
        IConfiguration configuration = Configuration(
            ("RotMud:Scripting:Mode", "Sidecar"),
            ("RotMud:Scripting:Sidecar:Host", "127.0.0.2"),
            ("RotMud:Scripting:Sidecar:Port", "4242"),
            ("RotMud:Scripting:Sidecar:Token", "secret"),
            ("RotMud:Scripting:Sidecar:Timeout", "00:00:07"),
            ("RotMud:Scripting:Sidecar:MaxRequestChars", "1024"));

        ServerOptions options = HostBuilders.BindOptions(configuration);

        Assert.Equal(ScriptingMode.Sidecar, options.Scripting.Mode);
        Assert.Equal("127.0.0.2", options.Scripting.Sidecar.Host);
        Assert.Equal(4242, options.Scripting.Sidecar.Port);
        Assert.Equal("secret", options.Scripting.Sidecar.Token);
        Assert.Equal(TimeSpan.FromSeconds(7), options.Scripting.Sidecar.Timeout);
        Assert.Equal(1024, options.Scripting.Sidecar.MaxRequestChars);
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(setting => setting.Key, setting => (string?)setting.Value))
            .Build();
}
