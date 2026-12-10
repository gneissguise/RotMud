using Microsoft.Data.Sqlite;
using RotMud.Server.Migrations;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Tests.Integration;

/// <summary>
/// The <c>--migrate</c> verbs: status, up, down, and dump, including every refusal.
/// </summary>
/// <remarks>
/// These go through <see cref="MigrateVerbs.Run"/> rather than the runner, because the verbs are
/// what an operator actually types: the argument parsing, the exit code, and the text on each
/// stream are part of the contract. Every case builds its own script tree and its own file.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class MigrationVerbsTests
{
    /// <summary>One version of a throwaway script tree.</summary>
    /// <param name="Folder">Directory name, for example <c>0001_first</c>.</param>
    /// <param name="Up">Statement that applies it.</param>
    /// <param name="Down">Statement that reverts it, or null for <c>SELECT 1;</c>.</param>
    private sealed record Version(string Folder, string Up, string? Down = null);

    [Fact]
    public void StatusPrintsTheLedgerColumnsAndMarksWhatIsPending()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "status.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));
        MigrationRunner.Apply(new SqliteDatabase(database), MigrationCatalog.Load(root.Path));
        WriteScript(root.Path, new Version("0002_second", "CREATE TABLE second (id INTEGER PRIMARY KEY);"));

        Result result = Run(["--migrate", "status"], database, root.Path);

        Assert.Equal(0, result.Code);
        Assert.Contains("version", result.Output, StringComparison.Ordinal);
        Assert.Contains("name", result.Output, StringComparison.Ordinal);
        Assert.Contains("applied_at", result.Output, StringComparison.Ordinal);
        Assert.Contains("state", result.Output, StringComparison.Ordinal);
        Assert.Contains("first", result.Output, StringComparison.Ordinal);
        Assert.Contains("applied", result.Output, StringComparison.Ordinal);
        Assert.Contains("second", result.Output, StringComparison.Ordinal);
        Assert.Contains("pending", result.Output, StringComparison.Ordinal);
        Assert.Contains("Version 1 of 2, 1 pending.", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void StatusDoesNotCreateTheFileItIsAskedAbout()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "absent.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));

        Result result = Run(["--migrate", "status"], database, root.Path);

        Assert.Equal(0, result.Code);
        Assert.Contains("pending", result.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(database));
    }

    [Fact]
    public void UpThenDownToZeroThenUpAgainRoundTripsTheShape()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "roundtrip.db");

        WriteScript(
            root.Path,
            new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);", "DROP TABLE first;"));

        WriteScript(
            root.Path,
            new Version("0002_second", "CREATE TABLE second (id INTEGER PRIMARY KEY);", "DROP TABLE second;"));

        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);
        Assert.Equal(2L, UserVersion(database));

        Result down = Run(["--migrate", "down", "--to", "0", "--force"], database, root.Path);

        Assert.Equal(0, down.Code);
        Assert.Contains("Reverted 2 version(s)", down.Output, StringComparison.Ordinal);
        Assert.Equal(0L, UserVersion(database));
        Assert.False(TableExists(database, "first"));
        Assert.False(TableExists(database, "second"));
        Assert.Equal(0L, Count(database, "SELECT COUNT(*) FROM schema_migrations;"));

        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);
        Assert.Equal(2L, UserVersion(database));
        Assert.True(TableExists(database, "first"));
        Assert.True(TableExists(database, "second"));
    }

    [Fact]
    public void DownRemovesExactlyTheRowsItsVersionsInserted()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "seed.db");

        WriteScript(
            root.Path,
            new Version("0001_schema", "CREATE TABLE note (id INTEGER PRIMARY KEY, body TEXT NOT NULL);"));

        WriteScript(
            root.Path,
            new Version(
                "0002_two",
                "INSERT INTO note (id, body) VALUES (1, 'first'), (2, 'second');",
                "DELETE FROM note WHERE id IN (1, 2);"));

        WriteScript(
            root.Path,
            new Version(
                "0003_three",
                "INSERT INTO note (id, body) VALUES (3, 'third');",
                "DELETE FROM note WHERE id = 3;"));

        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);

        // A row added by hand after the seed is not the seed's to remove.
        Execute(database, "INSERT INTO note (id, body) VALUES (99, 'mine');");

        Assert.Equal(0, Run(["--migrate", "down", "--to", "2"], database, root.Path).Code);
        Assert.Equal(3L, Count(database, "SELECT COUNT(*) FROM note;"));

        Assert.Equal(0, Run(["--migrate", "down", "--to", "1"], database, root.Path).Code);
        Assert.Equal(1L, Count(database, "SELECT COUNT(*) FROM note;"));
        Assert.Equal(1L, Count(database, "SELECT COUNT(*) FROM note WHERE id = 99;"));
    }

    [Fact]
    public void DownAboveTheNewestVersionIsANoOp()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "noop.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));
        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);

        Result result = Run(["--migrate", "down", "--to", "9"], database, root.Path);

        Assert.Equal(0, result.Code);
        Assert.Contains("Nothing to revert", result.Output, StringComparison.Ordinal);
        Assert.Equal(1L, UserVersion(database));
    }

    [Fact]
    public void DownBelowTheBaselineIsRefusedWithoutForce()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "forced.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));
        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);

        Result refused = Run(["--migrate", "down", "--to", "0"], database, root.Path);

        Assert.Equal(1, refused.Code);
        Assert.Contains("--force", refused.Error, StringComparison.Ordinal);
        Assert.Equal(1L, UserVersion(database));
        Assert.True(TableExists(database, "first"));
    }

    [Fact]
    public void AFailingDownScriptLeavesTheVersionItStartedFrom()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "failing.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));
        WriteScript(
            root.Path,
            new Version(
                "0002_second",
                "CREATE TABLE second (id INTEGER PRIMARY KEY);",
                "DROP TABLE second; INSERT INTO nothing VALUES (1);"));

        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);

        Result refused = Run(["--migrate", "down", "--to", "1"], database, root.Path);

        Assert.Equal(1, refused.Code);
        Assert.Contains("0002_second", refused.Error, StringComparison.Ordinal);

        // The failed revert was rolled back into place, so its table and its ledger row survive.
        Assert.Equal(2L, UserVersion(database));
        Assert.True(TableExists(database, "second"));
        Assert.Equal(2L, Count(database, "SELECT COUNT(*) FROM schema_migrations;"));
    }

    [Fact]
    public void ADryRunPrintsThePlanAndTouchesNothing()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "dry.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));

        Result up = Run(["--migrate", "up", "--dry-run"], database, root.Path);

        Assert.Equal(0, up.Code);
        Assert.Contains("would apply  0001_first", up.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(database));

        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);

        Result down = Run(["--migrate", "down", "--to", "0", "--dry-run"], database, root.Path);

        Assert.Equal(0, down.Code);
        Assert.Contains("would revert 0001_first", down.Output, StringComparison.Ordinal);
        Assert.Contains("needs --force", down.Output, StringComparison.Ordinal);
        Assert.Equal(1L, UserVersion(database));
    }

    [Fact]
    public void UpToAVersionStopsThere()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "ceiling.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));
        WriteScript(root.Path, new Version("0002_second", "CREATE TABLE second (id INTEGER PRIMARY KEY);"));

        Assert.Equal(0, Run(["--migrate", "up", "--to", "1"], database, root.Path).Code);

        Assert.Equal(1L, UserVersion(database));
        Assert.True(TableExists(database, "first"));
        Assert.False(TableExists(database, "second"));
    }

    [Fact]
    public void DumpPrintsOneInsertPerRowInPrimaryKeyOrder()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "dump.db");

        WriteScript(
            root.Path,
            new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY, body TEXT, note INTEGER);"));

        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);

        Execute(
            database,
            "INSERT INTO first (id, body, note) VALUES (2, 'it''s here', NULL);"
            + "INSERT INTO first (id, body, note) VALUES (1, 'plain', 7);");

        Result dumped = Run(["--migrate", "dump", "--table", "first"], database, root.Path);

        Assert.Equal(0, dumped.Code);

        string[] lines = dumped.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(2, lines.Length);
        Assert.Equal("INSERT INTO \"first\" (\"id\", \"body\", \"note\") VALUES (1, 'plain', 7);", lines[0]);
        Assert.Equal("INSERT INTO \"first\" (\"id\", \"body\", \"note\") VALUES (2, 'it''s here', NULL);", lines[1]);
    }

    [Fact]
    public void DumpWorksWhileTheNextVersionIsStillBeingWritten()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "mid-snapshot.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));
        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);
        Execute(database, "INSERT INTO first (id) VALUES (7);");

        // The recipe for writing a snapshot creates the next version's directory and then
        // redirects the dump into its up.sql, so dump has to run while the catalogue is invalid.
        Directory.CreateDirectory(Path.Combine(root.Path, "0002_seed_first"));

        Result dumped = Run(["--migrate", "dump", "--table", "first"], database, root.Path);

        Assert.Equal(0, dumped.Code);
        Assert.Equal("INSERT INTO \"first\" (\"id\") VALUES (7);", dumped.Output.Trim());
        Assert.Equal(string.Empty, dumped.Error);
    }

    [Fact]
    public void StatusRefusesAForkInsteadOfCallingItApplied()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "forked.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));
        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);

        File.WriteAllText(
            Path.Combine(root.Path, "0001_first", MigrationScript.UpFileName),
            "SELECT 1;");

        Result status = Run(["--migrate", "status"], database, root.Path);

        // A health check that reported "applied" for a file the next boot will refuse is worse than
        // no check at all.
        Assert.Equal(1, status.Code);
        Assert.Contains("checksum", status.Error, StringComparison.Ordinal);
        Assert.Equal(string.Empty, status.Output);
    }

    [Fact]
    public void VerifyProvesTheNewestVersionsOnAThrowawayFileAndLeavesOursAlone()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "live.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));
        WriteScript(
            root.Path,
            new Version(
                "0002_notes",
                "CREATE TABLE note (id INTEGER PRIMARY KEY, body TEXT); INSERT INTO note (body) VALUES ('a');",
                "DROP TABLE note;"));

        // The live file has the baseline only, so the second version is what a release would add.
        Assert.Equal(0, Run(["--migrate", "up", "--to", "1"], database, root.Path).Code);

        Result verified = Run(["--migrate", "verify"], database, root.Path);

        Assert.Equal(0, verified.Code);
        Assert.Equal(string.Empty, verified.Error);
        Assert.Contains("verified  0002_notes", verified.Output, StringComparison.Ordinal);
        Assert.Contains("row count unchanged", verified.Output, StringComparison.Ordinal);

        // The live file is only read: it is still at the baseline, with no note table.
        Assert.Equal(1L, UserVersion(database));
        Assert.False(TableExists(database, "note"));
    }

    [Fact]
    public void VerifyRefusesADownScriptThatLeavesARowBehind()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "leaky.db");

        WriteScript(
            root.Path,
            new Version(
                "0001_first",
                "CREATE TABLE note (id INTEGER PRIMARY KEY, body TEXT);"));

        // The version inserts into a table an earlier one created, and its down script forgets to
        // remove the row. The shape comes back, so only a row count notices, and this is the shape
        // of mistake that shows up the day somebody rolls back.
        WriteScript(
            root.Path,
            new Version(
                "0002_notes",
                "INSERT INTO note (body) VALUES ('a');",
                "SELECT 1;"));

        // The live file has the table already, so the version under test is the insert alone.
        Assert.Equal(0, Run(["--migrate", "up", "--to", "1"], database, root.Path).Code);

        Result refused = Run(["--migrate", "verify"], database, root.Path);

        Assert.Equal(1, refused.Code);
        Assert.Contains("1 row(s) instead of 0", refused.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void DownWithoutATargetRevertsTheNewestVersionOnly()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "one-step.db");

        WriteScript(
            root.Path,
            new Version(
                "0001_first",
                "CREATE TABLE first (id INTEGER PRIMARY KEY);",
                "DROP TABLE first;"));

        WriteScript(
            root.Path,
            new Version(
                "0002_second",
                "CREATE TABLE second (id INTEGER PRIMARY KEY);",
                "DROP TABLE second;"));

        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);
        Assert.Equal(2L, UserVersion(database));

        Result down = Run(["--migrate", "down"], database, root.Path);

        Assert.Equal(0, down.Code);
        Assert.Contains("Reverted 1 version", down.Output, StringComparison.Ordinal);
        Assert.Equal(1L, UserVersion(database));
        Assert.False(TableExists(database, "second"));
        Assert.True(TableExists(database, "first"));
    }

    [Fact]
    public void SnapshotWritesAVersionThatRebuildsTheTable()
    {
        using TempDirectory root = new();
        string source = Path.Combine(root.Path, "source.db");
        string target = Path.Combine(root.Path, "target.db");

        WriteScript(
            root.Path,
            new Version(
                "0001_roster",
                "CREATE TABLE roster (id INTEGER PRIMARY KEY, name TEXT NOT NULL, level INTEGER NOT NULL);"
                + " CREATE UNIQUE INDEX ux_roster_name ON roster (name);"));

        Assert.Equal(0, Run(["--migrate", "up"], source, root.Path).Code);
        Execute(source, "INSERT INTO roster (name, level) VALUES ('Zephyr', 108);");
        Execute(source, "INSERT INTO roster (name, level) VALUES ('Aurora', 110);");

        Result snapshot = Run(["--migrate", "snapshot", "--table", "roster"], source, root.Path);

        Assert.Equal(0, snapshot.Code);
        Assert.Equal(string.Empty, snapshot.Error);
        Assert.Contains("0002_seed_roster", snapshot.Output, StringComparison.Ordinal);
        Assert.Contains("Proved on a copy", snapshot.Output, StringComparison.Ordinal);

        string directory = Path.Combine(root.Path, "0002_seed_roster");
        string up = File.ReadAllText(Path.Combine(directory, MigrationScript.UpFileName));
        string down = File.ReadAllText(Path.Combine(directory, MigrationScript.DownFileName));

        // The rowid is not exported, and each row is guarded on its natural key.
        Assert.DoesNotContain("\"id\"", up, StringComparison.Ordinal);
        Assert.Contains("WHERE NOT EXISTS", up, StringComparison.Ordinal);
        Assert.Contains("WHERE \"name\" IS 'Zephyr'", up, StringComparison.Ordinal);
        Assert.Contains("WHERE \"name\" IS 'Zephyr'", down, StringComparison.Ordinal);

        // The guards make the version a no-op on the file it came from.
        Assert.Equal(2L, Count(source, "SELECT COUNT(*) FROM roster;"));

        // A second database gains the rows, loses exactly them on a one-step rollback, and gains
        // them again, which is the workflow an operator runs.
        Assert.Equal(0, Run(["--migrate", "up"], target, root.Path).Code);
        Assert.Equal(2L, Count(target, "SELECT COUNT(*) FROM roster;"));
        Assert.Equal(0, Run(["--migrate", "down"], target, root.Path).Code);
        Assert.Equal(0L, Count(target, "SELECT COUNT(*) FROM roster;"));
        Assert.Equal(1L, UserVersion(target));
        Assert.Equal(0, Run(["--migrate", "up"], target, root.Path).Code);
        Assert.Equal(2L, Count(target, "SELECT COUNT(*) FROM roster;"));
    }

    [Fact]
    public void SnapshotRefusesATableAnEarlierVersionAlreadySeeds()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "seeded-twice.db");

        WriteScript(
            root.Path,
            new Version(
                "0001_roster",
                "CREATE TABLE roster (id INTEGER PRIMARY KEY, name TEXT NOT NULL, level INTEGER NOT NULL);"));

        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);
        Execute(database, "INSERT INTO roster (name, level) VALUES ('Zephyr', 108);");
        Assert.Equal(0, Run(["--migrate", "snapshot", "--table", "roster"], database, root.Path).Code);

        Result refused = Run(["--migrate", "snapshot", "--table", "roster"], database, root.Path);

        // A second seed of one table ships the union of both, and its down cannot tell the rows
        // the earlier version wrote from its own.
        Assert.Equal(1, refused.Code);
        Assert.Contains("already has a seeded version", refused.Error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(root.Path, "0003_seed_roster")));
    }

    [Fact]
    public void SnapshotRefusesAnEmptyTable()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "empty.db");

        WriteScript(
            root.Path,
            new Version(
                "0001_first",
                "CREATE TABLE first (id INTEGER PRIMARY KEY, name TEXT NOT NULL);"));

        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);

        Result refused = Run(["--migrate", "snapshot", "--table", "first"], database, root.Path);

        Assert.Equal(1, refused.Code);
        Assert.Contains("holds no rows", refused.Error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(root.Path, "0002_seed_first")));
    }

    [Fact]
    public void ASnapshotDumpedFromOneDatabaseRebuildsItInAnother()
    {
        using TempDirectory root = new();
        string sourceScripts = Path.Combine(root.Path, "source-scripts");
        string targetScripts = Path.Combine(root.Path, "target-scripts");
        Directory.CreateDirectory(sourceScripts);
        Directory.CreateDirectory(targetScripts);

        const string schema =
            "CREATE TABLE note (id INTEGER PRIMARY KEY, body TEXT, pinned INTEGER);"
            + "CREATE TABLE roster (name TEXT NOT NULL, level INTEGER NOT NULL, PRIMARY KEY (name));";

        WriteScript(sourceScripts, new Version("0001_schema", schema));
        WriteScript(targetScripts, new Version("0001_schema", schema));

        string source = Path.Combine(root.Path, "source.db");
        string target = Path.Combine(root.Path, "target.db");

        Assert.Equal(0, Run(["--migrate", "up"], source, sourceScripts).Code);

        Execute(
            source,
            "INSERT INTO note (id, body, pinned) VALUES (1, 'plain', 7);"
            + "INSERT INTO note (id, body, pinned) VALUES (2, 'it''s here', NULL);"
            + "INSERT INTO note (id, body, pinned) VALUES (3, 'last', 0);"
            + "INSERT INTO roster (name, level) VALUES ('Zephyr', 108), ('Aurora', 110);");

        Result notes = Run(["--migrate", "dump", "--table", "note"], source, sourceScripts);
        Result roster = Run(["--migrate", "dump", "--table", "roster"], source, sourceScripts);

        Assert.Equal(0, notes.Code);
        Assert.Equal(0, roster.Code);

        // The snapshot is the export verbatim, and the down statement removes exactly its keys.
        WriteScript(
            targetScripts,
            new Version(
                "0002_seed_content",
                notes.Output + roster.Output,
                "DELETE FROM note WHERE id IN (1, 2, 3); DELETE FROM roster;"));

        Assert.Equal(0, Run(["--migrate", "up"], target, targetScripts).Code);
        Assert.Equal(2L, UserVersion(target));

        Assert.Equal(Rows(source, "SELECT id, body, pinned FROM note ORDER BY id;"), Rows(target, "SELECT id, body, pinned FROM note ORDER BY id;"));
        Assert.Equal(Rows(source, "SELECT name, level FROM roster ORDER BY name;"), Rows(target, "SELECT name, level FROM roster ORDER BY name;"));

        // A row added after the seed is not the seed's to remove.
        Execute(target, "INSERT INTO note (id, body, pinned) VALUES (99, 'mine', NULL);");

        Assert.Equal(0, Run(["--migrate", "down", "--to", "1"], target, targetScripts).Code);
        Assert.Equal(1L, Count(target, "SELECT COUNT(*) FROM note;"));
        Assert.Equal(1L, Count(target, "SELECT COUNT(*) FROM note WHERE id = 99;"));
        Assert.Equal(0L, Count(target, "SELECT COUNT(*) FROM roster;"));
    }

    [Fact]
    public void DumpRefusesATableThatIsNotThere()
    {
        using TempDirectory root = new();
        string database = Path.Combine(root.Path, "missing.db");

        WriteScript(root.Path, new Version("0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);"));
        Assert.Equal(0, Run(["--migrate", "up"], database, root.Path).Code);

        Result refused = Run(["--migrate", "dump", "--table", "nothing"], database, root.Path);

        Assert.Equal(1, refused.Code);
        Assert.Contains("no table named 'nothing'", refused.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommandLineIsParsedBeforeTheHostSeesIt()
    {
        MigrationRequest request = MigrateVerbs.Parse(
            ["--urls", "http://localhost:1", "--migrate", "down", "--to", "0", "--force"],
            out string[] hostArguments);

        Assert.True(request.Handled);
        Assert.Equal(MigrateVerb.Down, request.Command!.Verb);
        Assert.Equal(0, request.Command.To);
        Assert.True(request.Command.Force);
        Assert.Equal(["--urls", "http://localhost:1"], hostArguments);
    }

    [Fact]
    public void AnOrdinaryCommandLineIsLeftAlone()
    {
        string[] args = ["--urls", "http://localhost:5000"];
        MigrationRequest request = MigrateVerbs.Parse(args, out string[] hostArguments);

        Assert.False(request.Handled);
        Assert.Same(args, hostArguments);
    }

    [Theory]
    [InlineData("--migrate")]
    [InlineData("--migrate", "sideways")]
    [InlineData("--migrate", "dump")]
    [InlineData("--migrate", "snapshot")]
    [InlineData("--migrate", "up", "--to")]
    [InlineData("--migrate", "up", "--nonsense")]
    public void AMalformedCommandLineIsRefusedWithUsage(params string[] arguments)
    {
        MigrationRequest request = MigrateVerbs.Parse(arguments, out _);

        Assert.NotNull(request.Error);
        Assert.Null(request.Command);
    }

    private static Result Run(string[] arguments, string database, string scripts)
    {
        MigrationRequest request = MigrateVerbs.Parse(arguments, out _);
        StringWriter output = new();
        StringWriter error = new();

        return new Result(MigrateVerbs.Run(request, database, scripts, output, error), output.ToString(), error.ToString());
    }

    private sealed record Result(int Code, string Output, string Error);

    private static void WriteScript(string root, Version version)
    {
        string directory = Path.Combine(root, version.Folder);
        Directory.CreateDirectory(directory);

        File.WriteAllText(Path.Combine(directory, MigrationScript.UpFileName), version.Up);
        File.WriteAllText(Path.Combine(directory, MigrationScript.DownFileName), version.Down ?? "SELECT 1;");
    }

    private static void Execute(string database, string sql)
    {
        using SqliteConnection connection = new SqliteDatabase(database).Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static long Count(string database, string sql)
    {
        using SqliteConnection connection = new SqliteDatabase(database).Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string Rows(string database, string sql)
    {
        using SqliteConnection connection = new SqliteDatabase(database).Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        System.Text.StringBuilder text = new();
        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            for (int index = 0; index < reader.FieldCount; index++)
            {
                text.Append(reader.IsDBNull(index) ? "NULL" : reader.GetValue(index)).Append('|');
            }

            text.Append('\n');
        }

        return text.ToString();
    }

    private static long UserVersion(string database) => Count(database, "PRAGMA user_version;");

    private static bool TableExists(string database, string table)
    {
        using SqliteConnection connection = new SqliteDatabase(database).Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @name;";
        command.Parameters.AddWithValue("@name", table);

        return command.ExecuteScalar() is not null;
    }
}
