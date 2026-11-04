using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Server.Migrations;

/// <summary>What one <c>--migrate snapshot</c> produced.</summary>
/// <param name="Version">Version number the new directory carries.</param>
/// <param name="Name">Directory name after the digits.</param>
/// <param name="Directory">Absolute path of the directory that was created.</param>
/// <param name="Rows">Rows the snapshot inserts.</param>
/// <param name="Proof">What the round trip on a copy showed.</param>
public sealed record SnapshotResult(int Version, string Name, string Directory, int Rows, string Proof)
{
    /// <summary>Label of the version, as the ledger prints it.</summary>
    public string Label => TableColumn.Label(Version) + "_" + Name;
}

/// <summary>
/// Turns one table's rows into a version: a guarded <c>up.sql</c> and a matching <c>down.sql</c>.
/// </summary>
/// <remarks>
/// <para>
/// This is the shortcut for a job that otherwise takes a maintainer and a review to get right. The
/// hand-written character snapshot needed six corrections, and two of them were the kind that only
/// show up on a database that already holds the rows: exported surrogate ids collide, and a
/// <c>down.sql</c> keyed on a name deletes rows the version never inserted. Both are decisions this
/// class makes once, so nobody has to remember them again:
/// </para>
/// <list type="bullet">
/// <item>a rowid alias is dropped, because a surrogate id belongs to one file rather than to a row;</item>
/// <item>each row is inserted only when no row with the same natural key exists, so the version
/// fills gaps in a played database instead of failing on a UNIQUE constraint;</item>
/// <item>the down script deletes a row only while every column still holds the seeded value, so a
/// rollback can only remove what rolling forward puts back.</item>
/// </list>
/// <para>
/// The natural key is the table's single-column UNIQUE indexes, which is what makes a row findable
/// again; a table without one falls back to the whole row, which is correct and slower.
/// </para>
/// <para>
/// Writing files is the reason this class is the one exception to the one-writable-path rule. It is
/// a maintenance verb, run by an operator on a checkout: the serving process still writes only its
/// database, and the snapshot verb is never reached from a boot.
/// </para>
/// </remarks>
public static class SnapshotWriter
{
    /// <summary>Prefix (after the digits) of every content snapshot's directory.</summary>
    public const string NamePrefix = "seed_";

