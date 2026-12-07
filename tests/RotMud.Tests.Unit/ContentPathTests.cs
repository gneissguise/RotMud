using RotMud.Server.Configuration;

namespace RotMud.Tests.Unit;

/// <summary>
/// The path resolver: a configured path is relative to the content root unless it is already
/// absolute, and the repository root is the directory holding the solution marker.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ContentPathTests
{
    [Fact]
    public void Resolve_JoinsARelativePathOntoTheRoot()
    {
        Assert.Equal(
            "/srv/rotmud/content/data/rotmud.db",
            ContentPaths.Resolve("content/data/rotmud.db", "/srv/rotmud"));
    }

    [Fact]
    public void Resolve_KeepsAnAbsolutePath()
    {
        Assert.Equal("/var/db/rotmud.db", ContentPaths.Resolve("/var/db/rotmud.db", "/srv/rotmud"));
    }

    [Fact]
    public void LocateRepositoryRoot_FindsTheDirectoryHoldingTheSolutionMarker()
    {
        string root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

        Assert.True(File.Exists(Path.Combine(root, "RotMud.slnx")), $"Expected RotMud.slnx under {root}.");
    }
}
