// Ported from RoT 1.4 (ROT1_4Src/src/note.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Core.Domain.Notes;

namespace RotMud.Server.Persistence;

/// <summary>
/// Reads and writes the six note boards in the source's own record format.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The format is the one <c>save_notes</c> wrote: a <c>Sender</c>, <c>Date</c>,
/// <c>Stamp</c>, <c>To</c>, <c>Subject</c>, and <c>Text</c> record per note, with
/// tilde terminated strings. Keeping it means an existing note file can be dropped
/// in unchanged, and it keeps the store readable without a tool.
/// </para>
/// <para>
/// These methods do blocking file work, so they are only ever called from the
/// board saver's background worker or from startup.
/// </para>
/// </remarks>
public static class NoteRepository
{
    /// <summary>Reads every board file that exists and appends its notes.</summary>
    /// <param name="book">Book to fill.</param>
    /// <param name="directory">Directory holding the board files.</param>
    /// <returns>How many notes were loaded.</returns>
    /// <exception cref="ArgumentNullException">The book or directory is null.</exception>
    public static int Load(NoteBook book, string directory)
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

    /// <summary>Writes every board, replacing the files that are there.</summary>
    /// <param name="book">Book to snapshot and write.</param>
    /// <param name="directory">Directory holding the board files.</param>
    /// <exception cref="ArgumentNullException">The book or directory is null.</exception>
    public static void Save(NoteBook book, string directory)
    {
        ArgumentNullException.ThrowIfNull(book);

        List<NoteEntry>[] boards = new List<NoteEntry>[NoteKinds.Count];

        // The boards, not Enum.GetValues, which also yields the sign draft kind.
        for (int index = 0; index < NoteKinds.Count; index++)
        {
            boards[index] = [.. book.Boards[index].Notes];
        }

        Save(boards, directory);
    }

    /// <summary>
    /// Writes a board snapshot, which is what the saver queues so the file matches
    /// the state the command saw rather than whatever the loop has done since.
    /// </summary>
    /// <param name="boards">Notes per board, in kind order.</param>
    /// <param name="directory">Directory holding the board files.</param>
    /// <exception cref="ArgumentNullException">The boards or directory is null.</exception>
    public static void Save(IReadOnlyList<NoteEntry>[] boards, string directory)
    {
        ArgumentNullException.ThrowIfNull(boards);
        ArgumentNullException.ThrowIfNull(directory);

        Directory.CreateDirectory(directory);

        foreach (NoteKind kind in NoteKinds.Boards)
        {
            IReadOnlyList<NoteEntry> board = boards[(int)kind];
            string path = Path.Combine(directory, NoteKinds.FileNameOf(kind));

            if (board.Count == 0)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                continue;
            }

            StringBuilder text = new();

            foreach (NoteEntry note in board)
            {
                text.Append("Sender  ").Append(note.Sender).Append("~\n");
                text.Append("Date    ").Append(note.Date).Append("~\n");
                text.Append("Stamp   ").Append(note.Stamp).Append('\n');
                text.Append("To      ").Append(note.To).Append("~\n");
                text.Append("Subject ").Append(note.Subject).Append("~\n");
                text.Append("Text\n").Append(note.Text).Append("~\n");
            }

            File.WriteAllText(path, text.ToString());
        }
    }

    /// <summary>Appends one line to a report file, creating it if needed.</summary>
    /// <param name="directory">Directory holding the board files.</param>
    /// <param name="channel">File stem, for example <c>bugs</c>.</param>
    /// <param name="author">Name of the character filing it.</param>
    /// <param name="text">Report text.</param>
    /// <exception cref="ArgumentNullException">The directory is null.</exception>
    public static void AppendReport(string directory, string channel, string author, string text)
    {
        ArgumentNullException.ThrowIfNull(directory);

        Directory.CreateDirectory(directory);

        string path = Path.Combine(directory, channel + ".txt");
        string stamp = DateTimeOffset.UtcNow.ToString("u", System.Globalization.CultureInfo.InvariantCulture);

        File.AppendAllText(path, $"{stamp} [{author}] {text}\n");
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
