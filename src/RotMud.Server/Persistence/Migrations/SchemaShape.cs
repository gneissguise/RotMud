using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace RotMud.Server.Persistence.Migrations;

/// <summary>One column of one table, as <c>PRAGMA table_info</c> describes it.</summary>
/// <param name="Name">Column name.</param>
/// <param name="Type">Declared type, upper cased.</param>
/// <param name="NotNull">Whether the column refuses null.</param>
/// <param name="Default">Default expression, or null.</param>
/// <param name="PrimaryKey">Position in the primary key, or zero.</param>
public sealed record SchemaColumn(string Name, string Type, bool NotNull, string? Default, int PrimaryKey);

/// <summary>
/// The shape of a database: its tables with their columns, and its indexes.
/// </summary>
/// <remarks>
/// <para>
/// This exists for one decision. A database that has tables but no ledger predates the migration
/// runner, and it is adopted only when its shape is what the first script would create. Comparing
/// stored DDL text would not answer that: SQLite keeps the statement text exactly as it was
/// written, and the retired C# constant indented every statement by eight spaces while the script
/// on disk does not, so two identical shapes would compare unequal. Structure compares equal
/// however the statements were laid out.
/// </para>
/// <para>
/// The ledger table is excluded, because it is the runner's bookkeeping rather than the schema a
/// version describes, and SQLite's own <c>sqlite_%</c> tables are excluded because they belong to
/// the engine.
/// </para>
/// </remarks>
public sealed class SchemaShape
{
    private readonly Dictionary<string, IReadOnlyList<SchemaColumn>> _tables;
    private readonly Dictionary<string, string> _indexes;

    private SchemaShape(
        Dictionary<string, IReadOnlyList<SchemaColumn>> tables,
        Dictionary<string, string> indexes)
    {
        _tables = tables;
        _indexes = indexes;
    }

    /// <summary>Tables this shape holds, by name.</summary>
    public IEnumerable<string> TableNames => _tables.Keys.Order(StringComparer.OrdinalIgnoreCase);

    /// <summary>Captures the shape of a live database.</summary>
    /// <param name="connection">Open connection.</param>
    /// <returns>The shape.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is null.</exception>
    public static SchemaShape Capture(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        Dictionary<string, IReadOnlyList<SchemaColumn>> tables = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> indexes = new(StringComparer.OrdinalIgnoreCase);

        foreach ((string type, string name, string? sql) in Objects(connection))
        {
            if (type == "table")
            {
                tables[name] = Columns(connection, name);
            }
            else
            {
                indexes[name] = Normalize(sql);
            }
        }

        return new SchemaShape(tables, indexes);
    }

    /// <summary>Captures the shape a script creates, by applying it to a scratch database in memory.</summary>
    /// <param name="script">Version to apply.</param>
    /// <returns>The shape the script produces.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="script"/> is null.</exception>
    /// <remarks>
    /// The comparison target is the script itself rather than a second copy of its expectations,
    /// so a version cannot describe one thing in SQL and another in C#.
    /// </remarks>
    public static SchemaShape FromScript(MigrationScript script)
    {
        ArgumentNullException.ThrowIfNull(script);

        using SqliteConnection scratch = new("Data Source=:memory:");
        scratch.Open();

        using (SqliteCommand command = scratch.CreateCommand())
        {
            command.CommandText = script.UpSql;
            command.ExecuteNonQuery();
        }

        return Capture(scratch);
    }

