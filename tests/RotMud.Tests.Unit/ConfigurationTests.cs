using Microsoft.Extensions.Configuration;
using RotMud.Server.Boot;
using RotMud.Server.Scripting;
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
        Assert.Equal("content/area", options.AreasDirectory);
        Assert.Equal("content/area/area.lst", options.AreasListPath);
        Assert.Equal("content/licensing.are", options.LicensingHelpPath);
        Assert.Equal("content/data/rotmud.db", options.DatabasePath);
        Assert.Equal(3001, options.StartRoomVnum);
        Assert.False(options.AllowAnyLogin);
        Assert.False(options.ReuseDevelopmentCharacters);
        Assert.True(options.MetricsEnabled);
        Assert.False(options.TestControl.Enabled);
        Assert.Equal("", options.TestControl.Token);
        Assert.False(options.Repl.Enabled);
        Assert.Equal(4040, options.Repl.Port);
        Assert.Equal("", options.Repl.Token);
        Assert.Empty(options.AllowedOrigins);
    }

    [Fact]
    public void BindOptions_ReadsABooleanThatIsSpelledInEitherCase()
    {
        ServerOptions options = HostBuilders.BindOptions(Configuration(("RotMud:AreasEnabled", "True")));

        Assert.True(options.AreasEnabled);
    }


    [Fact]
    public void BindOptions_ReadsTheReplSettings()
    {
        IConfiguration configuration = Configuration(
            ("RotMud:Repl:Enabled", "true"),
            ("RotMud:Repl:Port", "4242"),
            ("RotMud:Repl:Token", "secret"),
            ("RotMud:Repl:Timeout", "00:00:07"),
            ("RotMud:Repl:MaxRequestChars", "1024"),
            ("RotMud:Scripting:Mode", "InProcess"));

        ServerOptions options = HostBuilders.BindOptions(configuration);

        Assert.True(options.Repl.Enabled);
        Assert.Equal(4242, options.Repl.Port);
        Assert.Equal("secret", options.Repl.Token);
        Assert.Equal(TimeSpan.FromSeconds(7), options.Repl.Timeout);
        Assert.Equal(1024, options.Repl.MaxRequestChars);
        Assert.Equal(ScriptingMode.InProcess, options.Scripting.Mode);
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(setting => setting.Key, setting => (string?)setting.Value))
            .Build();
}
