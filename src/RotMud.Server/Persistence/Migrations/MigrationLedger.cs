using System.Globalization;
using Microsoft.Data.Sqlite;

namespace RotMud.Server.Persistence.Migrations;

/// <summary>One row of <c>schema_migrations</c>: a version this database has applied.</summary>
/// <param name="Version">Version number.</param>
/// <param name="Name">Directory name after the digits.</param>
/// <param name="Checksum">Lowercase hex SHA-256 <c>up.sql</c> had when it ran.</param>
/// <param name="AppliedAt">When the script ran, as an ISO 8601 UTC stamp.</param>
/// <param name="DownChecksum">
/// Lowercase hex SHA-256 <c>down.sql</c> had when it ran, or null for a row written before the
/// ledger kept it.
/// </param>
public sealed record AppliedMigration(
    int Version,
    string Name,
    string Checksum,
    string AppliedAt,
    string? DownChecksum = null);

/// <summary>
/// The <c>schema_migrations</c> table: what ran, when, and against which bytes.
/// </summary>
/// <remarks>
/// The table is the authority. <c>PRAGMA user_version</c> mirrors the newest applied version so a
/// check stays one read, but every decision the runner makes is taken from these rows, because the
/// stamp alone cannot say whether a database was migrated by this build or merely claims to be.
/// </remarks>
public static class MigrationLedger
{
    /// <summary>Ledger table name.</summary>
    public const string TableName = "schema_migrations";

    /// <summary>Column added after the ledger shipped, kept here rather than in a script.</summary>
    public const string DownChecksumColumn = "down_checksum";

    private const string CreateTable =
        """
        CREATE TABLE IF NOT EXISTS schema_migrations (
            version       INTEGER PRIMARY KEY,
            name          TEXT    NOT NULL,
            checksum      TEXT    NOT NULL,
            applied_at    TEXT    NOT NULL,
            down_checksum TEXT
        );
        """;

    /// <summary>Creates the ledger when it is missing, and brings an older one up to shape.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="transaction">Transaction the creation belongs to, or null for none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is null.</exception>
    /// <remarks>
    /// The ledger is the one table the runner owns outright, so its own shape is maintained here
    /// rather than in a version: a script that alters the ledger would have to run before the
    /// ledger can record it, which cannot work. Adding a column is idempotent and costs one pragma
    /// per boot, and it means a file written by an older build gains the new column without a
    /// version that would appear in every history as a no-op.
    /// </remarks>
    public static void Ensure(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(connection);

        using (SqliteCommand command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = CreateTable;
            command.ExecuteNonQuery();
        }

        if (!HasColumn(connection, transaction, DownChecksumColumn))
        {
            using SqliteCommand alter = connection.CreateCommand();
            alter.Transaction = transaction;
            alter.CommandText = $"ALTER TABLE {TableName} ADD COLUMN {DownChecksumColumn} TEXT;";
            alter.ExecuteNonQuery();
        }
    }

    /// <summary>Whether one column is present in the ledger.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="transaction">Transaction the read belongs to, or null for none.</param>
    /// <param name="column">Column name to look for.</param>
    /// <returns><see langword="true"/> when the column exists.</returns>
    private static bool HasColumn(SqliteConnection connection, SqliteTransaction? transaction, string column)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"PRAGMA table_info({TableName});";

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), column, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reads every applied version.</summary>
    /// <param name="connection">Open connection with the ledger present.</param>
    /// <returns>Rows in ascending version order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is null.</exception>
    public static IReadOnlyList<AppliedMigration> Read(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        using SqliteCommand command = connection.CreateCommand();
        // A ledger written by a build that did not keep the down checksum still reads: the column
        // is absent, so every row reports null and no row is blamed for a hash it never had.
        string downChecksum = HasColumn(connection, transaction: null, DownChecksumColumn)
            ? DownChecksumColumn
            : "NULL";

        command.CommandText =
            $"SELECT version, name, checksum, applied_at, {downChecksum} "
            + $"FROM {TableName} ORDER BY version;";

        List<AppliedMigration> rows = [];

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            rows.Add(new AppliedMigration(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4)));
        }

        return rows;
    }

    /// <summary>Whether one version is already recorded, read inside the caller's transaction.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="transaction">Transaction the check belongs to.</param>
    /// <param name="version">Version to look for.</param>
    /// <returns><see langword="true"/> when the row is there.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static bool Contains(SqliteConnection connection, SqliteTransaction transaction, int version)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT 1 FROM schema_migrations WHERE version = @version;";
        command.Parameters.AddWithValue("@version", version);

        return command.ExecuteScalar() is not null;
    }

    /// <summary>Records one applied version, inside the caller's transaction.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="transaction">Transaction the row belongs to.</param>
    /// <param name="script">Version that just ran.</param>
    /// <param name="appliedAt">Stamp to record.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static void Record(
        SqliteConnection connection,
        SqliteTransaction transaction,
        MigrationScript script,
        DateTimeOffset appliedAt)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(script);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            """
            INSERT INTO schema_migrations (version, name, checksum, applied_at, down_checksum)
            VALUES (@version, @name, @checksum, @applied, @downChecksum);
            """;

        command.Parameters.AddWithValue("@version", script.Version);
        command.Parameters.AddWithValue("@name", script.Name);
        command.Parameters.AddWithValue("@checksum", script.Checksum);
        command.Parameters.AddWithValue("@downChecksum", script.DownChecksum);
        command.Parameters.AddWithValue(
            "@applied",
            appliedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

        command.ExecuteNonQuery();
    }

    /// <summary>Whether the file carries a ledger at all.</summary>
    /// <param name="connection">Open connection.</param>
    /// <returns><see langword="false"/> for a file that predates the runner or has no shape yet.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is null.</exception>
    public static bool Exists(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @name;";
        command.Parameters.AddWithValue("@name", TableName);

        return command.ExecuteScalar() is not null;
    }

    /// <summary>Removes one row, inside the caller's transaction.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="transaction">Transaction the removal belongs to.</param>
    /// <param name="version">Version being reverted.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static void Delete(SqliteConnection connection, SqliteTransaction transaction, int version)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM schema_migrations WHERE version = @version;";
        command.Parameters.AddWithValue("@version", version);

        command.ExecuteNonQuery();
    }

    /// <summary>Reads the newest applied version below one that is being reverted.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="transaction">Transaction the read belongs to.</param>
    /// <param name="version">Version about to leave the ledger.</param>
    /// <returns>The newest remaining version, or zero when nothing is left.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static int NewestBelow(SqliteConnection connection, SqliteTransaction transaction, int version)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT MAX(version) FROM schema_migrations WHERE version < @version;";
        command.Parameters.AddWithValue("@version", version);

        return command.ExecuteScalar() is long newest ? (int)newest : 0;
    }

    /// <summary>Reads the newest applied version, or zero when the database has applied nothing.</summary>
    /// <param name="connection">Open connection with the ledger present.</param>
    /// <returns>The newest version, or zero.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is null.</exception>
    public static int NewestVersion(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT MAX(version) FROM schema_migrations;";

        // MAX over an empty table is NULL rather than zero, which is the only case that matters here.
        return command.ExecuteScalar() is long newest ? (int)newest : 0;
    }
}
