// Ported from RoT 1.4 (ROT1_4Src/src/note.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using Microsoft.Data.Sqlite;
using RotMud.Core.Domain.Notes;

namespace RotMud.Server.Persistence;

/// <summary>
/// Reads and writes the six note boards, which live in the <c>notes</c> table.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The rows carry the same fields the source's <c>save_notes</c> record did: a sender, a date, a
/// stamp, a recipient, a subject, and the body. One row per note in board order is what lets the
/// listings number from the head without a sort, and the whole snapshot is replaced inside one
/// transaction, which is the file rewrite the source did, without the file.
/// </para>
/// <para>
/// The legacy parser stays for the one-time import: a <c>.not</c> file written by the C server is
/// read once when the table is empty and never touched again.
/// </para>
/// <para>
/// These methods block on SQLite, so they are only ever called from the board saver's background
/// worker or from startup.
/// </para>
/// </remarks>
public static class NoteRepository
{
    /// <summary>Reads every stored note into the book.</summary>
    /// <param name="book">Book to fill.</param>
    /// <param name="database">Database holding the notes.</param>
    /// <returns>How many notes were loaded.</returns>
    /// <exception cref="ArgumentNullException">The book or database is null.</exception>
    public static int Load(NoteBook book, SqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(database);

        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT kind, sender, date, stamp, recipient, subject, body
            FROM notes
            ORDER BY kind, seq;
            """;

        int loaded = 0;

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            int kind = reader.GetInt32(0);

            if ((uint)kind >= (uint)NoteKinds.Count)
            {
                continue;
            }

            book.Board((NoteKind)kind).Add(new NoteEntry(
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt64(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6)));

            loaded++;
        }

        return loaded;
    }

    /// <summary>Replaces every stored board with the book's contents.</summary>
    /// <param name="book">Book to snapshot and write.</param>
    /// <param name="database">Database holding the notes.</param>
    /// <exception cref="ArgumentNullException">The book or database is null.</exception>
    public static void Save(NoteBook book, SqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(book);

        List<NoteEntry>[] boards = new List<NoteEntry>[NoteKinds.Count];

        // The boards, not Enum.GetValues, which also yields the sign draft kind.
        for (int index = 0; index < NoteKinds.Count; index++)
        {
            boards[index] = [.. book.Boards[index].Notes];
        }

        Save(boards, database);
    }

    /// <summary>
    /// Replaces the stored boards with a snapshot, which is what the saver queues so the rows
    /// match the state the command saw rather than whatever the loop has done since.
    /// </summary>
    /// <param name="boards">Notes per board, in kind order.</param>
    /// <param name="database">Database holding the notes.</param>
    /// <exception cref="ArgumentNullException">The boards or database is null.</exception>
    public static void Save(IReadOnlyList<NoteEntry>[] boards, SqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(boards);
        ArgumentNullException.ThrowIfNull(database);

        using SqliteConnection connection = database.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        using (SqliteCommand clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM notes;";
            clear.ExecuteNonQuery();
        }

        using SqliteCommand insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText =
            """
            INSERT INTO notes (kind, seq, sender, date, stamp, recipient, subject, body)
            VALUES ($kind, $seq, $sender, $date, $stamp, $recipient, $subject, $body);
            """;

        SqliteParameter kindParameter = insert.Parameters.Add("$kind", SqliteType.Integer);
        SqliteParameter seqParameter = insert.Parameters.Add("$seq", SqliteType.Integer);
        SqliteParameter senderParameter = insert.Parameters.Add("$sender", SqliteType.Text);
        SqliteParameter dateParameter = insert.Parameters.Add("$date", SqliteType.Text);
        SqliteParameter stampParameter = insert.Parameters.Add("$stamp", SqliteType.Integer);
        SqliteParameter toParameter = insert.Parameters.Add("$recipient", SqliteType.Text);
        SqliteParameter subjectParameter = insert.Parameters.Add("$subject", SqliteType.Text);
        SqliteParameter bodyParameter = insert.Parameters.Add("$body", SqliteType.Text);

        foreach (NoteKind kind in NoteKinds.Boards)
        {
            IReadOnlyList<NoteEntry> board = boards[(int)kind];

            for (int seq = 0; seq < board.Count; seq++)
            {
                NoteEntry note = board[seq];

                kindParameter.Value = (int)kind;
                seqParameter.Value = seq;
                senderParameter.Value = note.Sender;
                dateParameter.Value = note.Date;
                stampParameter.Value = note.Stamp;
                toParameter.Value = note.To;
                subjectParameter.Value = note.Subject;
                bodyParameter.Value = note.Text;

                insert.ExecuteNonQuery();
            }
        }

        transaction.Commit();
    }

    /// <summary>Appends one report row.</summary>
    /// <param name="database">Database holding the reports.</param>
    /// <param name="channel">Channel name, for example <c>bugs</c>.</param>
    /// <param name="author">Name of the character filing it.</param>
    /// <param name="text">Report text.</param>
    /// <param name="clock">Clock for the row stamp, or null for the system clock.</param>
    /// <exception cref="ArgumentNullException">The database or channel is null.</exception>
    public static void AppendReport(
        SqliteDatabase database,
        string channel,
        string author,
        string text,
        TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(channel);

        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO reports (channel, stamp, author, text)
            VALUES ($channel, $stamp, $author, $text);
            """;
        command.Parameters.AddWithValue("$channel", channel);
        command.Parameters.AddWithValue(
            "$stamp",
            (clock ?? TimeProvider.System).GetUtcNow().ToString("u", System.Globalization.CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$author", author ?? "");
        command.Parameters.AddWithValue("$text", text ?? "");

        command.ExecuteNonQuery();
    }

    /// <summary>Counts the stored notes, which is how boot decides whether to import.</summary>
    /// <param name="database">Database holding the notes.</param>
    /// <returns>Number of rows in <c>notes</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> is null.</exception>
    public static int Count(SqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM notes;";

        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reads the legacy board files into the book, the one-time import path.
    /// </summary>
    /// <param name="book">Book to fill.</param>
    /// <param name="directory">Directory holding the board files.</param>
    /// <returns>How many notes were loaded.</returns>
    /// <exception cref="ArgumentNullException">The book or directory is null.</exception>
    /// <remarks>
    /// The format is the one <c>save_notes</c> wrote, so a board file from the C server imports
    /// unchanged. Only <see cref="LegacyImport"/> calls this, and only when the table is empty;
    /// after that the database is the source and the files are never read again.
    /// </remarks>
    public static int LoadLegacy(NoteBook book, string directory)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(directory);

        int loaded = 0;

        foreach (NoteKind kind in NoteKinds.Boards)
        {
            string path = Path.Combine(directory, NoteKinds.FileNameOf(kind));

            if (!File.Exists(path))
            {
                continue;
            }

            NoteBoard board = book.Board(kind);

            foreach (NoteEntry note in ReadFile(path))
            {
                board.Add(note);
                loaded++;
            }
        }

        return loaded;
    }

    private static IEnumerable<NoteEntry> ReadFile(string path)
    {
        string text = File.ReadAllText(path);
        int index = 0;

        while (true)
        {
            string sender = ReadField(text, ref index, "Sender");
            string date = ReadField(text, ref index, "Date");
            string stamp = ReadLine(text, ref index, "Stamp");
            string to = ReadField(text, ref index, "To");
            string subject = ReadField(text, ref index, "Subject");

            if (!ReadKey(text, ref index, "Text"))
            {
                yield break;
            }

            // The body is the one field whose value starts on the next line, so the
            // tilde read skips the newline the writer put after the key.
            string body = ReadTilde(text, ref index);

            if (sender.Length == 0 && date.Length == 0 && body.Length == 0)
            {
                yield break;
            }

            yield return new NoteEntry(
                sender,
                date,
                long.TryParse(stamp, out long parsed) ? parsed : 0,
                to,
                subject,
                body);
        }
    }

    /// <summary>Reads one tilde terminated field that shares its line with the key.</summary>
    private static string ReadField(string text, ref int index, string key) =>
        ReadKey(text, ref index, key) ? ReadTilde(text, ref index) : "";

    /// <summary>
    /// Reads the one field with no tilde, the stamp, which the writer ends with a
    /// newline instead.
    /// </summary>
    private static string ReadLine(string text, ref int index, string key)
    {
        if (!ReadKey(text, ref index, key))
        {
            return "";
        }

        int end = text.IndexOf('\n', index);

        if (end < 0)
        {
            end = text.Length;
        }

        string value = text[index..end].Trim();
        index = Math.Min(end + 1, text.Length);
        return value;
    }

    /// <summary>Matches a key at the cursor and steps past it, leaving the value in place.</summary>
    private static bool ReadKey(string text, ref int index, string key)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        if (index + key.Length > text.Length
            || !text.AsSpan(index, key.Length).Equals(key, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        index += key.Length;

        // A key is only a key when a separator follows it, so "Sender" never matches
        // the start of some longer word.
        return index >= text.Length || char.IsWhiteSpace(text[index]);
    }

    private static string ReadTilde(string text, ref int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        int end = text.IndexOf('~', index);

        if (end < 0)
        {
            index = text.Length;
            return "";
        }

        string value = text[index..end];
        index = end + 1;
        return value;
    }
}
