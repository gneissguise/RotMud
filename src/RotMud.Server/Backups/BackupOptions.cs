namespace RotMud.Server.Backups;

/// <summary>How often the scheduled backup runs.</summary>
public enum BackupFrequency
{
    /// <summary>Once a day, at <see cref="BackupOptions.TimeOfDayUtc"/>.</summary>
    Daily,

    /// <summary>Every <see cref="BackupOptions.IntervalMinutes"/> minutes.</summary>
    Interval,
}

/// <summary>Which backups a prune keeps.</summary>
public enum BackupRetention
{
    /// <summary>Keep the newest <see cref="BackupOptions.RetentionCount"/> files.</summary>
    Count,

    /// <summary>Keep every file newer than <see cref="BackupOptions.RetentionDays"/> days.</summary>
    Age,

    /// <summary>Apply both rules, so a burst of backups cannot outrun either limit.</summary>
    Both,
}

/// <summary>Options bound from the <c>RotMud:Backup</c> section.</summary>
/// <remarks>
/// The defaults are the ones the release documents: one backup a day at 09:00 UTC, next to the
/// database, keeping the newest fourteen. Every value can come from <c>appsettings.json</c> or from
/// the environment (<c>RotMud__Backup__TimeOfDayUtc</c>), which is how a deployment changes them
/// without editing a file inside the shipped tree.
/// </remarks>
public sealed class BackupOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "RotMud:Backup";

    /// <summary>The time the daily backup uses when the configuration names none.</summary>
    public static readonly TimeOnly DefaultTimeOfDay = new(9, 0);

    /// <summary>Whether the worker writes backups on a schedule.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Directory that receives backups. Empty means the directory holding the database, which is
    /// <c>content/data</c> for the shipped settings. Relative paths resolve against the repository
    /// root, like every other path in <c>ServerOptions</c>.
    /// </summary>
    public string Directory { get; set; } = string.Empty;

    /// <summary>How often the backup runs.</summary>
    public BackupFrequency Frequency { get; set; } = BackupFrequency.Daily;

    /// <summary>
    /// Time of day for <see cref="BackupFrequency.Daily"/>, in UTC, as <c>HH:mm</c>. The default,
    /// <c>09:00</c>, is 09:00 UTC.
    /// </summary>
    public string TimeOfDayUtc { get; set; } = "09:00";

    /// <summary>Minutes between backups when <see cref="Frequency"/> is <see cref="BackupFrequency.Interval"/>.</summary>
    public int IntervalMinutes { get; set; } = 1440;

    /// <summary>Which rule prunes old backups.</summary>
    public BackupRetention Retention { get; set; } = BackupRetention.Count;

    /// <summary>How many backup files <see cref="Retention"/> keeps when it counts.</summary>
    public int RetentionCount { get; set; } = 14;

    /// <summary>How many days of backups <see cref="Retention"/> keeps when it ages them out.</summary>
    public int RetentionDays { get; set; } = 14;

    /// <summary>Resolves <see cref="TimeOfDayUtc"/>, falling back to 09:00 when it does not parse.</summary>
    /// <returns>The time of day the scheduler should use.</returns>
    public TimeOnly ResolveTimeOfDay() =>
        TimeOnly.TryParseExact(TimeOfDayUtc, "HH:mm", out TimeOnly parsed) ? parsed : DefaultTimeOfDay;

    /// <summary>Resolves <see cref="Directory"/> against a database path.</summary>
    /// <param name="databasePath">Absolute path of the database.</param>
    /// <param name="root">Repository root for a relative directory.</param>
    /// <returns>Absolute directory that receives backups.</returns>
    public string ResolveDirectory(string databasePath, string root)
    {
        if (string.IsNullOrWhiteSpace(Directory))
        {
            return Path.GetDirectoryName(databasePath) ?? root;
        }

        return Path.IsPathRooted(Directory) ? Directory : Path.GetFullPath(Directory, root);
    }

    /// <summary>Clamps the retention values so a prune can never delete the only reminder that a backup ran.</summary>
    /// <returns>The retention rule to apply.</returns>
    public BackupRetention ClampedRetention()
    {
        RetentionCount = Math.Max(1, RetentionCount);
        RetentionDays = Math.Max(1, RetentionDays);
        return Retention;
    }
}
