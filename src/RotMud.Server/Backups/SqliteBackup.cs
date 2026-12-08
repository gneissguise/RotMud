using System.Globalization;
using Microsoft.Data.Sqlite;

namespace RotMud.Server.Backups;

/// <summary>One backup file on disk.</summary>
/// <param name="Path">Absolute path.</param>
/// <param name="FileName">Name without a directory.</param>
/// <param name="Bytes">Size in bytes.</param>
/// <param name="WrittenUtc">Last write time, in UTC.</param>
public sealed record BackupFile(string Path, string FileName, long Bytes, DateTimeOffset WrittenUtc);

/// <summary>A backup or restore that cannot proceed, with a message meant for an operator.</summary>
public sealed class BackupException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Operator-facing reason.</param>
    public BackupException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Writes, lists, prunes, and restores the SQLite database with the online backup API.
/// </summary>
/// <remarks>
/// <para>
/// The backup API copies pages under a read lock, so a backup taken while the world runs is
/// consistent without stopping anything, and a WAL that has not been checkpointed is included. That
/// is why nothing here copies the file with <see cref="File.Copy(string, string)"/>: a plain copy of
/// a live database plus its side files is the mistake the runbook warns about.
/// </para>
/// <para>
/// A new backup is switched out of WAL mode before it is handed back, so it is one file that a
/// read-only tool or another machine can open without a <c>-wal</c> and a <c>-shm</c> beside it.
/// A restore copies pages into the live database rather than replacing the file, which keeps the
/// file's owner, mode, and inode, so a <c>rotmud</c>-owned database stays owned by <c>rotmud</c>.
/// </para>
/// </remarks>
public static class SqliteBackup
{
    /// <summary>Time from now until the scheduled backup.</summary>
    /// <param name="options">Bound options.</param>
    /// <param name="now">Current UTC time.</param>
    /// <returns>A positive delay.</returns>
    public static TimeSpan DelayUntilNext(BackupOptions options, DateTimeOffset now)
    {
        DateTimeOffset next = BackupSchedule.Next(options, now);
        TimeSpan delay = next - now.ToUniversalTime();
        return delay > TimeSpan.Zero ? delay : TimeSpan.FromMinutes(1);
    }