    /// <summary>Writes a version for one table and proves it round trips.</summary>
    /// <param name="databasePath">Database to read the rows from.</param>
    /// <param name="migrationsDirectory">Script directory the new version belongs to.</param>
    /// <param name="table">Table to snapshot.</param>
    /// <returns>What was written and what the proof showed.</returns>
    /// <exception cref="MigrationException">The table, the rows, or the directory says no.</exception>
    public static SnapshotResult Write(string databasePath, string migrationsDirectory, string table)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(migrationsDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(table);

        if (!IsTableName(table))
        {
            throw new MigrationException(
                $"'{table}' is not a table name this can turn into a version; use lowercase letters, "
                + "digits, and underscores.");
        }

        if (!File.Exists(databasePath))
        {
            throw new MigrationException($"There is no database at '{databasePath}' to snapshot.");
        }

        using SqliteConnection connection = new SqliteDatabase(databasePath).Open();

        if (!TableExists(connection, table))
        {
            throw new MigrationException($"There is no table named '{table}' in '{databasePath}'.");
        }

        IReadOnlyList<TableColumn> columns = TableColumn.Read(connection, table);

        if (columns.Count == 0)
        {
            throw new MigrationException($"'{table}' has no columns to snapshot.");
        }

        IReadOnlyList<TableColumn> written = [.. columns.Where(column => !column.IsSurrogate)];

        if (written.Count == 0)
        {
            throw new MigrationException(
                $"'{table}' holds nothing but its rowid, so there is no content to snapshot.");
        }

        IReadOnlyList<string> identity = IdentityOf(connection, table, columns, written);

        List<object?[]> rows = ReadRows(connection, table, written);

        if (rows.Count == 0)
        {
            throw new MigrationException(
                $"'{table}' holds no rows, so there is nothing to snapshot. A version that inserts nothing is "
                + "a placeholder, and an applied script can never be edited.");
        }

        int version = NextVersion(migrationsDirectory);
        string name = NamePrefix + table;
        string directory = Path.Combine(migrationsDirectory, TableColumn.Label(version) + "_" + name);

        if (Directory.Exists(directory))
        {
            throw new MigrationException($"'{directory}' already exists, so this will not overwrite it.");
        }

        if (SeededVersionOf(migrationsDirectory, name) is { } seeded)
        {
            throw new MigrationException(
                $"'{table}' already has a seeded version, {seeded}. Content in migrations is append only, so a "
                + "second snapshot of one table ships the union of both, and its down script cannot tell the "
                + "rows the earlier version wrote from its own. Write a version by hand that removes what "
                + $"{seeded} inserted, or snapshot a different table.");
        }

        string up = UpScript(version, name, table, writing: written, identity: identity, columns: columns, rows: rows);

        string down = DownScript(version, name, table, identity: identity, columns: written, rows: rows);

        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, MigrationScript.UpFileName), up, new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(directory, MigrationScript.DownFileName), down, new UTF8Encoding(false));

        string proof;

        try
        {
            proof = Prove(migrationsDirectory, version, table, rows.Count);
        }
        catch (MigrationException)
        {
            // A snapshot that cannot prove itself is not left behind for somebody to commit by mistake.
            Directory.Delete(directory, recursive: true);
            throw;
        }

        return new SnapshotResult(version, name, directory, rows.Count, proof);
    }

    private static bool IsTableName(string table)
    {
        if (table.Length is 0 or > 32 || !char.IsAsciiLetterLower(table[0]))
        {
            return false;
        }

        foreach (char character in table)
        {
            if (!char.IsAsciiLetterLower(character) && !char.IsAsciiDigit(character) && character != '_')
            {
                return false;
            }
        }

        return true;
    }

    private static bool TableExists(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @name;";
        command.Parameters.AddWithValue("@name", table);

        return command.ExecuteScalar() is not null;
    }

    /// <summary>Picks the columns a row can be recognised by.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="table">Table being snapshotted.</param>
    /// <param name="columns">Every column, including the surrogate.</param>
    /// <param name="written">Columns the snapshot writes, which exclude the surrogate.</param>
    /// <returns>The identity columns, or every written column when the table has no unique key.</returns>
    private static IReadOnlyList<string> IdentityOf(
        SqliteConnection connection,
        string table,
        IReadOnlyList<TableColumn> columns,
        IReadOnlyList<TableColumn> written)
    {
        HashSet<string> valid = [.. written.Select(column => column.Name)];

        List<string> unique = [];

        foreach (string candidate in TableColumn.UniqueColumns(connection, table))
        {
            if (valid.Contains(candidate) && !unique.Contains(candidate))
            {
                unique.Add(candidate);
            }
        }

        if (unique.Count > 0)
        {
            return unique;
        }

        // A composite primary key that is not a surrogate works too, and needs no index list.
        List<TableColumn> key = [.. columns.Where(column => column.KeyPosition > 0 && !column.IsSurrogate)];

        if (key.Count > 0)
        {
            return [.. key.Select(column => column.Name)];
        }

        return [.. written.Select(column => column.Name)];
    }

    private static List<object?[]> ReadRows(
        SqliteConnection connection,
        string table,
        IReadOnlyList<TableColumn> columns)
    {
        string columnList = string.Join(", ", columns.Select(column => SqlText.Quote(column.Name)));

        using SqliteCommand select = connection.CreateCommand();
        select.CommandText =
            "SELECT " + columnList + " FROM " + SqlText.Quote(table) + " ORDER BY "
            + SqlText.OrderBy(connection, table) + ";";

        List<object?[]> rows = [];

        using SqliteDataReader reader = select.ExecuteReader();

        while (reader.Read())
        {
            object?[] row = new object?[columns.Count];

            for (int index = 0; index < columns.Count; index++)
            {
                row[index] = reader.IsDBNull(index) ? null : reader.GetValue(index);
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>Finds a version that already seeds one table.</summary>
    /// <param name="migrationsDirectory">Directory to scan.</param>
    /// <param name="name">Directory name this writer would give the version.</param>
    /// <returns>The label of the earlier version, or null when the table has never been seeded.</returns>
    private static string? SeededVersionOf(string migrationsDirectory, string name)
    {
        if (!Directory.Exists(migrationsDirectory))
        {
            return null;
        }

        foreach (string directory in Directory.GetDirectories(migrationsDirectory))
        {
            if (MigrationScript.TryParseName(Path.GetFileName(directory), out int version, out string existing)
                && string.Equals(existing, name, StringComparison.Ordinal))
            {
                return TableColumn.Label(version) + "_" + existing;
            }
        }

        return null;
    }

    private static int NextVersion(string migrationsDirectory)
    {
        int newest = 0;

        if (Directory.Exists(migrationsDirectory))
        {
            foreach (string directory in Directory.GetDirectories(migrationsDirectory))
            {
                if (MigrationScript.TryParseName(Path.GetFileName(directory), out int version, out _))
                {
                    newest = Math.Max(newest, version);
                }
            }
        }

        return newest + 1;
    }

    private static string UpScript(
        int version,
        string name,
        string table,
        IReadOnlyList<TableColumn> writing,
        IReadOnlyList<string> identity,
        IReadOnlyList<TableColumn> columns,
        List<object?[]> rows)
    {
        StringBuilder sql = new();

        sql.Append("-- ").Append(TableColumn.Label(version)).Append('_').Append(name).Append(", up.\n")
            .Append("--\n")
            .Append("-- Written by `--migrate snapshot --table ").Append(table).Append("` from ")
            .Append(Describe(rows.Count)).Append(" row(s), and proved on a copy before it was committed.\n")
            .Append("--\n")
            .Append("-- Each row is inserted only when no row with the same ")
            .Append(string.Join(" and ", identity.Select(SqlText.Quote)))
            .Append(" exists, so\n")
            .Append("-- the version fills gaps in a database that already holds these rows instead of failing\n")
            .Append("-- on a UNIQUE constraint.\n");

        if (columns.Any(column => column.IsSurrogate))
        {
            sql.Append("--\n")
                .Append("-- The rowid is not written: a surrogate id belongs to one file rather than to a row,\n")
                .Append("-- and SQLite assigns the next one.\n");
        }

        sql.Append("--\n")
            .Append("-- An applied script is never edited. Change the content with a new version.\n\n");

        string quotedTable = SqlText.Quote(table);
        string columnList = string.Join(", ", writing.Select(column => SqlText.Quote(column.Name)));

        for (int row = 0; row < rows.Count; row++)
        {
            object?[] values = rows[row];

            sql.Append("INSERT INTO ").Append(quotedTable).Append("\n    (").Append(columnList).Append(")\n")
                .Append("SELECT\n");

            for (int index = 0; index < values.Length; index++)
            {
                sql.Append("    ").Append(SqlText.Literal(values[index]))
                    .Append(index == values.Length - 1 ? "\n" : ",\n");
            }

            sql.Append("WHERE NOT EXISTS (\n    SELECT 1 FROM ").Append(quotedTable).Append(" WHERE ")
                .Append(IdentityGuard(writing, identity, values)).Append("\n);\n");

            if (row < rows.Count - 1)
            {
                sql.Append('\n');
            }
        }

        return sql.ToString();
    }

    private static string DownScript(
        int version,
        string name,
        string table,
        IReadOnlyList<string> identity,
        IReadOnlyList<TableColumn> columns,
        List<object?[]> rows)
    {
        StringBuilder sql = new();

        sql.Append("-- ").Append(TableColumn.Label(version)).Append('_').Append(name).Append(", down.\n")
            .Append("--\n")
            .Append("-- Removes exactly the rows this snapshot wrote, and only while each one still holds every\n")
            .Append("-- value below. A row somebody has changed since keeps its place, and a row created later\n")
            .Append("-- has a different ").Append(string.Join(" and ", identity.Select(SqlText.Quote)))
            .Append(", so neither is the version's to delete.\n")
            .Append("--\n")
            .Append("-- The ledger row goes with the runner, not from here.\n\n");

        string quotedTable = SqlText.Quote(table);

        for (int row = 0; row < rows.Count; row++)
        {
            object?[] values = rows[row];

            sql.Append("DELETE FROM ").Append(quotedTable).Append("\nWHERE ")
                .Append(Guard(columns, identity, values)).Append(";\n");

            if (row < rows.Count - 1)
            {
                sql.Append('\n');
            }
        }

        return sql.ToString();
    }

    /// <summary>Builds the predicate that recognises one row by its natural key.</summary>
    /// <param name="columns">Columns the snapshot writes.</param>
    /// <param name="identity">Identity columns.</param>
    /// <param name="values">Values of the row.</param>
    /// <returns>A NULL-safe conjunction of the key columns only.</returns>
    private static string IdentityGuard(
        IReadOnlyList<TableColumn> columns,
        IReadOnlyList<string> identity,
        object?[] values) =>
        string.Join(" AND ", identity.Select(column => SqlText.Is(column, values[IndexOf(columns, column)])));

    /// <summary>Builds the predicate that recognises one row: the identity, then every other column.</summary>
    /// <param name="columns">Columns to compare.</param>
    /// <param name="identity">Identity columns, which come first for readability.</param>
    /// <param name="values">Values of the row.</param>
    /// <returns>A NULL-safe conjunction.</returns>
    private static string Guard(
        IReadOnlyList<TableColumn> columns,
        IReadOnlyList<string> identity,
        object?[] values)
    {
        List<string> predicates = [];

        foreach (string column in identity)
        {
            predicates.Add(SqlText.Is(column, values[IndexOf(columns, column)]));
        }

        foreach (TableColumn column in columns)
        {
            if (!identity.Contains(column.Name))
            {
                predicates.Add(SqlText.Is(column.Name, values[IndexOf(columns, column.Name)]));
            }
        }

        return string.Join(" AND ", predicates);
    }

    private static int IndexOf(IReadOnlyList<TableColumn> columns, string name)
    {
        for (int index = 0; index < columns.Count; index++)
        {
            if (string.Equals(columns[index].Name, name, StringComparison.Ordinal))
            {
                return index;
            }
        }

        throw new MigrationException($"Column '{name}' is not part of the table being snapshotted.");
    }

    /// <summary>
    /// Proves the two scripts against a file that replays the history before this version.
    /// </summary>
    /// <param name="migrationsDirectory">Directory holding the version just written.</param>
    /// <param name="version">Version just written.</param>
    /// <param name="table">Table being snapshotted.</param>
    /// <param name="rows">Rows the snapshot inserts.</param>
    /// <returns>A sentence saying what the round trip showed.</returns>
    /// <exception cref="MigrationException">The round trip did not hold.</exception>
    /// <remarks>
    /// The proof runs on a fresh file rather than on a copy of this database, because a copy would
    /// make the version a no-op: every row it writes is a row the database already holds, and the
    /// guards skip all of them. A file that replays the earlier versions and then this one has
    /// something to insert, which is what makes the down script's behaviour observable at all.
    /// The generated guards are what make the version safe over the live rows, and they are the
    /// same clauses the fresh run exercises.
    /// </remarks>
    private static string Prove(string migrationsDirectory, int version, string table, int rows)
    {
        MigrationCatalog catalog = MigrationCatalog.Load(migrationsDirectory);

        int inserted = ProveOnAFreshFile(catalog, version, table);

        if (inserted != rows)
        {
            throw new MigrationException(
                $"On a fresh file the version inserted {Describe(inserted)} row(s) instead of "
                + $"{Describe(rows)}, so it does not recreate what it exported.");
        }

        return $"{Describe(rows)} row(s) rebuilt from an empty file, reverted, and rebuilt again";
    }

    /// <summary>Replays the history into an empty file, then applies and reverts the new version.</summary>
    /// <param name="catalog">Scripts, including the new version.</param>
    /// <param name="version">Version just written.</param>
    /// <param name="table">Table being snapshotted.</param>
    /// <returns>Rows the version inserted over the history.</returns>
    private static int ProveOnAFreshFile(MigrationCatalog catalog, int version, string table)
    {
        string path = TempPath("fresh");

        try
        {
            SqliteDatabase fresh = new(path);
            string history = TableColumn.Label(version - 1);

            MigrationRunner.Apply(fresh, catalog, toVersion: version - 1);

            int before = CountOf(fresh, table, history);

            MigrationRunner.Apply(fresh, catalog, toVersion: version);
            int applied = CountOf(fresh, table, history);

            MigrationRunner.Downgrade(fresh, catalog, version - 1, force: true);
            int reverted = CountOf(fresh, table, history);

            if (reverted != before)
            {
                throw new MigrationException(
                    $"On a fresh file the down script left {Describe(reverted)} row(s) instead of "
                    + $"{Describe(before)}, so it does not revert exactly what the version inserted.");
            }

            MigrationRunner.Apply(fresh, catalog, toVersion: version);

            if (CountOf(fresh, table, history) != applied)
            {
                throw new MigrationException(
                    "Applying the version again did not restore the same rows, so the two scripts "
                    + "disagree about what it wrote.");
            }

            return applied - before;
        }
        finally
        {
            Remove(path);
        }
    }

    private static int CountOf(SqliteDatabase database, string table, string versionLabel)
    {
        try
        {
            return Count(database, table);
        }
        catch (SqliteException exception)
        {
            throw new MigrationException(
                $"The versions before {versionLabel} do not create '{table}', so this writer cannot "
                + $"prove the snapshot: {exception.Message}",
                exception);
        }
    }

    private static string TempPath(string purpose) => Path.Combine(
        Path.GetTempPath(),
        "rotmud-snapshot-" + purpose + "-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ".db");

    /// <summary>Deletes a temporary database once nothing holds it open.</summary>
    /// <param name="path">Path to remove.</param>
    private static void Remove(string path)
    {
        // The provider pools connections, so the file stays open until the pool is cleared.
        SqliteConnection.ClearAllPools();

        foreach (string candidate in new[] { path, path + "-wal", path + "-shm" })
        {
            try
            {
                File.Delete(candidate);
            }
            catch (IOException)
            {
                // A leftover temporary file is harmless.
            }
        }
    }

    private static int Count(SqliteDatabase database, string table)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM " + SqlText.Quote(table) + ";";

        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static string Describe(int value) => value.ToString(CultureInfo.InvariantCulture);
}
