using System.Globalization;
using Microsoft.Data.Sqlite;

namespace RotMud.Server.Migrations;

/// <summary>
/// The SQL text the migration verbs build: identifiers, literals, and the order a table reads in.
/// </summary>
/// <remarks>
/// One implementation for the dump and the snapshot, because a snapshot whose quoting differs from
/// the dump's is a snapshot nobody can compare with what `dump` printed. `IS` rather than `=`
/// wherever this class builds a comparison, since a nullable column is a value like any other and
/// `= NULL` matches nothing.
/// </remarks>
internal static class SqlText
{
    /// <summary>Quotes an identifier, doubling its own quotes.</summary>
    /// <param name="identifier">Name to quote.</param>
    /// <returns>The identifier, double quoted.</returns>
    public static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    /// <summary>Quotes a value as a SQL literal of its own type.</summary>
    /// <param name="value">Value read from a row.</param>
    /// <returns>A literal that reads back as the same value.</returns>
    public static string Literal(object? value) => value switch
    {
        null or DBNull => "NULL",
        long number => number.ToString(CultureInfo.InvariantCulture),
        int number => number.ToString(CultureInfo.InvariantCulture),
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        bool flag => flag ? "1" : "0",
        byte[] bytes => "X'" + Convert.ToHexString(bytes) + "'",
        string text => Value(text),
        _ => Value(Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""),
    };

    /// <summary>Quotes a value as a SQL string, doubling its own quotes.</summary>
    /// <param name="value">Value to quote.</param>
    /// <returns>The literal, single quoted.</returns>
    public static string Value(string value) =>
        "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    /// <summary>Builds a NULL-safe comparison of one column against one literal.</summary>
    /// <param name="column">Column name.</param>
    /// <param name="value">Value read from the row.</param>
    /// <returns>A predicate such as <c>"name" IS 'torvold'</c>.</returns>
    public static string Is(string column, object? value) =>
        Quote(column) + " IS " + Literal(value);

    /// <summary>Orders a table by its primary key, so a snapshot reads like a table.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="table">Table being read.</param>
    /// <returns>An <c>ORDER BY</c> list.</returns>
    public static string OrderBy(SqliteConnection connection, string table)
    {
        List<(int Position, string Name)> keys = [];

        foreach (TableColumn column in TableColumn.Read(connection, table))
        {
            if (column.KeyPosition > 0)
            {
                keys.Add((column.KeyPosition, column.Name));
            }
        }

        return keys.Count == 0
            ? "rowid"
            : string.Join(", ", keys.OrderBy(key => key.Position).Select(key => Quote(key.Name)));
    }
}
