using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Tests;

/// <summary>
/// The migration runner: the format, the ledger, the order, and the two refusals.
/// </summary>
/// <remarks>
/// Every case builds its own script tree in a temporary directory and its own database file, so the
/// catalogue under test is the one the case wrote. The shipped set is exercised separately, because
/// that one is the artifact the game actually boots from.
/// </remarks>
public class MigrationRunnerTests
{
    [Fact]
    public void AnEmptyFileTakesEveryScriptInOrder()
    {
        using TempDirectory root = new();
        WriteScript(root.Path, "0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);");
        WriteScript(root.Path, "0002_second", "CREATE TABLE second (id INTEGER PRIMARY KEY);");
        WriteScript(root.Path, "0003_third", "CREATE TABLE third (id INTEGER PRIMARY KEY);");

        SqliteDatabase database = new(Path.Combine(root.Path, "migrate.db"));

        MigrationReport report = Apply(database, MigrationCatalog.Load(root.Path));

        Assert.Equal(3, report.Applied);
        Assert.Equal(0, report.Skipped);
        Assert.Equal(3, report.Version);
        Assert.Equal([1L, 2L, 3L], LedgerVersions(database));
        Assert.Equal(3L, UserVersion(database));
        Assert.Equal(1L, Scalar(database, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'third';"));
    }

    [Fact]
    public void ASecondRunAppliesNothingAndKeepsOneRowPerVersion()
    {
        using TempDirectory root = new();
        WriteScript(root.Path, "0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);");
        WriteScript(root.Path, "0002_second", "CREATE TABLE second (id INTEGER PRIMARY KEY);");

        SqliteDatabase database = new(Path.Combine(root.Path, "migrate.db"));
        MigrationCatalog catalog = MigrationCatalog.Load(root.Path);

        Assert.Equal(2, Apply(database, catalog).Applied);

        MigrationReport second = Apply(database, catalog);

        Assert.Equal(0, second.Applied);
        Assert.Equal(2, second.Version);
        Assert.Equal([1L, 2L], LedgerVersions(database));
    }

    [Fact]
    public void AFailingScriptLeavesTheVersionBeforeIt()
    {
        using TempDirectory root = new();
        WriteScript(root.Path, "0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);");
        WriteScript(
            root.Path,
            "0002_broken",
            "CREATE TABLE second (id INTEGER PRIMARY KEY); INSERT INTO nothing VALUES (1);");

        SqliteDatabase database = new(Path.Combine(root.Path, "migrate.db"));

        MigrationException failure = Assert.Throws<MigrationException>(
            () => Apply(database, MigrationCatalog.Load(root.Path)));

        Assert.Contains("0002_broken", failure.Message, StringComparison.Ordinal);
        Assert.Equal([1L], LedgerVersions(database));
        Assert.Equal(1L, UserVersion(database));

        // The table the failing script created went with the rollback, which is what a transaction
        // per script is for.
        Assert.Equal(
            0L,
            Scalar(database, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'second';"));
    }

    [Fact]
    public void AnEditedAppliedScriptIsRefusedByItsChecksum()
    {
        using TempDirectory root = new();
        WriteScript(root.Path, "0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);");

        SqliteDatabase database = new(Path.Combine(root.Path, "migrate.db"));
        Assert.Equal(1, Apply(database, MigrationCatalog.Load(root.Path)).Applied);

        // One space is enough: the checksum is over the bytes, not the meaning.
        WriteScript(root.Path, "0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY); ");

        MigrationException refusal = Assert.Throws<MigrationException>(
            () => Apply(database, MigrationCatalog.Load(root.Path)));

        Assert.Contains("checksum", refusal.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cannot be edited", refusal.Message, StringComparison.Ordinal);
        Assert.Equal([1L], LedgerVersions(database));
    }

    [Fact]
    public void ADatabaseFromANewerBuildIsRefused()
    {
        using TempDirectory root = new();
        WriteScript(root.Path, "0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);");
        WriteScript(root.Path, "0002_second", "CREATE TABLE second (id INTEGER PRIMARY KEY);");

        SqliteDatabase database = new(Path.Combine(root.Path, "migrate.db"));
        Assert.Equal(2, Apply(database, MigrationCatalog.Load(root.Path)).Applied);

        // The same directory with the newer script taken away stands in for the older build.
        Directory.Delete(Path.Combine(root.Path, "0002_second"), recursive: true);

        MigrationException refusal = Assert.Throws<MigrationException>(
            () => Apply(database, MigrationCatalog.Load(root.Path)));

        Assert.Contains("newer build", refusal.Message, StringComparison.Ordinal);
        Assert.Equal([1L, 2L], LedgerVersions(database));
    }

    [Fact]
    public void ScriptsApplyInNumericOrderRatherThanLexicalOrder()
    {
        using TempDirectory root = new();
        WriteScript(root.Path, "1_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);");
        WriteScript(root.Path, "2_second", "CREATE TABLE second (id INTEGER PRIMARY KEY);");
        WriteScript(root.Path, "10_tenth", "CREATE TABLE tenth (id INTEGER PRIMARY KEY);");

        SqliteDatabase database = new(Path.Combine(root.Path, "migrate.db"));

        MigrationReport report = Apply(database, MigrationCatalog.Load(root.Path));

        // A string sort would put 10 between 1 and 2.
        Assert.Equal([1L, 2L, 10L], LedgerVersions(database));
        Assert.Equal(10, report.Version);
        Assert.Equal(10L, UserVersion(database));
    }

    [Fact]
    public void TwoVersionsCannotShareANumber()
    {
        using TempDirectory root = new();
        WriteScript(root.Path, "0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);");
        WriteScript(root.Path, "0001_again", "CREATE TABLE again (id INTEGER PRIMARY KEY);");

        MigrationException refusal = Assert.Throws<MigrationException>(() => MigrationCatalog.Load(root.Path));

        Assert.Contains("both claim version 1", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADirectoryWithoutUpSqlIsRefused()
    {
        using TempDirectory root = new();
        string directory = Path.Combine(root.Path, "0001_first");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, MigrationScript.DownFileName), "SELECT 1;");

        MigrationException refusal = Assert.Throws<MigrationException>(() => MigrationCatalog.Load(root.Path));

        Assert.Contains("has no up.sql", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADirectoryWithoutDownSqlIsRefused()
    {
        using TempDirectory root = new();
        string directory = Path.Combine(root.Path, "0001_first");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, MigrationScript.UpFileName), "SELECT 1;");

        MigrationException refusal = Assert.Throws<MigrationException>(() => MigrationCatalog.Load(root.Path));

        Assert.Contains("has no down.sql", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AVersionInsertedBehindTheLedgerIsRefusedRatherThanAppliedOutOfOrder()
    {
        using TempDirectory root = new();
        WriteScript(root.Path, "0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);");
        WriteScript(root.Path, "0003_third", "CREATE TABLE third (id INTEGER PRIMARY KEY);");

        SqliteDatabase database = new(Path.Combine(root.Path, "migrate.db"));
        Assert.Equal(2, Apply(database, MigrationCatalog.Load(root.Path)).Applied);

        // Version 2 arrives after 3 has run, so the ledger is no longer a prefix of the scripts.
        WriteScript(root.Path, "0002_second", "CREATE TABLE second (id INTEGER PRIMARY KEY);");

        Assert.Throws<MigrationException>(() => Apply(database, MigrationCatalog.Load(root.Path)));
        Assert.Equal([1L, 3L], LedgerVersions(database));
    }

    [Fact]
    public void TheShippedSetIsTheBaselineAndCreatesEveryTable()
    {
        using TempDirectory root = new();
        SqliteDatabase database = new(Path.Combine(root.Path, "shipped.db"));

        MigrationReport report = Apply(database, MigrationCatalog.Shipped);

        Assert.Equal(MigrationCatalog.Shipped.NewestVersion, report.Version);
        Assert.True(report.Applied >= 1);
        Assert.Equal(
            7L,
            Scalar(
                database,
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN "
                + "('characters', 'bans', 'area_documents', 'world_documents', 'notes', 'reports', 'wizlist');"));
        Assert.Equal((long)report.Version, UserVersion(database));
    }

    [Fact]
    public void TheBaselineAdoptsADatabaseThatPredatesTheLedger()
    {
        using TempDirectory root = new();
        string path = Path.Combine(root.Path, "legacy.db");

        // A database the retired Initialize built: the current tables, user_version 4, no ledger.
        SqliteDatabase legacy = new(path);

        {
            using SqliteConnection connection = legacy.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText =
                "CREATE TABLE characters (id INTEGER PRIMARY KEY, name_normalized TEXT NOT NULL, account_id INTEGER, "
                + "level INTEGER NOT NULL DEFAULT 0, clan_id INTEGER, password_hash TEXT NOT NULL, updated_at TEXT "
                + "NOT NULL, data TEXT NOT NULL);"
                + "CREATE UNIQUE INDEX ux_characters_name ON characters (name_normalized);"
                + "CREATE INDEX ix_characters_level ON characters (level);"
                + "CREATE INDEX ix_characters_clan ON characters (clan_id);"
                + "CREATE TABLE bans (id INTEGER PRIMARY KEY, name TEXT NOT NULL, level INTEGER NOT NULL DEFAULT 0, "
                + "flags INTEGER NOT NULL DEFAULT 0);"
                + "PRAGMA user_version = 4;";
            command.ExecuteNonQuery();

            using SqliteCommand insert = connection.CreateCommand();
            insert.CommandText =
                "INSERT INTO characters (id, name_normalized, level, password_hash, updated_at, data) "
                + "VALUES (1, 'keeper', 12, 'phc', '2026-11-03T00:00:00Z', '{}');";
            insert.ExecuteNonQuery();
        }

        SqliteDatabase adopted = new(path);
        MigrationReport report = Apply(adopted, MigrationCatalog.Shipped);

        // The baseline is idempotent, so replaying it is what credits an existing file with version
        // 1 without touching its rows. The shape comparison that replaces this is the next
        // milestone's job.
        Assert.Equal(1, report.Version);
        Assert.Equal(1L, UserVersion(adopted));
        Assert.Equal(1L, Scalar(adopted, "SELECT COUNT(*) FROM characters WHERE name_normalized = 'keeper';"));
    }

    private static MigrationReport Apply(SqliteDatabase database, MigrationCatalog catalog) =>
        MigrationRunner.Apply(database, catalog, NullLogger.Instance, TimeProvider.System);

    private static string WriteScript(string root, string folder, string up, string? down = null)
    {
        string directory = Path.Combine(root, folder);
        Directory.CreateDirectory(directory);

        File.WriteAllText(Path.Combine(directory, MigrationScript.UpFileName), up);
        File.WriteAllText(Path.Combine(directory, MigrationScript.DownFileName), down ?? "SELECT 1;");

        return directory;
    }

    private static long Scalar(SqliteDatabase database, string sql)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static long UserVersion(SqliteDatabase database) => Scalar(database, "PRAGMA user_version;");

    private static IReadOnlyList<long> LedgerVersions(SqliteDatabase database)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT version FROM schema_migrations ORDER BY version;";

        List<long> versions = [];

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            versions.Add(reader.GetInt64(0));
        }

        return versions;
    }
}
