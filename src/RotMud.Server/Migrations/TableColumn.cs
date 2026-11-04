using System.Globalization;
using Microsoft.Data.Sqlite;

namespace RotMud.Server.Migrations;

/// <summary>One column of a table, as <c>PRAGMA table_info</c> describes it.</summary>
/// <param name="Name">Column name.</param>
/// <param name="Type">Declared type, exactly as declared.</param>
/// <param name="NotNull">Whether the column carries a NOT NULL constraint.</param>
/// <param name="KeyPosition">Position in the primary key, or zero when the column is not one.</param>
internal sealed record TableColumn(string Name, string Type, bool NotNull, int KeyPosition)
{
    /// <summary>
    /// Whether this column is an alias for the rowid, which is what <c>INTEGER PRIMARY KEY</c>
    /// means in SQLite.
    /// </summary>
    public bool IsSurrogate =>
        KeyPosition == 1 && string.Equals(Type, "INTEGER", StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads a table's columns in declaration order.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="table">Table to inspect.</param>
    /// <returns>Columns in the order the table declares them.</returns>
    public static IReadOnlyList<TableColumn> Read(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info(" + SqlText.Quote(table) + ");";

        List<TableColumn> columns = [];

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            columns.Add(new TableColumn(
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt32(3) != 0,
                reader.GetInt32(5)));
        }

        return columns;
    }

    /// <summary>Reads the columns a single-column UNIQUE index covers.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="table">Table to inspect.</param>
    /// <returns>
    /// One name per single-column unique index, in index order, which is the natural key a snapshot
    /// can identify a row by when the primary key is a surrogate.
    /// </returns>
    public static IReadOnlyList<string> UniqueColumns(SqliteConnection connection, string table)
    {
        List<string> indexes = [];

        using (SqliteCommand list = connection.CreateCommand())
        {
            list.CommandText = "PRAGMA index_list(" + SqlText.Quote(table) + ");";

            using SqliteDataReader reader = list.ExecuteReader();

            while (reader.Read())
            {
                // Columns are seq, name, unique, origin, partial.
                if (reader.GetInt32(2) != 0)
                {
                    indexes.Add(reader.GetString(1));
                }
            }
        }

        List<string> columns = [];

        foreach (string index in indexes)
        {
            using SqliteCommand info = connection.CreateCommand();
            info.CommandText = "PRAGMA index_info(" + SqlText.Quote(index) + ");";

            List<string> covered = [];

            using (SqliteDataReader reader = info.ExecuteReader())
            {
                while (reader.Read())
                {
                    // Columns are seqno, cid, name. A null name is an expression index.
                    covered.Add(reader.IsDBNull(2)
                        ? string.Empty
                        : reader.GetString(2));
                }
            }

            // A two-column index is not an identity: it identifies a pair, not a row's key.
            if (covered.Count == 1 && covered[0].Length > 0)
            {
                columns.Add(covered[0]);
            }
        }

        return columns;
    }

    /// <summary>Formats a version number the way a directory name carries it.</summary>
    /// <param name="version">Version number.</param>
    /// <returns>Four digits.</returns>
    public static string Label(int version) => version.ToString("D4", CultureInfo.InvariantCulture);
}
