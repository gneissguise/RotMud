using RotMud.Server.Backups;

namespace RotMud.Tests.Unit;

/// <summary>
/// The backup file names and the schedule arithmetic: what an operator finds in the directory and when
/// the worker writes the next file.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class BackupScheduleTests
{
    private static DateTimeOffset At(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public void TheDailyNameIsTheDateAndTheExtension()
    {
        Assert.Equal("rotmud-20261208.db", BackupSchedule.DailyName(new DateOnly(2026, 12, 8)));
        Assert.Equal("rotmud-20260101.db", BackupSchedule.DailyName(new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void TheTimedNameCarriesTheMoment()
    {
        Assert.Equal("rotmud-20261208-090000.db", BackupSchedule.TimedName(At(2026, 12, 8, 9, 0)));
    }

    [Theory]
    [InlineData("rotmud-20261208.db", true)]
    [InlineData("rotmud-20261208-090000.db", true)]
    [InlineData("rotmud.db", false)]
    [InlineData("rotmud.db-wal", false)]
    [InlineData("rotmud.db-shm", false)]
    [InlineData("rotmud-before-restore-20261208-090000.db", false)]
    [InlineData("something-else.db", false)]
    [InlineData("rotmud-.db", false)]
    public void OnlyBackupsCountAsBackups(string fileName, bool expected) =>
        Assert.Equal(expected, BackupSchedule.IsBackupName(fileName));

    [Fact]
    public void ASameDayBackupSortsAfterTheFirstOneOfTheDay()
    {
        string morning = BackupSchedule.SortKey("rotmud-20261208.db");
        string evening = BackupSchedule.SortKey("rotmud-20261208-182121.db");
        string yesterday = BackupSchedule.SortKey("rotmud-20261207.db");

        Assert.True(string.CompareOrdinal(evening, morning) > 0);
        Assert.True(string.CompareOrdinal(morning, yesterday) > 0);
    }

    [Fact]
    public void TheDailyScheduleWaitsForTheConfiguredTimeToday()
    {
        BackupOptions options = new();

        DateTimeOffset next = BackupSchedule.Next(options, At(2026, 12, 8, 8, 30));

        Assert.Equal(At(2026, 12, 8, 9, 0), next);
    }

    [Fact]
    public void TheDailyScheduleRollsToTomorrowOnceTheTimeHasPassed()
    {
        BackupOptions options = new() { TimeOfDayUtc = "09:00" };

        Assert.Equal(At(2026, 12, 9, 9, 0), BackupSchedule.Next(options, At(2026, 12, 8, 9, 0)));
        Assert.Equal(At(2026, 12, 9, 9, 0), BackupSchedule.Next(options, At(2026, 12, 8, 23, 59)));
    }

    [Fact]
    public void TheConfiguredTimeIsHonoured()
    {
        BackupOptions options = new() { TimeOfDayUtc = "23:45" };

        Assert.Equal(At(2026, 12, 8, 23, 45), BackupSchedule.Next(options, At(2026, 12, 8, 12, 0)));
    }

    [Fact]
    public void AnUnparseableTimeFallsBackToNineUtc()
    {
        BackupOptions options = new() { TimeOfDayUtc = "9am" };

        Assert.Equal(BackupOptions.DefaultTimeOfDay, options.ResolveTimeOfDay());
        Assert.Equal(At(2026, 12, 8, 9, 0), BackupSchedule.Next(options, At(2026, 12, 8, 1, 0)));
    }

    [Fact]
    public void TheIntervalScheduleCountsFromNow()
    {
        BackupOptions options = new() { Frequency = BackupFrequency.Interval, IntervalMinutes = 90 };

        Assert.Equal(At(2026, 12, 8, 10, 0), BackupSchedule.Next(options, At(2026, 12, 8, 8, 30)));
    }

    [Fact]
    public void AnIntervalOfZeroStillWaitsAMinute()
    {
        BackupOptions options = new() { Frequency = BackupFrequency.Interval, IntervalMinutes = 0 };

        Assert.Equal(At(2026, 12, 8, 8, 31), BackupSchedule.Next(options, At(2026, 12, 8, 8, 30)));
    }

    [Fact]
    public void TheDelayToTheNextRunIsAlwaysPositive()
    {
        Assert.Equal(TimeSpan.FromMinutes(30), SqliteBackup.DelayUntilNext(new BackupOptions(), At(2026, 12, 8, 8, 30)));
        Assert.True(SqliteBackup.DelayUntilNext(new BackupOptions { Frequency = BackupFrequency.Interval, IntervalMinutes = -5 }, At(2026, 12, 8, 8, 30)) > TimeSpan.Zero);
    }

    [Fact]
    public void ADestinationUsesTheDateAndAvoidsAnExistingFile()
    {
        using TempDirectory root = new();
        DateTimeOffset at = At(2026, 12, 8, 9, 0);

        string first = BackupSchedule.NextDestination(root.Path, at);
        Assert.Equal(Path.Combine(root.Path, "rotmud-20261208.db"), first);

        File.WriteAllText(first, string.Empty);
        string second = BackupSchedule.NextDestination(root.Path, at);
        Assert.Equal(Path.Combine(root.Path, "rotmud-20261208-090000.db"), second);

        File.WriteAllText(second, string.Empty);
        Assert.Equal(Path.Combine(root.Path, "rotmud-20261208-090000-2.db"), BackupSchedule.NextDestination(root.Path, at));
    }
}
