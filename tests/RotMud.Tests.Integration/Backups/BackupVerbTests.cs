using Microsoft.Data.Sqlite;
using RotMud.Server.Backups;

namespace RotMud.Tests.Integration;

/// <summary>
/// The backup verbs as an operator runs them: the file that appears, the text on the two streams, and
/// the exit code for every refusal.
/// </summary>
/// <remarks>
/// These go through <see cref="BackupVerbs.Run"/> rather than <see cref="SqliteBackup"/> because the
/// wiring, the directory resolution, and the exit codes are the contract a scheduled job or a wrapper
/// script depends on.
/// </remarks>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class BackupVerbTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 30, 0, TimeSpan.Zero);

    private static string CreateDatabase(string directory)
    {
        string path = Path.Combine(directory, "rotmud.db");

        using SqliteConnection connection = new($"Data Source={path}");
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "CREATE TABLE probe (value TEXT);"
            + "INSERT INTO probe VALUES ('original');"
            + "CREATE TABLE schema_migrations (version INTEGER NOT NULL, name TEXT, checksum TEXT, applied_at TEXT, down_checksum TEXT);"
            + "INSERT INTO schema_migrations (version, name) VALUES (2, 'seed_characters');";
        command.ExecuteNonQuery();

        return path;
    }

    private static (int Code, string Out, string Error) Run(string[] arguments, string database, string root, BackupOptions? options = null)
    {
        BackupRequest request = BackupVerbs.Parse(arguments, out _);
        StringWriter output = new();
        StringWriter error = new();

        int code = BackupVerbs.Run(request, database, options ?? new BackupOptions(), root, output, error, Now);

        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void BackupWritesTheDefaultNameBesideTheDatabase()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);

        (int code, string output, _) = Run(["--backup"], database, root.Path);

        Assert.Equal(0, code);
        Assert.Contains("Wrote", output, StringComparison.Ordinal);
        Assert.Contains("rotmud-20261208.db", output, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(root.Path, "rotmud-20261208.db")));
    }

    [Fact]
    public void BackupHonoursTheDestinationAndKeepsTheConfiguredCount()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        BackupOptions options = new() { RetentionCount = 1 };

        File.WriteAllText(Path.Combine(root.Path, "rotmud-20260101.db"), "stale");

        (int code, string output, _) = Run(["--backup", "--out", Path.Combine(root.Path, "rotmud-20261208.db")], database, root.Path, options);

        Assert.Equal(0, code);
        Assert.Contains("Pruned", output, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(root.Path, "rotmud-20260101.db")));
    }

    [Fact]
    public void ListPrintsTheFilesNewestFirst()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        Run(["--backup", "--out", Path.Combine(root.Path, "rotmud-20261207.db")], database, root.Path);
        Run(["--backup", "--out", Path.Combine(root.Path, "rotmud-20261208.db")], database, root.Path);

        (int code, string output, _) = Run(["--backups"], database, root.Path);

        Assert.Equal(0, code);
        Assert.Contains("written_utc", output, StringComparison.Ordinal);
        Assert.True(
            output.IndexOf("rotmud-20261208.db", StringComparison.Ordinal)
            < output.IndexOf("rotmud-20261207.db", StringComparison.Ordinal));
    }

    [Fact]
    public void ListOnAnEmptyDirectorySaysSo()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);

        (int code, string output, _) = Run(["--backups"], database, root.Path);

        Assert.Equal(0, code);
        Assert.Contains("No backups in", output, StringComparison.Ordinal);
    }

    [Fact]
    public void PruneSaysWhenThereIsNothingToDo()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);

        (int code, string output, _) = Run(["--prune-backups", "--keep", "2"], database, root.Path);

        Assert.Equal(0, code);
        Assert.Contains("Nothing to prune", output, StringComparison.Ordinal);
    }

    [Fact]
    public void RestoreReportsTheSafetyCopyAndTheSource()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        string backup = Path.Combine(root.Path, "rotmud-20261208.db");
        Run(["--backup", "--out", backup], database, root.Path);

        using (SqliteConnection connection = new($"Data Source={database}"))
        {
            connection.Open();
            using SqliteCommand dirty = connection.CreateCommand();
            dirty.CommandText = "UPDATE probe SET value = 'changed';";
            dirty.ExecuteNonQuery();
        }

        (int code, string output, _) = Run(["--restore", backup], database, root.Path);

        Assert.Equal(0, code);
        Assert.Contains("Kept the previous database as", output, StringComparison.Ordinal);
        Assert.Contains("Restored", output, StringComparison.Ordinal);
    }

    [Fact]
    public void RestoreOfAnOpenDatabaseFailsWithTheReasonOnStandardError()
    {
        using TempDirectory root = new();
        string database = CreateDatabase(root.Path);
        string backup = Path.Combine(root.Path, "rotmud-20261208.db");
        Run(["--backup", "--out", backup], database, root.Path);
        File.WriteAllText(database + "-wal", string.Empty);

        (int code, _, string error) = Run(["--restore", backup], database, root.Path);

        Assert.Equal(1, code);
        Assert.Contains("is open", error, StringComparison.Ordinal);
        Assert.Contains("Stop the server first", error, StringComparison.Ordinal);
    }
}
