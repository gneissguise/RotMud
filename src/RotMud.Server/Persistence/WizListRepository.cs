// Ported from RoT 1.4 (ROT1_4Src/src/wizlist.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using Microsoft.Data.Sqlite;
using RotMud.Core.Domain;

namespace RotMud.Server.Persistence;

/// <summary>
/// Reads and writes the immortal roster, which lives in the <c>wizlist</c> table.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The roster used to be <c>wizlist.txt</c>, one <c>name level</c> line per entry. The rows carry
/// the same pair plus the ordinal that preserves the source's newest-first order, so the banner
/// prints the same list without a file. An empty roster is an empty table; the source unlinked
/// the file instead.
/// </para>
/// <para>
/// The legacy reader stays for the one-time import: a <c>wizlist.txt</c> from the C server is
/// read once when the table is empty and never touched again.
/// </para>
/// </remarks>
public static class WizListRepository
{
    /// <summary><c>WIZ_FILE</c>: the legacy file name, read only by the one-time import.</summary>
    public const string FileName = "wizlist.txt";

    /// <summary>Loads the roster, the <c>load_wizlist</c> port.</summary>
    /// <param name="roster">Roster to fill, replacing whatever it held.</param>
    /// <param name="database">Database holding the roster.</param>
    /// <returns>Number of entries read.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static int Load(WizList roster, SqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(database);

        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT name, level FROM wizlist ORDER BY ordinal;";

        List<WizEntry> entries = [];

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            entries.Add(new WizEntry(reader.GetString(0), reader.GetInt32(1)));
        }

        roster.Load(entries);
        return entries.Count;
    }

    /// <summary>Writes the roster, the <c>save_wizlist</c> port.</summary>
    /// <param name="entries">Roster to write, newest first.</param>
    /// <param name="database">Database holding the roster.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static void Save(IReadOnlyList<WizEntry> entries, SqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(database);

        using SqliteConnection connection = database.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        using (SqliteCommand clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM wizlist;";
            clear.ExecuteNonQuery();
        }

        using SqliteCommand insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO wizlist (ordinal, name, level) VALUES ($ordinal, $name, $level);";

        SqliteParameter ordinalParameter = insert.Parameters.Add("$ordinal", SqliteType.Integer);
        SqliteParameter nameParameter = insert.Parameters.Add("$name", SqliteType.Text);
        SqliteParameter levelParameter = insert.Parameters.Add("$level", SqliteType.Integer);

        for (int ordinal = 0; ordinal < entries.Count; ordinal++)
        {
            WizEntry entry = entries[ordinal];

            ordinalParameter.Value = ordinal;
            nameParameter.Value = entry.Name;
            levelParameter.Value = entry.Level;

            insert.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    /// <summary>Counts the stored entries, which is how boot decides whether to import.</summary>
    /// <param name="database">Database holding the roster.</param>
    /// <returns>Number of rows in <c>wizlist</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> is null.</exception>
    public static int Count(SqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM wizlist;";

        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Loads the legacy <c>wizlist.txt</c>, the one-time import path.
    /// </summary>
    /// <param name="roster">Roster to fill, replacing whatever it held.</param>
    /// <param name="directory">Directory holding the file.</param>
    /// <returns>Number of entries read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="roster"/> is null.</exception>
    /// <remarks>
    /// The format is the source's own: <c>name level</c> per line, in roster order. Only
    /// <see cref="LegacyImport"/> calls this, and only when the table is empty.
    /// </remarks>
    public static int LoadLegacy(WizList roster, string directory)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(directory);

        string path = Path.Combine(directory, FileName);
        List<WizEntry> entries = [];

        if (!File.Exists(path))
        {
            roster.Load(entries);
            return 0;
        }

        foreach (string line in File.ReadLines(path))
        {
            ReadOnlySpan<char> text = line.AsSpan().Trim();

            if (text.IsEmpty)
            {
                continue;
            }

            int split = text.LastIndexOf(' ');

            if (split <= 0
                || !int.TryParse(text[(split + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int level))
            {
                continue;
            }

            entries.Add(new WizEntry(text[..split].ToString(), level));
        }

        roster.Load(entries);
        return entries.Count;
    }
}
