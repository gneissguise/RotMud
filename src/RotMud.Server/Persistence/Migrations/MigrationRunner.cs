using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace RotMud.Server.Persistence.Migrations;

/// <summary>What one run of the ledger did.</summary>
/// <param name="Applied">Versions this run applied.</param>
/// <param name="Skipped">Versions another runner had already applied when this one reached them.</param>
/// <param name="Version">Newest applied version afterwards, or zero for an untouched file.</param>
/// <param name="Pending">Versions this build ships that the file does not have, for example because a
/// ceiling stopped the run.</param>
public sealed record MigrationReport(int Applied, int Skipped, int Version, int Pending = 0)
{
    /// <summary>A report for a run that had nothing to do, which is what a disabled pass returns.</summary>
    public static MigrationReport None { get; } = new(0, 0, 0);
}

/// <summary>What one rollback did.</summary>
/// <param name="Reverted">Versions this run reverted.</param>
/// <param name="Skipped">Versions another runner had already reverted when this one reached them.</param>
/// <param name="Version">Newest applied version afterwards, or zero for an empty file.</param>
public sealed record RollbackReport(int Reverted, int Skipped, int Version);

/// <summary>Something about the migration set makes the database unmanageable, and the boot stops.</summary>
public sealed class MigrationException : Exception
{
    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What is wrong, in the terms the operator has to act on.</param>
    public MigrationException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the failure behind it.</summary>
    /// <param name="message">What is wrong.</param>
    /// <param name="innerException">The statement that failed.</param>
    public MigrationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Applies the versioned scripts in order and records each one in the ledger.
/// </summary>
/// <remarks>
/// <para>
/// The runner only ever rolls forward. Boot calls it before anything reads a store, and undo is an
/// operator verb with a target version, so an automatic start can never delete a row.
/// </para>
/// <para>
/// Each script runs inside one <c>BEGIN IMMEDIATE</c> transaction that also records its ledger row
/// and moves <c>PRAGMA user_version</c>, so a statement that fails leaves the file exactly at the
/// version before it. The version is re-checked inside that transaction, which is what makes two
/// processes racing on one file apply each script once rather than twice.
/// </para>
/// <para>
/// Two things are refused rather than repaired. A ledger row whose checksum no longer matches the
/// script on disk means an applied script was edited, which forks history: the fix is a new
/// version, never a rewrite. And a ledger that is not a prefix of the scripts means the file was
/// migrated by a build that knows more versions than this one, which is the schema equivalent of a
/// character document from a newer build.
/// </para>
/// </remarks>
public static class MigrationRunner
{
    /// <summary>Applies every pending version, oldest first.</summary>
    /// <param name="database">Database to migrate.</param>
    /// <param name="migrations">Versions this build ships.</param>
    /// <param name="logger">Receives a line per applied version.</param>
    /// <param name="clock">Clock for the <c>applied_at</c> stamps.</param>
    /// <param name="toVersion">Highest version to reach, or null for every pending one.</param>
    /// <returns>What the run did.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="MigrationException">The ledger and the scripts cannot agree.</exception>
    public static MigrationReport Apply(
        SqliteDatabase database,
        MigrationCatalog migrations,
        ILogger? logger = null,
        TimeProvider? clock = null,
        int? toVersion = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(migrations);

        ILogger log = logger ?? NullLogger.Instance;
        DateTimeOffset now = (clock ?? TimeProvider.System).GetUtcNow();

        using SqliteConnection connection = database.Open();

        // Nothing is written before this decision is taken. A file that has tables and an empty
        // ledger predates the runner, so it is adopted rather than migrated: the first version is
        // credited only once its shape proves it already ran, and a refusal leaves the file alone.
        IReadOnlyList<AppliedMigration> applied;

        if (MigrationLedger.Exists(connection))
        {
            // An older build's ledger may be missing a column this one records, so it is brought
            // up to shape before it is read. A file with no ledger is left alone until the adoption
            // decision below, because a refusal must not create one.
            MigrationLedger.Ensure(connection);
            applied = MigrationLedger.Read(connection);
        }
        else
        {
            applied = [];
        }

        if (applied.Count == 0 && migrations.Scripts.Count > 0 && HasUserTables(connection))
        {
            Adopt(connection, migrations.Scripts[0], now, log);
            applied = MigrationLedger.Read(connection);
        }
        else
        {
            MigrationLedger.Ensure(connection);
        }

        CheckLedgerMatchesScripts(applied, migrations);
        CheckStamp(connection, applied);

        int appliedNow = 0;
        int skipped = 0;

        foreach (MigrationScript script in migrations.Scripts)
        {
            if (applied.Any(row => row.Version == script.Version))
            {
                continue;
            }

            if (toVersion is { } ceiling && script.Version > ceiling)
            {
                continue;
            }

            if (ApplyOne(connection, script, now))
            {
                appliedNow++;
                log.LogInformation("Applied migration {Version}.", script.Label);
            }
            else
            {
                skipped++;
            }
        }

        int version = MigrationLedger.NewestVersion(connection);

        int pending = 0;

        foreach (MigrationScript script in migrations.Scripts)
        {
            pending += script.Version > version ? 1 : 0;
        }

        return new MigrationReport(appliedNow, skipped, version, pending);
    }