    /// <summary>Compares this shape against the one a version describes.</summary>
    /// <param name="expected">Shape the version would create.</param>
    /// <returns>
    /// One line per difference, naming the table, the index, or the column, and empty when the two
    /// shapes agree.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> is null.</exception>
    public IReadOnlyList<string> CompareTo(SchemaShape expected)
    {
        ArgumentNullException.ThrowIfNull(expected);

        List<string> differences = [];

        foreach (string table in expected._tables.Keys.Order(StringComparer.OrdinalIgnoreCase))
        {
            if (!_tables.ContainsKey(table))
            {
                differences.Add($"missing table '{table}'");
            }
        }

        foreach (string table in _tables.Keys.Order(StringComparer.OrdinalIgnoreCase))
        {
            if (!expected._tables.ContainsKey(table))
            {
                differences.Add($"extra table '{table}'");
                continue;
            }

            CompareColumns(table, _tables[table], expected._tables[table], differences);
        }

        foreach (string index in expected._indexes.Keys.Order(StringComparer.OrdinalIgnoreCase))
        {
            if (!_indexes.TryGetValue(index, out string? actual))
            {
                differences.Add($"missing index '{index}'");
            }
            else if (!string.Equals(actual, expected._indexes[index], StringComparison.Ordinal))
            {
                differences.Add($"index '{index}' is defined differently");
            }
        }

        foreach (string index in _indexes.Keys.Order(StringComparer.OrdinalIgnoreCase))
        {
            if (!expected._indexes.ContainsKey(index))
            {
                differences.Add($"extra index '{index}'");
            }
        }

        return differences;
    }

    private static void CompareColumns(
        string table,
        IReadOnlyList<SchemaColumn> actual,
        IReadOnlyList<SchemaColumn> expected,
        List<string> differences)
    {
        Dictionary<string, SchemaColumn> byName = actual.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);

        foreach (SchemaColumn column in expected)
        {
            if (!byName.TryGetValue(column.Name, out SchemaColumn? found))
            {
                differences.Add($"table '{table}' is missing column '{column.Name}'");
                continue;
            }

            if (!string.Equals(found.Type, column.Type, StringComparison.OrdinalIgnoreCase))
            {
                differences.Add(
                    $"table '{table}' has column '{column.Name}' as {found.Type}, and {column.Type} was expected");
            }
            else if (found.NotNull != column.NotNull || found.PrimaryKey != column.PrimaryKey)
            {
                differences.Add($"table '{table}' has column '{column.Name}' with different constraints");
            }
            else if (!string.Equals(found.Default, column.Default, StringComparison.OrdinalIgnoreCase))
            {
                differences.Add($"table '{table}' has column '{column.Name}' with a different default");
            }
        }

        HashSet<string> expectedNames = [.. expected.Select(column => column.Name)];

        foreach (SchemaColumn column in actual)
        {
            if (!expectedNames.Contains(column.Name))
            {
                differences.Add($"table '{table}' has an extra column '{column.Name}'");
            }
        }
    }

    private static List<(string Type, string Name, string? Sql)> Objects(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT type, name, sql
            FROM sqlite_master
            WHERE type IN ('table', 'index')
              AND name NOT LIKE 'sqlite\_%' ESCAPE '\'
              AND name <> 'schema_migrations'
            ORDER BY type, name;
            """;

        List<(string Type, string Name, string? Sql)> objects = [];

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            objects.Add((reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2)));
        }

        return objects;
    }

    private static List<SchemaColumn> Columns(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info(" + "\"" + table.Replace("\"", "\"\"", StringComparison.Ordinal) + "\");";

        List<SchemaColumn> columns = [];

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            columns.Add(new SchemaColumn(
                reader.GetString(1),
                reader.IsDBNull(2) ? "" : reader.GetString(2).ToUpperInvariant(),
                reader.GetInt64(3) != 0,
                reader.IsDBNull(4) ? null : reader.GetString(4),
                (int)reader.GetInt64(5)));
        }

        return columns;
    }

    /// <summary>Collapses whitespace, so an index defined over several lines compares equal.</summary>
    /// <param name="sql">Stored statement text, or null for an implicit index.</param>
    /// <returns>The normalised text.</returns>
    private static string Normalize(string? sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return "";
        }

        StringBuilder normalized = new(sql.Length);
        bool pendingSpace = false;

        foreach (char character in sql)
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = normalized.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                normalized.Append(' ');
                pendingSpace = false;
            }

            normalized.Append(character);
        }

        return normalized.ToString();
    }

    /// <inheritdoc/>
    public override string ToString() =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{_tables.Count} tables, {_indexes.Count} indexes");
}
