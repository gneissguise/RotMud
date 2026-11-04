using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace RotMud.Server.Persistence.Migrations;

/// <summary>What one run of the ledger did.</summary>
/// <param name="Applied">Versions this run applied.</param>
/// <param name="Skipped">Versions another runner had already applied when this one reached them.</param>
/// <param name="Version">Newest applied version afterwards, or zero for an untouched file.</param>
public sealed record MigrationReport(int Applied, int Skipped, int Version)
{
    /// <summary>A report for a run that had nothing to do, which is what a disabled pass returns.</summary>
    public static MigrationReport None { get; } = new(0, 0, 0);
}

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
    /// <returns>What the run did.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="MigrationException">The ledger and the scripts cannot agree.</exception>
    public static MigrationReport Apply(
        SqliteDatabase database,
        MigrationCatalog migrations,
        ILogger? logger = null,
        TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(migrations);

        ILogger log = logger ?? NullLogger.Instance;
        DateTimeOffset now = (clock ?? TimeProvider.System).GetUtcNow();

        using SqliteConnection connection = database.Open();
        MigrationLedger.Ensure(connection);

        IReadOnlyList<AppliedMigration> applied = MigrationLedger.Read(connection);

        CheckLedgerMatchesScripts(applied, migrations);

        int appliedNow = 0;
        int skipped = 0;

        foreach (MigrationScript script in migrations.Scripts)
        {
            if (applied.Any(row => row.Version == script.Version))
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

        return new MigrationReport(appliedNow, skipped, version);
    }

    /// <summary>Refuses a ledger that this build cannot continue from.</summary>
    /// <param name="applied">Rows in the ledger.</param>
    /// <param name="migrations">Scripts this build ships.</param>
    /// <exception cref="MigrationException">The ledger is not a prefix of the scripts.</exception>
    private static void CheckLedgerMatchesScripts(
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

            using (SqliteCommand stamp = connection.CreateCommand())
            {
                stamp.Transaction = transaction;
                stamp.CommandText = $"PRAGMA user_version = {script.Version.ToString(CultureInfo.InvariantCulture)};";
                stamp.ExecuteNonQuery();
            }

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
}