    /// <summary>Reverts every version above a target, newest first.</summary>
    /// <param name="database">Database to roll back.</param>
    /// <param name="migrations">Versions this build ships.</param>
    /// <param name="toVersion">Version to end at. Zero empties the file.</param>
    /// <param name="force">Whether to allow a target below the oldest version this build ships.</param>
    /// <param name="logger">Receives a line per reverted version.</param>
    /// <returns>What the rollback did.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="MigrationException">The ledger, the target, or a statement says no.</exception>
    /// <remarks>
    /// This is the operator's way back and never boot's: a start can only ever roll forward, so a
    /// restart can never delete a row. Each <c>down.sql</c> runs inside its own
    /// <c>BEGIN IMMEDIATE</c> transaction with its ledger row removed and the stamp lowered inside
    /// it, and the ledger row is re-checked first, so two processes racing cannot revert a version
    /// twice.
    /// </remarks>
    public static RollbackReport Downgrade(
        SqliteDatabase database,
        MigrationCatalog migrations,
        int toVersion,
        bool force = false,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(migrations);

        ILogger log = logger ?? NullLogger.Instance;

        if (toVersion < 0)
        {
            throw new MigrationException(
                $"A target version cannot be negative, and {toVersion.ToString(CultureInfo.InvariantCulture)} is.");
        }

        using SqliteConnection connection = database.Open();
        MigrationLedger.Ensure(connection);

        IReadOnlyList<AppliedMigration> applied = MigrationLedger.Read(connection);

        CheckLedgerMatchesScripts(applied, migrations);
        CheckStamp(connection, applied);

        int current = applied.Count == 0 ? 0 : applied[^1].Version;

        if (toVersion >= current)
        {
            return new RollbackReport(0, 0, current);
        }

        int oldest = migrations.Scripts[0].Version;

        if (toVersion < oldest && !force)
        {
            throw new MigrationException(
                $"Reverting to version {toVersion.ToString(CultureInfo.InvariantCulture)} runs "
                + $"{migrations.Scripts[0].Label}, which is the baseline and drops every table. Pass --force if "
                + "that is what you want, and take a backup first.");
        }

        int reverted = 0;
        int skipped = 0;

        foreach (AppliedMigration row in applied.Reverse())
        {
            if (row.Version <= toVersion)
            {
                break;
            }

            MigrationScript script = migrations.Find(row.Version)
                ?? throw new MigrationException(
                    $"The ledger holds version {row.Version.ToString(CultureInfo.InvariantCulture)} but this build "
                    + "ships no script for it, so it cannot be reverted here.");

            if (RevertOne(connection, script))
            {
                reverted++;
                log.LogInformation("Reverted migration {Version}.", script.Label);
            }
            else
            {
                skipped++;
            }
        }

        return new RollbackReport(reverted, skipped, MigrationLedger.NewestVersion(connection));
    }

