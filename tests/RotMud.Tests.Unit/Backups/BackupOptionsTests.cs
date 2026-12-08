using RotMud.Server.Backups;

namespace RotMud.Tests.Unit;

/// <summary>The documented defaults, so a shipped settings change cannot quietly move the schedule.</summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class BackupOptionsTests
{
    [Fact]
    public void TheDefaultsAreTheNightlyNineUtcBackup()
    {
        BackupOptions options = new();

        Assert.True(options.Enabled);
        Assert.Equal(BackupFrequency.Daily, options.Frequency);
        Assert.Equal("09:00", options.TimeOfDayUtc);
        Assert.Equal(new TimeOnly(9, 0), options.ResolveTimeOfDay());
        Assert.Equal(1440, options.IntervalMinutes);
        Assert.Equal(BackupRetention.Count, options.Retention);
        Assert.Equal(14, options.RetentionCount);
        Assert.Equal(14, options.RetentionDays);
        Assert.Empty(options.Directory);
    }

    [Fact]
    public void AnEmptyDirectoryMeansTheDatabaseDirectory()
    {
        BackupOptions options = new();
        string database = Path.Combine(Path.GetTempPath(), "rotmud", "content", "data", "rotmud.db");

        Assert.Equal(Path.Combine(Path.GetTempPath(), "rotmud", "content", "data"), options.ResolveDirectory(database, "/repo"));
    }

    [Fact]
    public void ARelativeDirectoryResolvesAgainstTheRoot()
    {
        BackupOptions options = new() { Directory = "backups" };

        Assert.Equal(Path.Combine("/repo", "backups"), options.ResolveDirectory("/repo/content/data/rotmud.db", "/repo"));
    }

    [Fact]
    public void AnAbsoluteDirectoryIsUsedAsGiven()
    {
        BackupOptions options = new() { Directory = "/var/backups/rotmud" };

        Assert.Equal("/var/backups/rotmud", options.ResolveDirectory("/opt/rotmud/content/data/rotmud.db", "/opt/rotmud"));
    }

    [Fact]
    public void RetentionValuesAreClampedSoAPruneCannotDeleteTheHistory()
    {
        BackupOptions options = new() { RetentionCount = 0, RetentionDays = -1 };

        options.ClampedRetention();

        Assert.Equal(1, options.RetentionCount);
        Assert.Equal(1, options.RetentionDays);
    }
}
