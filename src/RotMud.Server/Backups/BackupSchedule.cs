using System.Globalization;

namespace RotMud.Server.Backups;

/// <summary>Names and schedules for the files the backup writer produces.</summary>
/// <remarks>
/// The name carries the date rather than a counter so an operator can find the backup for a day
/// without a database, and so a copied directory stays sorted. The format is fixed:
/// <c>rotmud-YYYYMMDD.db</c>, with <c>rotmud-YYYYMMDD-HHMMSS.db</c> only when that day's file is
/// already taken, which happens when <see cref="BackupFrequency.Interval"/> runs more than once a day.
/// </remarks>
public static class BackupSchedule
{
    /// <summary>Prefix every backup file shares.</summary>
    public const string Prefix = "rotmud-";

    /// <summary>Extension every backup file shares.</summary>
    public const string Extension = ".db";

    /// <summary>The name a backup taken on <paramref name="day"/> uses.</summary>
    /// <param name="day">Day of the backup, in UTC.</param>
    /// <returns>The file name, for example <c>rotmud-20261208.db</c>.</returns>
    public static string DailyName(DateOnly day) =>
        Prefix + day.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + Extension;

    /// <summary>The name a second backup on the same day uses.</summary>
    /// <param name="at">Moment of the backup, in UTC.</param>
    /// <returns>The file name, for example <c>rotmud-20261208-090000.db</c>.</returns>
    public static string TimedName(DateTimeOffset at) =>
        Prefix + at.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + Extension;

    /// <summary>Prefix of the safety copy a restore writes before it overwrites anything.</summary>
    public const string SafetyPrefix = "rotmud-before-restore-";

    /// <summary>Whether a file name is one of this product's backups.</summary>
    /// <param name="fileName">Candidate name, without a directory.</param>
    /// <returns>
    /// True for <c>rotmud-*.db</c>, so the database and its WAL never match. The safety copy a restore
    /// writes is not a backup: counting it would let one restore push a real backup out of retention.
    /// </returns>
    public static bool IsBackupName(string fileName) =>
        fileName.StartsWith(Prefix, StringComparison.Ordinal)
        && fileName.EndsWith(Extension, StringComparison.Ordinal)
        && fileName.Length > Prefix.Length + Extension.Length
        && !fileName.StartsWith(SafetyPrefix, StringComparison.Ordinal);

    /// <summary>A key that orders backups by the moment they were taken.</summary>
    /// <param name="fileName">Name without a directory.</param>
    /// <returns>
    /// A string that sorts chronologically. The plain name would not: <c>rotmud-20261208.db</c> sorts
    /// after <c>rotmud-20261208-182121.db</c> because <c>.</c> follows <c>-</c>, which would make a
    /// count rule keep the morning copy over the evening one.
    /// </returns>
    public static string SortKey(string fileName)
    {
        string body = fileName;

        if (body.StartsWith(Prefix, StringComparison.Ordinal))
        {
            body = body[Prefix.Length..];
        }

        if (body.EndsWith(Extension, StringComparison.Ordinal))
        {
            body = body[..^Extension.Length];
        }

        string[] parts = body.Split('-', 3);

        string date = parts[0];
        string time = parts.Length > 1 ? parts[1] : "000000";
        string counter = parts.Length > 2 ? parts[2] : string.Empty;

        return date + "." + time + "." + counter;
    }

    /// <summary>The next moment the worker should write a backup.</summary>
    /// <param name="options">Bound options.</param>
    /// <param name="now">Current UTC time.</param>
    /// <returns>The first occurrence strictly after <paramref name="now"/>.</returns>
    public static DateTimeOffset Next(BackupOptions options, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(options);

        DateTimeOffset utcNow = now.ToUniversalTime();

        if (options.Frequency == BackupFrequency.Interval)
        {
            return utcNow.AddMinutes(Math.Max(1, options.IntervalMinutes));
        }

        TimeOnly time = options.ResolveTimeOfDay();
        DateTimeOffset candidate = new(utcNow.Date + time.ToTimeSpan(), TimeSpan.Zero);

        return candidate > utcNow ? candidate : candidate.AddDays(1);
    }

    /// <summary>The destination for a backup, avoiding a name that is already taken.</summary>
    /// <param name="directory">Directory that receives backups.</param>
    /// <param name="at">Moment of the backup, in UTC.</param>
    /// <returns>Absolute path that does not exist yet.</returns>
    public static string NextDestination(string directory, DateTimeOffset at)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        DateTimeOffset utc = at.ToUniversalTime();
        string daily = Path.Combine(directory, DailyName(DateOnly.FromDateTime(utc.UtcDateTime)));

        if (!File.Exists(daily))
        {
            return daily;
        }

        string timed = Path.Combine(directory, TimedName(utc));

        if (!File.Exists(timed))
        {
            return timed;
        }

        for (int suffix = 2; ; suffix++)
        {
            string candidate = Path.Combine(
                directory,
                Prefix + utc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + suffix + Extension);

            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }
    }
}
