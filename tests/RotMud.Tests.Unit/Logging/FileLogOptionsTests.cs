using RotMud.Server.Logging;

namespace RotMud.Tests.Unit;

/// <summary>
/// The file sink's default path, and how a relative one is joined to the root the caller supplies.
/// </summary>
/// <remarks>
/// The root itself is chosen in <c>HostBuilders.BuildFileLogger</c>, which resolves it the way the
/// other shipped paths do. These cases pin the default and the join, so neither can drift back to
/// a directory outside <c>content/</c> without a failure here.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FileLogOptionsTests
{
    [Fact]
    public void TheDefaultPathLivesUnderContentLogs()
    {
        FileLogOptions options = new();

        Assert.Equal("content/logs/rotmud.log", options.Path);
        Assert.False(options.Enabled);
    }

    [Fact]
    public void ResolvePath_JoinsARelativePathOntoTheRoot()
    {
        FileLogOptions options = new() { Path = "content/logs/rotmud.log" };

        Assert.Equal(
            Path.Combine("/srv/rotmud", "content", "logs", "rotmud.log"),
            options.ResolvePath("/srv/rotmud"));
    }

    [Fact]
    public void ResolvePath_KeepsAnAbsolutePath()
    {
        FileLogOptions options = new() { Path = "/var/log/rotmud.log" };

        Assert.Equal("/var/log/rotmud.log", options.ResolvePath("/srv/rotmud"));
    }
}