    /// <summary>Writes a consistent copy of the database.</summary>
    /// <param name="databasePath">Live database to read.</param>
    /// <param name="destination">File to write. Its directory is created when missing.</param>
    /// <returns>The backup that was written.</returns>
    /// <exception cref="BackupException">The source is missing, or the destination is the source.</exception>
    public static BackupFile Create(string databasePath, string destination)
    {
        string source = Path.GetFullPath(databasePath);
        string target = Path.GetFullPath(destination);

        if (!File.Exists(source))
        {
            throw new BackupException($"There is no database at {source}.");
        }

        if (string.Equals(source, target, StringComparison.Ordinal))
        {
            throw new BackupException("The backup destination is the database itself.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        using (SqliteConnection from = Open(source, SqliteOpenMode.ReadWrite))
        using (SqliteConnection to = Open(target, SqliteOpenMode.ReadWriteCreate))
        {
            from.BackupDatabase(to);
        }

        MakePortable(target);

        return Describe(target);
    }

    /// <summary>Replaces the live database with the contents of a backup.</summary>
    /// <param name="databasePath">Database to overwrite.</param>
    /// <param name="sourcePath">Backup to read.</param>
    /// <param name="newestVersion">Newest schema version this build ships.</param>
    /// <param name="now">Current UTC time, for the safety copy's name.</param>
    /// <param name="force">Whether to restore even though the WAL files say a process has the database open.</param>
    /// <returns>Path of the safety copy taken before the restore, or null when there was nothing to copy.</returns>
    /// <exception cref="BackupException">The source is unusable, or the database is open.</exception>
    /// <remarks>
    /// A lock probe cannot answer "is the server running". WAL allows one writer at a time, but an idle
    /// server holds no write transaction between saves, so a restore that tested for a lock would
    /// succeed against a live server and quietly rewrite the pages under it. The <c>-wal</c> and
    /// <c>-shm</c> files are the honest signal: SQLite keeps them while any connection is open and
    /// deletes them when the last one closes, which is why a cleanly stopped server has neither.
    /// </remarks>
    public static string? Restore(
        string databasePath,
        string sourcePath,
        int newestVersion,
        DateTimeOffset now,
        bool force = false)
    {
        string target = Path.GetFullPath(databasePath);
        string source = Path.GetFullPath(sourcePath);

        if (!File.Exists(source))
        {
            throw new BackupException($"There is no backup at {source}.");
        }

        if (string.Equals(source, target, StringComparison.Ordinal))
        {
            throw new BackupException("The backup to restore is the database itself.");
        }

        Validate(source, newestVersion);

        if (!force && (File.Exists(target + "-wal") || File.Exists(target + "-shm")))
        {
            throw new BackupException(
                $"{target} is open: its WAL files are present. Stop the server first, "
                + "or pass --force when nothing is running.");
        }

        bool existed = File.Exists(target);
        string? safety = null;

        using (SqliteConnection live = Open(target, SqliteOpenMode.ReadWriteCreate))
        {
            if (existed)
            {
                safety = Path.Combine(
                    Path.GetDirectoryName(target)!,
                    BackupSchedule.SafetyPrefix
                    + now.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
                    + BackupSchedule.Extension);

                using (SqliteConnection copy = Open(safety, SqliteOpenMode.ReadWriteCreate))
                {
                    live.BackupDatabase(copy);
                }

                MakePortable(safety);
            }
        }

        try
        {
            using SqliteConnection from = Open(source, SqliteOpenMode.ReadOnly);
            using SqliteConnection to = Open(target, SqliteOpenMode.ReadWrite);
            from.BackupDatabase(to);
        }
        catch (SqliteException exception)
        {
            throw new BackupException($"The restore did not complete: {exception.Message}");
        }

        return safety;
    }

    /// <summary>Lists the backups in a directory, newest first.</summary>
    /// <param name="directory">Directory to read.</param>
    /// <returns>The backups, or an empty list when the directory does not exist.</returns>
    public static IReadOnlyList<BackupFile> List(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        // Ordered by the date in the name, not by mtime: a file that was copied or restored keeps its
        // place in the series, and a same-day extra sorts after the day's first backup.
        return Directory
            .EnumerateFiles(directory, BackupSchedule.Prefix + "*" + BackupSchedule.Extension)
            .Where(path => BackupSchedule.IsBackupName(Path.GetFileName(path)))
            .Select(Describe)
            .OrderByDescending(file => BackupSchedule.SortKey(file.FileName), StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Deletes the backups a retention rule does not keep.</summary>
    /// <param name="directory">Directory to prune.</param>
    /// <param name="retention">Rule to apply.</param>
    /// <param name="keep">How many files the count rule keeps.</param>
    /// <param name="days">How many days the age rule keeps.</param>
    /// <param name="now">Current UTC time.</param>
    /// <returns>The files that were deleted.</returns>
    /// <remarks>
    /// The newest backup is never deleted by the age rule, so a server that was off for a month keeps
    /// the last copy it made instead of pruning itself down to nothing.
    /// </remarks>
    public static IReadOnlyList<BackupFile> Prune(
        string directory,
        BackupRetention retention,
        int keep,
        int days,
        DateTimeOffset now)
    {
        IReadOnlyList<BackupFile> files = List(directory);

        if (files.Count == 0)
        {
            return [];
        }

        int count = Math.Max(1, keep);
        TimeSpan age = TimeSpan.FromDays(Math.Max(1, days));
        List<BackupFile> removed = [];

        for (int index = 0; index < files.Count; index++)
        {
            BackupFile file = files[index];
            bool tooMany = index >= count;
            bool tooOld = now.ToUniversalTime() - file.WrittenUtc > age;

            bool drop = retention switch
            {
                BackupRetention.Count => tooMany,
                BackupRetention.Age => tooOld && index > 0,
                _ => (tooMany || tooOld) && index > 0,
            };

            if (!drop)
            {
                continue;
            }

            File.Delete(file.Path);
            removed.Add(file);
        }

        return removed;
    }

    /// <summary>Switches a copy out of WAL so it is one portable file.</summary>
    /// <param name="path">Database to convert.</param>
    private static void MakePortable(string path)
    {
        using SqliteConnection copy = Open(path, SqliteOpenMode.ReadWrite);
        using SqliteCommand journal = copy.CreateCommand();
        journal.CommandText = "PRAGMA journal_mode = DELETE;";
        journal.ExecuteScalar();
    }

    /// <summary>Describes one file.</summary>
    /// <param name="path">Path to read.</param>
    /// <returns>Its size and last write time.</returns>
    private static BackupFile Describe(string path)
    {
        FileInfo info = new(path);

        return new BackupFile(
            info.FullName,
            info.Name,
            info.Length,
            new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero));
    }

    /// <summary>Checks that a file can be restored before anything is written.</summary>
    /// <param name="source">Backup to check.</param>
    /// <param name="newestVersion">Newest schema version this build ships.</param>
    /// <exception cref="BackupException">The file is not a usable RotMud database.</exception>
    private static void Validate(string source, int newestVersion)
    {
        long version;

        try
        {
            using SqliteConnection connection = Open(source, SqliteOpenMode.ReadOnly);

            using (SqliteCommand check = connection.CreateCommand())
            {
                check.CommandText = "PRAGMA integrity_check;";

                if (check.ExecuteScalar() is not string result || !string.Equals(result, "ok", StringComparison.Ordinal))
                {
                    throw new BackupException($"{Path.GetFileName(source)} failed its integrity check.");
                }
            }

            using SqliteCommand ledger = connection.CreateCommand();
            ledger.CommandText = "SELECT MAX(version) FROM schema_migrations;";
            version = Convert.ToInt64(ledger.ExecuteScalar() ?? 0L, CultureInfo.InvariantCulture);
        }
        catch (SqliteException exception)
        {
            throw new BackupException(
                $"{Path.GetFileName(source)} is not a RotMud database ({exception.Message}).");
        }

        if (version > newestVersion)
        {
            throw new BackupException(
                $"{Path.GetFileName(source)} was written by a newer build (version {version}, this build ships {newestVersion}).");
        }
    }

    /// <summary>Opens one connection with pooling off, so a file is closed when its scope ends.</summary>
    /// <param name="path">Database file.</param>
    /// <param name="mode">How to open it.</param>
    /// <returns>An open connection. The caller owns it.</returns>
    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        SqliteConnection connection = new(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
        }.ToString());

        connection.Open();

        using SqliteCommand pragmas = connection.CreateCommand();
        pragmas.CommandText = "PRAGMA busy_timeout = 5000;";
        pragmas.ExecuteNonQuery();

        return connection;
    }
}