    /// <summary>Whether the file already holds tables a version would have created.</summary>
    /// <param name="connection">Open connection with the ledger present.</param>
    /// <returns><see langword="true"/> when there is game state to protect.</returns>
    private static bool HasUserTables(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT 1 FROM sqlite_master
            WHERE type = 'table'
              AND name NOT LIKE 'sqlite\_%' ESCAPE '\'
              AND name <> 'schema_migrations'
            LIMIT 1;
            """;

        return command.ExecuteScalar() is not null;
    }

    /// <summary>
    /// Credits a pre-ledger database with the first version, after proving its shape is that version.
    /// </summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="baseline">First version this build ships.</param>
    /// <param name="now">Stamp to record.</param>
    /// <param name="log">Logger for the adoption line.</param>
    /// <returns>Nothing. It either records the version or throws.</returns>
    /// <exception cref="MigrationException">
    /// The live shape is not what the first version creates, so nothing is credited.
    /// </exception>
    /// <remarks>
    /// Replaying the baseline would also converge a matching file, because every statement in it is
    /// <c>IF NOT EXISTS</c>. It would also credit a file that merely looks close: a table missing a
    /// column would be left alone and the ledger would claim the shape was current. Comparing first
    /// turns that from a silent credit into a refusal that names what is wrong.
    /// </remarks>
    private static void Adopt(
        SqliteConnection connection,
        MigrationScript baseline,
        DateTimeOffset now,
        ILogger log)
    {
        SchemaShape live = SchemaShape.Capture(connection);
        IReadOnlyList<string> differences = live.CompareTo(SchemaShape.FromScript(baseline));

        if (differences.Count > 0)
        {
            const int Shown = 8;

            string detail = string.Join("; ", differences.Take(Shown));

            throw new MigrationException(
                $"This database has tables but no migration ledger, and its shape is not the one "
                + $"{baseline.Label} creates, so it cannot be adopted: {detail}"
                + (differences.Count > Shown
                    ? $"; and {(differences.Count - Shown).ToString(CultureInfo.InvariantCulture)} more"
                    : "")
                + ". Restore a backup, or start from an empty file and let the scripts build it.");
        }

        using SqliteTransaction transaction = connection.BeginTransaction(
            System.Data.IsolationLevel.Serializable,
            deferred: false);

        try
        {
            // The ledger is created inside the transaction, so a failure here leaves the file as
            // unmanaged as it was.
            MigrationLedger.Ensure(connection, transaction);
            MigrationLedger.Record(connection, transaction, baseline, now);
            Stamp(connection, transaction, baseline.Version);
            transaction.Commit();
        }
        catch
        {
            try
            {
                transaction.Rollback();
            }
            catch (InvalidOperationException)
            {
                // The transaction was already rolled back by the provider when the statement failed.
            }

            throw;
        }

        log.LogInformation(
            "Adopted the existing database at {Version}; its shape matches the script.",
            baseline.Label);
    }

    /// <summary>Refuses a ledger that this build cannot continue from.</summary>
    /// <param name="applied">Rows in the ledger.</param>
    /// <param name="migrations">Scripts this build ships.</param>
    /// <exception cref="MigrationException">The ledger is not a prefix of the scripts.</exception>
    /// <remarks>
    /// Public so the operator verbs can ask the same question the boot does. `status` that answered
    /// "applied" for a fork would be a health check that lies.
    /// </remarks>
    internal static void CheckLedgerMatchesScripts(
        IReadOnlyList<AppliedMigration> applied,
        MigrationCatalog migrations)
    {
        if (applied.Count > migrations.Scripts.Count)
        {
            AppliedMigration newest = applied[^1];

            throw new MigrationException(
                $"This database is at version {newest.Version.ToString(CultureInfo.InvariantCulture)}, and this "
                + $"build knows {migrations.NewestVersion.ToString(CultureInfo.InvariantCulture)}. It was "
                + "migrated by a newer build, and going back needs the scripts that build shipped.");
        }

        for (int index = 0; index < applied.Count; index++)
        {
            MigrationScript script = migrations.Scripts[index];

            if (script.Version != applied[index].Version)
            {
                throw new MigrationException(
                    $"The migration ledger holds version {applied[index].Version.ToString(CultureInfo.InvariantCulture)} "
                    + $"where this build expects {script.Label}. The database was not migrated by these scripts, "
                    + "so it cannot be continued from here.");
            }

            if (!string.Equals(script.Checksum, applied[index].Checksum, StringComparison.Ordinal))
            {
                throw new MigrationException(
                    $"Migration {script.Label} was applied with checksum {applied[index].Checksum} and the script on "
                    + $"disk is {script.Checksum}. An applied script is history and cannot be edited: add a new "
                    + "version that changes the same thing.");
            }

            // Rows written before the ledger kept this are null, and a null cannot be checked
            // without pretending the current file is what ran.
            if (applied[index].DownChecksum is { } recorded
                && !string.Equals(script.DownChecksum, recorded, StringComparison.Ordinal))
            {
                throw new MigrationException(
                    $"Migration {script.Label} was applied with {MigrationScript.DownFileName} checksum {recorded} and "
                    + $"the file on disk is {script.DownChecksum}. The way out of a version is history too: add a "
                    + "new version that changes the same thing.");
            }
        }
    }

    /// <summary>Refuses a ledger and a <c>user_version</c> stamp that disagree.</summary>
    /// <param name="connection">Open connection with the ledger present.</param>
    /// <param name="applied">Rows in the ledger.</param>
    /// <exception cref="MigrationException">The two disagree, so neither can be trusted.</exception>
    /// <remarks>
    /// <c>PRAGMA user_version</c> is written with every apply and every revert so an outside tool
    /// can see the level with one read. Nothing used to read it back, which left two records of the
    /// same fact that could drift apart silently. It is checked here instead, so the stamp is either
    /// true or the file stops.
    /// </remarks>
    internal static void CheckStamp(SqliteConnection connection, IReadOnlyList<AppliedMigration> applied)
    {
        ArgumentNullException.ThrowIfNull(connection);

        int expected = applied.Count == 0 ? 0 : applied[^1].Version;
        int recorded;

        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA user_version;";
            recorded = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        if (recorded != expected)
        {
            throw new MigrationException(
                $"The ledger's newest version is {expected.ToString(CultureInfo.InvariantCulture)} and PRAGMA "
                + $"user_version says {recorded.ToString(CultureInfo.InvariantCulture)}. The file was written by "
                + "something that did not keep the two in step, so neither can be trusted: restore a backup, or "
                + "rebuild it from the scripts.");
        }
    }

    /// <summary>Applies one version in its own transaction.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="script">Version to apply.</param>
    /// <param name="now">Stamp to record.</param>
    /// <returns><see langword="false"/> when another runner applied it first.</returns>
    /// <exception cref="MigrationException">A statement failed, and the transaction was rolled back.</exception>
    private static bool ApplyOne(SqliteConnection connection, MigrationScript script, DateTimeOffset now)
    {
        // deferred: false is BEGIN IMMEDIATE, so the write lock is taken before the ledger is read.
        using SqliteTransaction transaction = connection.BeginTransaction(
            System.Data.IsolationLevel.Serializable,
            deferred: false);

        try
        {
            if (MigrationLedger.Contains(connection, transaction, script.Version))
            {
                transaction.Rollback();
                return false;
            }

            using (SqliteCommand up = connection.CreateCommand())
            {
                up.Transaction = transaction;
                up.CommandText = script.UpSql;
                up.ExecuteNonQuery();
            }

            MigrationLedger.Record(connection, transaction, script, now);

            Stamp(connection, transaction, script.Version);

            transaction.Commit();

            return true;
        }
        catch (Exception exception) when (exception is not MigrationException)
        {
            try
            {
                transaction.Rollback();
            }
            catch (InvalidOperationException)
            {
                // The transaction was already rolled back by the provider when the statement failed.
            }

            throw new MigrationException(
                $"Migration {script.Label} failed and was rolled back, so the database is still at the version "
                + $"before it: {exception.Message}",
                exception);
        }
    }

    /// <summary>Reverts one version in its own transaction.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="script">Version to revert.</param>
    /// <returns><see langword="false"/> when another runner reverted it first.</returns>
    /// <exception cref="MigrationException">A statement failed, and the transaction was rolled back.</exception>
    private static bool RevertOne(SqliteConnection connection, MigrationScript script)
    {
        using SqliteTransaction transaction = connection.BeginTransaction(
            System.Data.IsolationLevel.Serializable,
            deferred: false);

        try
        {
            if (!MigrationLedger.Contains(connection, transaction, script.Version))
            {
                transaction.Rollback();
                return false;
            }

            using (SqliteCommand down = connection.CreateCommand())
            {
                down.Transaction = transaction;
                down.CommandText = script.DownSql;
                down.ExecuteNonQuery();
            }

            MigrationLedger.Delete(connection, transaction, script.Version);
            Stamp(connection, transaction, MigrationLedger.NewestBelow(connection, transaction, script.Version));

            transaction.Commit();

            return true;
        }
        catch (Exception exception) when (exception is not MigrationException)
        {
            try
            {
                transaction.Rollback();
            }
            catch (InvalidOperationException)
            {
                // The transaction was already rolled back by the provider when the statement failed.
            }

            throw new MigrationException(
                $"Reverting {script.Label} failed and was rolled back, so the database is still at the version "
                + $"before it: {exception.Message}",
                exception);
        }
    }

    /// <summary>Mirrors a version into <c>PRAGMA user_version</c>, inside the caller's transaction.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="transaction">Transaction the stamp belongs to.</param>
    /// <param name="version">Version to record, or zero for an empty file.</param>
    private static void Stamp(SqliteConnection connection, SqliteTransaction transaction, int version)
    {
        using SqliteCommand stamp = connection.CreateCommand();
        stamp.Transaction = transaction;
        stamp.CommandText = $"PRAGMA user_version = {version.ToString(CultureInfo.InvariantCulture)};";
        stamp.ExecuteNonQuery();
    }
}
