using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;
using RotMud.Server.Security;

namespace RotMud.Tests.Integration;

/// <summary>
/// The migration runner: the format, the ledger, the order, and the two refusals.
/// </summary>
/// <remarks>
/// Every case builds its own script tree in a temporary directory and its own database file, so the
/// catalogue under test is the one the case wrote. The shipped set is exercised separately, because
/// that one is the artifact the game actually boots from.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Slow")]
public class MigrationTests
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
    public void ASeededRosterStandsTheLegacyImportDown()
    {
        using TempDirectory root = new();
        string scripts = Path.Combine(root.Path, "scripts");
        string database = Path.Combine(root.Path, "seeded.db");

        WriteScript(
            scripts,
            "0001_wizlist",
            "CREATE TABLE wizlist (ordinal INTEGER PRIMARY KEY, name TEXT NOT NULL COLLATE NOCASE, level INTEGER NOT NULL);");

        WriteScript(
            scripts,
            "0002_seed_roster",
            "INSERT INTO wizlist (ordinal, name, level) VALUES (0, 'Zephyr', 108);",
            "DELETE FROM wizlist WHERE name = 'Zephyr';");

        SqliteDatabase store = new(database);
        Assert.Equal(2, Apply(store, MigrationCatalog.Load(scripts)).Applied);

        // A legacy file is still sitting there, as it would on a database that predates the
        // snapshots, and the seeded row is what decides whether it is read.
        string boards = Path.Combine(root.Path, "boards");
        Directory.CreateDirectory(boards);
        File.WriteAllText(Path.Combine(boards, WizListRepository.FileName), "Aurora 110\n");

        WizList roster = new();
        WizListRepository.Load(roster, store);

        int imported = LegacyImport.Wizards(roster, store, boards, NullLogger.Instance);

        Assert.Equal(0, imported);
        Assert.Single(roster.Entries);
        Assert.Equal("Zephyr", roster.Entries[0].Name);
        Assert.Equal(1L, Scalar(store, "SELECT COUNT(*) FROM wizlist;"));
    }

    [Fact]
    public void TheBaselineAdoptsADatabaseThatPredatesTheLedger()
    {
        using TempDirectory root = new();
        string path = Path.Combine(root.Path, "legacy.db");

        // Exactly what the retired Initialize built: the whole shape, user_version 4, no ledger.
        CreateLegacyDatabase(path);
        Assert.Equal(4L, UserVersion(new SqliteDatabase(path)));

        SqliteDatabase adopted = new(path);

        MigrationReport report = Apply(adopted, MigrationCatalog.Shipped);

        // Adoption records the baseline rather than running it, so the only script that ran is the
        // one shipped after it, and the character the file already held is still there.
        Assert.Equal(1, report.Applied);
        Assert.Equal(MigrationCatalog.Shipped.NewestVersion, report.Version);
        Assert.Equal((long)report.Version, UserVersion(adopted));
        Assert.Equal(1L, Scalar(adopted, "SELECT COUNT(*) FROM characters WHERE name_normalized = 'keeper';"));
        Assert.Equal(3L, Scalar(adopted, "SELECT COUNT(*) FROM characters;"));
        Assert.Equal((long)report.Version, Scalar(adopted, "SELECT COUNT(*) FROM schema_migrations;"));
    }

    [Fact]
    public void TheBaselineAndTheRetiredScriptCreateTheSameShape()
    {
        using TempDirectory root = new();
        string legacyPath = Path.Combine(root.Path, "legacy.db");
        string migratedPath = Path.Combine(root.Path, "migrated.db");

        CreateLegacyDatabase(legacyPath);
        Apply(new SqliteDatabase(migratedPath), MigrationCatalog.Shipped);

        SchemaShape legacy = ShapeOf(legacyPath);
        SchemaShape migrated = ShapeOf(migratedPath);

        Assert.Empty(legacy.CompareTo(migrated));
        Assert.Empty(migrated.CompareTo(legacy));
        Assert.Contains("characters", legacy.TableNames);
    }

    [Fact]
    public void AFileWithAnExtraColumnIsRefusedAndNamesIt()
    {
        using TempDirectory root = new();
        string path = Path.Combine(root.Path, "extra.db");

        CreateLegacyDatabase(path);
        Execute(path, "ALTER TABLE characters ADD COLUMN stray TEXT;");

        MigrationException refusal = Assert.Throws<MigrationException>(
            () => Apply(new SqliteDatabase(path), MigrationCatalog.Shipped));

        Assert.Contains("cannot be adopted", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("extra column 'stray'", refusal.Message, StringComparison.Ordinal);

        // Nothing was written at all: no ledger table, and the stamp is still the old one.
        Assert.Equal(
            0L,
            Scalar(
                new SqliteDatabase(path),
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'schema_migrations';"));

        Assert.Equal(4L, UserVersion(new SqliteDatabase(path)));
        Assert.Equal(1L, Scalar(new SqliteDatabase(path), "SELECT COUNT(*) FROM characters;"));
    }

    [Fact]
    public void AFileMissingAColumnIsRefusedAndNamesIt()
    {
        using TempDirectory root = new();
        string path = Path.Combine(root.Path, "short.db");

        CreateLegacyDatabase(path);
        Execute(path, "ALTER TABLE characters DROP COLUMN account_id;");

        MigrationException refusal = Assert.Throws<MigrationException>(
            () => Apply(new SqliteDatabase(path), MigrationCatalog.Shipped));

        Assert.Contains("table 'characters' is missing column 'account_id'", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFileMissingATableIsRefusedAndNamesIt()
    {
        using TempDirectory root = new();
        string path = Path.Combine(root.Path, "partial.db");

        CreateLegacyDatabase(path);
        Execute(path, "DROP TABLE wizlist;");

        MigrationException refusal = Assert.Throws<MigrationException>(
            () => Apply(new SqliteDatabase(path), MigrationCatalog.Shipped));

        Assert.Contains("missing table 'wizlist'", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEditedDownScriptIsRefusedByItsOwnChecksum()
    {
        using TempDirectory root = new();
        string scripts = Path.Combine(root.Path, "scripts");
        string database = Path.Combine(root.Path, "forked-down.db");

        WriteScript(
            scripts,
            "0001_first",
            "CREATE TABLE first (id INTEGER PRIMARY KEY);",
            "DROP TABLE first;");

        SqliteDatabase store = new(database);
        Assert.Equal(1, Apply(store, MigrationCatalog.Load(scripts)).Applied);

        File.WriteAllText(
            Path.Combine(scripts, "0001_first", MigrationScript.DownFileName),
            "SELECT 1;");

        MigrationException refusal = Assert.Throws<MigrationException>(
            () => Apply(store, MigrationCatalog.Load(scripts)));

        // The way out of a version is history too: an edited down script is a fork, exactly as an
        // edited up script is.
        Assert.Contains("down.sql", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("history", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALedgerAndAStampThatDisagreeStopTheRun()
    {
        using TempDirectory root = new();
        string scripts = Path.Combine(root.Path, "scripts");
        string database = Path.Combine(root.Path, "drifted.db");

        WriteScript(scripts, "0001_first", "CREATE TABLE first (id INTEGER PRIMARY KEY);");

        SqliteDatabase store = new(database);
        Assert.Equal(1, Apply(store, MigrationCatalog.Load(scripts)).Applied);

        Execute(database, "PRAGMA user_version = 9;");

        MigrationException refusal = Assert.Throws<MigrationException>(
            () => Apply(store, MigrationCatalog.Load(scripts)));

        // The stamp is written with every apply and revert so an outside tool can read the level.
        // Nothing used to check it, which left two records of one fact free to drift.
        Assert.Contains("user_version says 9", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("newest version is 1", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALedgerFromBeforeTheDownChecksumIsReadAndBroughtUpToShape()
    {
        using TempDirectory root = new();
        string scripts = Path.Combine(root.Path, "scripts");
        string database = Path.Combine(root.Path, "old-ledger.db");

        WriteScript(
            scripts,
            "0001_first",
            "CREATE TABLE first (id INTEGER PRIMARY KEY);",
            "DROP TABLE first;");

        MigrationScript script = Assert.Single(MigrationCatalog.Load(scripts).Scripts);

        // Exactly the four-column ledger an older build wrote, with its row already recorded.
        Execute(
            database,
            "CREATE TABLE schema_migrations ("
            + "version INTEGER PRIMARY KEY, name TEXT NOT NULL, checksum TEXT NOT NULL, "
            + "applied_at TEXT NOT NULL);");
        Execute(
            database,
            "INSERT INTO schema_migrations (version, name, checksum, applied_at) VALUES (1, 'first', '"
            + script.Checksum + "', '2026-11-03T00:00:00Z');");
        Execute(database, "CREATE TABLE first (id INTEGER PRIMARY KEY);");
        Execute(database, "PRAGMA user_version = 1;");

        SqliteDatabase store = new(database);

        // Nothing is pending, and the row cannot be checked against a down hash it never had, so
        // the run succeeds and the column is added for the rows that follow.
        Assert.Equal(0, Apply(store, MigrationCatalog.Load(scripts)).Applied);
        Assert.Equal(
            1L,
            Scalar(
                store,
                "SELECT COUNT(*) FROM pragma_table_info('schema_migrations') WHERE name = 'down_checksum';"));
    }

    [Fact]
    public async Task AFreshFileGainsTheSeedAndAStaffRowThatCannotAuthenticate()
    {
        using TempDirectory root = new();
        SqliteDatabase database = new(Path.Combine(root.Path, "seeded.db"));

        MigrationReport report = Apply(database, MigrationCatalog.Shipped);

        Assert.Equal(2, report.Version);
        Assert.Equal(2L, Scalar(database, "SELECT COUNT(*) FROM characters;"));

        long webberLevel = Scalar(database, "SELECT level FROM characters WHERE name_normalized = 'webber';");

        Assert.Equal(1L, webberLevel);
        Assert.True(webberLevel < Levels.Immortal, "webber is the mortal test character");
        Assert.Equal(
            110L,
            Scalar(database, "SELECT level FROM characters WHERE name_normalized = 'torvold';"));
        Assert.Empty(Text(database, "SELECT password_hash FROM characters WHERE name_normalized = 'torvold';"));

        CharacterRepository repository = new(database);
        CharacterSaveData? loaded = await repository.LoadAsync("torvold", TestContext.Current.CancellationToken);

        Assert.NotNull(loaded);
        Assert.Equal(Levels.MaxLevel, loaded!.Level);
        Assert.Equal(CharacterSaveData.CurrentVersion, loaded.Version);

        // Both rows declare the shape this build writes: a fresh seed must not run a login migration.
        CharacterSaveData? mortal = await repository.LoadAsync("webber", TestContext.Current.CancellationToken);

        Assert.NotNull(mortal);
        Assert.Equal(CharacterSaveData.CurrentVersion, mortal!.Version);

        // The snapshot ships no credential, so the case stops at what a test can know without one:
        // the row exists, every password is refused against the empty hash, and a login attempt is
        // not mistaken for a new character.
        PersistentAuthenticator authenticator = new(
            repository,
            new CharacterCredentialVerifier(new Argon2idPasswordHasher(Argon2Options.CheapForTests), null),
            TimeProvider.System);

        LoginResult refused = await authenticator.AuthenticateAsync(
            new LoginRequest("Torvold", "not-the-password".AsMemory()),
            CancellationToken.None);

        Assert.Equal(LoginOutcome.Denied, refused.Outcome);
    }

    [Fact]
    public void TheSeedFillsTheGapsInADatabaseThatAlreadyHasCharacters()
    {
        using TempDirectory root = new();
        string path = Path.Combine(root.Path, "occupied.db");

        // The shape the retired Initialize built, holding a character that already owns id 1. An
        // exported id belongs to one file rather than to an account, so the snapshot has to insert
        // without one, or a played database would refuse it on a UNIQUE constraint.
        CreateLegacyDatabase(path);

        SqliteDatabase database = new(path);
        MigrationReport report = Apply(database, MigrationCatalog.Shipped);

        Assert.Equal(2, report.Version);
        Assert.Equal(3L, Scalar(database, "SELECT COUNT(*) FROM characters;"));
        Assert.Equal(
            2L,
            Scalar(
                database,
                "SELECT COUNT(*) FROM characters "
                + "WHERE name_normalized IN ('webber', 'torvold');"));
        Assert.Equal(
            12L,
            Scalar(database, "SELECT level FROM characters WHERE name_normalized = 'keeper';"));
    }

    [Fact]
    public async Task TheBootWarnsUntilTheSeededStaffRowIsSaved()
    {
        using TempDirectory root = new();
        string path = Path.Combine(root.Path, "noticed.db");
        SqliteDatabase database = new(path);

        Assert.Empty(SeedNotice.UntouchedStaff(database));

        Apply(database, MigrationCatalog.Shipped);

        // The shipped seed carries no credential, so a fresh file has nothing to say about it.
        Assert.Empty(SeedNotice.UntouchedStaff(database));

        // A file seeded by the earlier script still holds the hash, which is the case the warning
        // is for. webber sits below the immortal line, so only the staff row is worth a line.
        Execute(path, "UPDATE characters SET password_hash = 'phc' WHERE name_normalized = 'torvold';");

        Assert.Equal(["torvold"], SeedNotice.UntouchedStaff(database));

        CharacterRepository repository = new(database);
        CharacterSaveData? loaded = await repository.LoadAsync("torvold", TestContext.Current.CancellationToken);

        Assert.NotNull(loaded);

        // One save is enough: the row stops being the snapshot's. The stamp is the version's own
        // plus a second, because a save inside the same second the ledger recorded is
        // indistinguishable from no save at all, and the notice errs toward speaking.
        DateTimeOffset seeded = DateTimeOffset.Parse(
            Text(database, "SELECT applied_at FROM schema_migrations WHERE name = 'seed_characters';"),
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal);

        Assert.True(await repository.SaveAsync(loaded! with { SavedAt = seeded.AddSeconds(1) }, TestContext.Current.CancellationToken));
        Assert.Empty(SeedNotice.UntouchedStaff(database));
    }

    [Fact]
    public void AStaffRowDeletedByHandStopsBeingNoticed()
    {
        using TempDirectory root = new();
        string path = Path.Combine(root.Path, "deleted.db");
        SqliteDatabase database = new(path);

        Apply(database, MigrationCatalog.Shipped);

        Execute(path, "DELETE FROM characters WHERE name_normalized = 'torvold';");

        Assert.Empty(SeedNotice.UntouchedStaff(database));
    }

    [Fact]
    public void TheSeedRollsBackOnlyToTheRowsItCanPutBack()
    {
        using TempDirectory root = new();
        string path = Path.Combine(root.Path, "rolled.db");
        SqliteDatabase database = new(path);

        Apply(database, MigrationCatalog.Shipped);

        // A character created after the snapshot ran.
        Execute(
            path,
            "INSERT INTO characters (name_normalized, level, password_hash, updated_at, data) "
            + "VALUES ('newcomer', 2, 'phc', '2099-01-01T00:00:00Z', '{}');");

        RollbackReport rollback = MigrationRunner.Downgrade(database, MigrationCatalog.Shipped, 1);

        Assert.Equal(1, rollback.Reverted);
        Assert.Equal(1L, Scalar(database, "SELECT COUNT(*) FROM characters;"));

        // Rolling forward puts back exactly what the down script removed.
        Apply(database, MigrationCatalog.Shipped);
        Assert.Equal(3L, Scalar(database, "SELECT COUNT(*) FROM characters;"));

        // A seeded row somebody has since changed is not the version's to delete either.
        Execute(
            path,
            "UPDATE characters SET password_hash = 'changed' WHERE name_normalized = 'torvold';");

        MigrationRunner.Downgrade(database, MigrationCatalog.Shipped, 1);

        Assert.Equal(2L, Scalar(database, "SELECT COUNT(*) FROM characters;"));
        Assert.Equal(
            1L,
            Scalar(
                database,
                "SELECT COUNT(*) FROM characters WHERE name_normalized = 'torvold';"));
    }

    /// <summary>Builds a file the retired <c>Initialize</c> would have built.</summary>
    /// <param name="path">Database file to create.</param>
    private static void CreateLegacyDatabase(string path)
    {
        Execute(path, RetiredSchema);
        Execute(
            path,
            "INSERT INTO characters (id, name_normalized, level, password_hash, updated_at, data) "
            + "VALUES (1, 'keeper', 12, 'phc', '2026-11-03T00:00:00Z', '{}');");
    }

    private static SchemaShape ShapeOf(string path)
    {
        using SqliteConnection connection = new SqliteDatabase(path).Open();
        return SchemaShape.Capture(connection);
    }

    private static void Execute(string path, string sql)
    {
        using SqliteConnection connection = new SqliteDatabase(path).Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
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

    private static string Text(SqliteDatabase database, string sql)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        return (string)command.ExecuteScalar()!;
    }

    /// <summary>
    /// The DDL that used to live in <c>SqliteDatabase.SchemaScript</c>, kept verbatim so adoption and
    /// the baseline can be checked against the thing they replaced.
    /// </summary>
    /// <remarks>
    /// The indentation is part of the fixture rather than an accident of formatting. A raw string
    /// literal gave every statement eight leading spaces, and SQLite stores statement text exactly as
    /// it was written, so a file built by the retired constant has a <c>sqlite_master</c> that differs
    /// from the script's byte for byte even though the shapes are identical. That is precisely why
    /// adoption compares structure, and this reproduces the quirk instead of hiding it.
    /// </remarks>
    private const string RetiredSchema =
        """
                CREATE TABLE IF NOT EXISTS characters (
                    id              INTEGER PRIMARY KEY,
                    name_normalized TEXT    NOT NULL,
                    account_id      INTEGER,
                    level           INTEGER NOT NULL DEFAULT 0,
                    clan_id         INTEGER,
                    password_hash   TEXT    NOT NULL,
                    updated_at      TEXT    NOT NULL,
                    data            TEXT    NOT NULL,
                    CHECK (length(name_normalized) BETWEEN 1 AND 32),
                    CHECK (level BETWEEN 0 AND 110)
                );

                CREATE UNIQUE INDEX IF NOT EXISTS ux_characters_name   ON characters (name_normalized);
                CREATE INDEX        IF NOT EXISTS ix_characters_level  ON characters (level);
                CREATE INDEX        IF NOT EXISTS ix_characters_clan   ON characters (clan_id);

                CREATE TABLE IF NOT EXISTS bans (
                    id     INTEGER PRIMARY KEY,
                    name   TEXT    NOT NULL,
                    level  INTEGER NOT NULL DEFAULT 0,
                    flags  INTEGER NOT NULL DEFAULT 0,
                    CHECK (length(name) BETWEEN 1 AND 64)
                );

                CREATE UNIQUE INDEX IF NOT EXISTS ux_bans_name ON bans (name COLLATE NOCASE);

                -- One row per area a builder saved, holding the text AreaWriter produced. The corpus is
                -- read-only, so an edited area lives here and is laid over the loaded copy at boot. The
                -- key is the file name, which is the corpus identity of an area; the OLC number is
                -- derived from load order and is kept for the builder's benefit only.
                CREATE TABLE IF NOT EXISTS area_documents (
                    file_name  TEXT    PRIMARY KEY,
                    area_vnum  INTEGER NOT NULL,
                    text       TEXT    NOT NULL,
                    updated_at TEXT    NOT NULL,
                    CHECK (length(file_name) BETWEEN 1 AND 128)
                );

                -- Small named texts that are neither an area nor a character, such as the area.lst
                -- ordering a builder saved with asave list.
                CREATE TABLE IF NOT EXISTS world_documents (
                    name       TEXT PRIMARY KEY,
                    text       TEXT NOT NULL,
                    updated_at TEXT NOT NULL
                );

                -- One row per posted note, in board order. The boards used to be a file each; the text
                -- is the same record save_notes wrote, so a legacy file imports unchanged.
                CREATE TABLE IF NOT EXISTS notes (
                    kind      INTEGER NOT NULL,
                    seq       INTEGER NOT NULL,
                    sender    TEXT    NOT NULL,
                    date      TEXT    NOT NULL,
                    stamp     INTEGER NOT NULL,
                    recipient TEXT    NOT NULL,
                    subject   TEXT    NOT NULL,
                    body      TEXT    NOT NULL,
                    PRIMARY KEY (kind, seq),
                    CHECK (kind BETWEEN 0 AND 5),
                    CHECK (seq >= 0)
                );

                -- The bug, typo, dump, and shutdown lines, one row each.
                CREATE TABLE IF NOT EXISTS reports (
                    id      INTEGER PRIMARY KEY AUTOINCREMENT,
                    channel TEXT    NOT NULL,
                    stamp   TEXT    NOT NULL,
                    author  TEXT    NOT NULL,
                    text    TEXT    NOT NULL
                );

                CREATE INDEX IF NOT EXISTS ix_reports_channel ON reports (channel, id);

                -- The immortal roster, newest first, exactly the order wizlist prints.
                CREATE TABLE IF NOT EXISTS wizlist (
                    ordinal INTEGER PRIMARY KEY,
                    name    TEXT    NOT NULL COLLATE NOCASE,
                    level   INTEGER NOT NULL,
                    CHECK (level BETWEEN 0 AND 110)
                );

                CREATE UNIQUE INDEX IF NOT EXISTS ux_wizlist_name ON wizlist (name);

                PRAGMA user_version = 4;
        """;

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
