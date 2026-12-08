using Microsoft.Data.Sqlite;
using RotMud.Server.Backups;

namespace RotMud.Tests.Unit;

/// <summary>
/// The backup writer, the pruner, and the restore, exercised against real files: an online copy that is
/// portable, retention that never eats the newest file, and every refusal a restore can give.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SqliteBackupTests
{
    private static DateTimeOffset At(int year, int month, int day, int hour = 9) =>
        new(year, month, day, hour, 0, 0, TimeSpan.Zero);

    /// <summary>Creates a database with one table and one row, so a copy can be compared.</summary>
    private static string CreateDatabase(string directory, string name = "rotmud.db")
    {
        string path = Path.Combine(directory, name);

        using SqliteConnection connection = new($"Data Source={path}");
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();

        // A real database always carries the migration ledger, and a restore validates it, so the
        // fixture carries one too.
        command.CommandText =
            "CREATE TABLE probe (value TEXT);"
            + "INSERT INTO probe VALUES ('original');"
            + "CREATE TABLE schema_migrations (version INTEGER NOT NULL, name TEXT, checksum TEXT, applied_at TEXT, down_checksum TEXT);"
            + "INSERT INTO schema_migrations (version, name) VALUES (2, 'seed_characters');";
        command.ExecuteNonQuery();

        return path;
    }

    private static string ReadProbe(string path)
    {
        using SqliteConnection connection = new($"Data Source={path};Mode=ReadOnly");
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM probe LIMIT 1;";

        return (string)command.ExecuteScalar()!;
    }

    [Fact]
    public void ABackupHoldsWhatTheDatabaseHeld()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        string destination = Path.Combine(root.Path, "rotmud-20261208.db");

        BackupFile written = SqliteBackup.Create(database, destination);

        Assert.Equal(destination, written.Path);
        Assert.True(written.Bytes > 0);
        Assert.Equal("original", ReadProbe(destination));
    }

    [Fact]
    public void ABackupIsOnePortableFile()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        string destination = Path.Combine(root.Path, "rotmud-20261208.db");

        SqliteBackup.Create(database, destination);

        Assert.False(File.Exists(destination + "-wal"));
        Assert.False(File.Exists(destination + "-shm"));

        using SqliteConnection connection = new($"Data Source={destination};Mode=ReadOnly");
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode;";
        Assert.Equal("delete", (string)command.ExecuteScalar()!);
    }

    [Fact]
    public void ABackupOfAMissingDatabaseIsRefused()
    {
        using TempDirectory root = new();

        BackupException refused = Assert.Throws<BackupException>(
            () => SqliteBackup.Create(Path.Combine(root.Path, "absent.db"), Path.Combine(root.Path, "out.db")));

        Assert.Contains("no database", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABackupOverTheDatabaseItselfIsRefused()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);

        Assert.Throws<BackupException>(() => SqliteBackup.Create(database, database));
    }

    [Fact]
    public void TheListIsOrderedByWhenTheBackupWasTaken()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        SqliteBackup.Create(database, Path.Combine(root.Path, "rotmud-20261207.db"));
        SqliteBackup.Create(database, Path.Combine(root.Path, "rotmud-20261208.db"));
        SqliteBackup.Create(database, Path.Combine(root.Path, "rotmud-20261208-182121.db"));
        File.WriteAllText(Path.Combine(root.Path, "rotmud.db"), string.Empty);
        File.WriteAllText(Path.Combine(root.Path, "rotmud-before-restore-20261209-000000.db"), string.Empty);

        IReadOnlyList<BackupFile> files = SqliteBackup.List(root.Path);

        Assert.Equal(
            ["rotmud-20261208-182121.db", "rotmud-20261208.db", "rotmud-20261207.db"],
            files.Select(file => file.FileName));
    }

    [Fact]
    public void TheListOfAMissingDirectoryIsEmpty()
    {
        using TempDirectory root = new();

        Assert.Empty(SqliteBackup.List(Path.Combine(root.Path, "absent")));
    }

    [Fact]
    public void CountingKeepsTheNewest()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);

        foreach (string name in new[] { "rotmud-20261205.db", "rotmud-20261206.db", "rotmud-20261207.db", "rotmud-20261208.db" })
        {
            SqliteBackup.Create(database, Path.Combine(root.Path, name));
        }

        IReadOnlyList<BackupFile> removed = SqliteBackup.Prune(root.Path, BackupRetention.Count, 2, 14, At(2026, 12, 8));

        // The pruner walks newest first, so the removed list comes back in that order too.
        Assert.Equal(["rotmud-20261206.db", "rotmud-20261205.db"], removed.Select(file => file.FileName));
        Assert.Equal(
            ["rotmud-20261208.db", "rotmud-20261207.db"],
            SqliteBackup.List(root.Path).Select(file => file.FileName));
    }

    [Fact]
    public void AgeDeletesTheOldOnesAndNeverTheNewest()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);

        DateTimeOffset old = At(2026, 10, 1);

        foreach (string name in new[] { "rotmud-20260101.db", "rotmud-20260102.db", "rotmud-20260103.db" })
        {
            string path = Path.Combine(root.Path, name);
            SqliteBackup.Create(database, path);

            // The age rule reads the file's own timestamp, not the date in its name, so a copied file
            // is judged by when it was copied.
            File.SetLastWriteTimeUtc(path, old.UtcDateTime);
        }

        // Everything is older than a day, so only the newest survives the age rule.
        IReadOnlyList<BackupFile> removed = SqliteBackup.Prune(root.Path, BackupRetention.Age, 14, 1, At(2026, 12, 8));

        Assert.Equal(["rotmud-20260102.db", "rotmud-20260101.db"], removed.Select(file => file.FileName));
        Assert.Equal(["rotmud-20260103.db"], SqliteBackup.List(root.Path).Select(file => file.FileName));
    }

    [Fact]
    public void BothRulesApplyTogether()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);

        foreach (string name in new[] { "rotmud-20261205.db", "rotmud-20261206.db", "rotmud-20261207.db", "rotmud-20261208.db" })
        {
            SqliteBackup.Create(database, Path.Combine(root.Path, name));
        }

        DateTimeOffset old = At(2026, 10, 1);

        foreach (string name in new[] { "rotmud-20261205.db", "rotmud-20261206.db" })
        {
            File.SetLastWriteTimeUtc(Path.Combine(root.Path, name), old.UtcDateTime);
        }

        // The count alone would keep three; the age rule then drops the two old ones among them.
        IReadOnlyList<BackupFile> removed = SqliteBackup.Prune(root.Path, BackupRetention.Both, 3, 30, At(2026, 12, 8));

        Assert.Equal(["rotmud-20261206.db", "rotmud-20261205.db"], removed.Select(file => file.FileName));
    }

    [Fact]
    public void PruneLeavesTheDatabaseAndTheSafetyCopiesAlone()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        File.WriteAllText(Path.Combine(root.Path, "rotmud-before-restore-20261201-000000.db"), string.Empty);

        SqliteBackup.Prune(root.Path, BackupRetention.Count, 1, 1, At(2026, 12, 8));

        Assert.True(File.Exists(database));
        Assert.True(File.Exists(Path.Combine(root.Path, "rotmud-before-restore-20261201-000000.db")));
    }

    [Fact]
    public void PruneOnAnEmptyDirectoryDoesNothing()
    {
        using TempDirectory root = new();

        Assert.Empty(SqliteBackup.Prune(root.Path, BackupRetention.Count, 1, 1, At(2026, 12, 8)));
    }

    [Fact]
    public void RestorePutsTheBackupBack()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        string backup = Path.Combine(root.Path, "rotmud-20261208.db");
        SqliteBackup.Create(database, backup);

        using (SqliteConnection connection = new($"Data Source={database}"))
        {
            connection.Open();
            using SqliteCommand dirty = connection.CreateCommand();
            dirty.CommandText = "UPDATE probe SET value = 'changed';";
            dirty.ExecuteNonQuery();
        }

        string? safety = SqliteBackup.Restore(database, backup, newestVersion: 2, At(2026, 12, 8, 10));

        Assert.Equal("original", ReadProbe(database));
        Assert.NotNull(safety);
        Assert.Equal("changed", ReadProbe(safety!));
    }

    [Fact]
    public void RestoreRefusesAMissingBackup()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);

        BackupException refused = Assert.Throws<BackupException>(
            () => SqliteBackup.Restore(database, Path.Combine(root.Path, "absent.db"), 2, At(2026, 12, 8)));

        Assert.Contains("no backup", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RestoreRefusesAFileThatIsNotADatabase()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        string junk = Path.Combine(root.Path, "junk.db");
        File.WriteAllText(junk, "not a database");

        BackupException refused = Assert.Throws<BackupException>(
            () => SqliteBackup.Restore(database, junk, 2, At(2026, 12, 8)));

        Assert.Contains("not a RotMud database", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RestoreRefusesABackupFromANewerBuild()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        string backup = Path.Combine(root.Path, "rotmud-20261208.db");

        SqliteBackup.Create(database, backup);

        using (SqliteConnection connection = new($"Data Source={backup}"))
        {
            connection.Open();
            using SqliteCommand future = connection.CreateCommand();
            future.CommandText = "INSERT INTO schema_migrations (version, name) VALUES (9, 'future');";
            future.ExecuteNonQuery();
        }

        BackupException refused = Assert.Throws<BackupException>(
            () => SqliteBackup.Restore(database, backup, newestVersion: 2, At(2026, 12, 8)));

        Assert.Contains("newer build", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RestoreRefusesADatabaseThatIsOpen()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        string backup = Path.Combine(root.Path, "rotmud-20261208.db");
        SqliteBackup.Create(database, backup);

        // A running server keeps the WAL files beside the database; an idle WAL writer holds no lock
        // between saves, so their presence is the signal a restore uses.
        File.WriteAllText(database + "-wal", string.Empty);

        BackupException refused = Assert.Throws<BackupException>(
            () => SqliteBackup.Restore(database, backup, 2, At(2026, 12, 8)));

        Assert.Contains("is open", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RestoreRefusesTheDatabaseItself()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);

        Assert.Throws<BackupException>(() => SqliteBackup.Restore(database, database, 2, At(2026, 12, 8)));
    }
}
