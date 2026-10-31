// Ported from RoT 1.4 (ROT1_4Src/src/wizlist.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Core.Domain;

namespace RotMud.Server.Persistence;

/// <summary>
/// Reads and writes <c>wizlist.txt</c>, the one line per immortal roster file.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The format is the source's own: <c>name level</c> per line, in roster order, with nothing
/// else. A file written by the C server loads unchanged. An empty roster unlinks the file
/// rather than leaving a zero byte one behind, which is also what <c>save_wizlist</c> does.
/// </para>
/// <para>
/// The file lives beside the board files, because the queued writer that keeps disk work off
/// the pulse loop already owns that directory.
/// </para>
/// </remarks>
public static class WizListRepository
{
    /// <summary><c>WIZ_FILE</c>: the file name within the directory.</summary>
    public const string FileName = "wizlist.txt";

    /// <summary>Loads the roster, the <c>load_wizlist</c> port.</summary>
    /// <param name="roster">Roster to fill, replacing whatever it held.</param>
    /// <param name="directory">Directory holding the file.</param>
    /// <returns>Number of entries read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="roster"/> is null.</exception>
    public static int Load(WizList roster, string directory)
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

    /// <summary>Writes the roster, the <c>save_wizlist</c> port.</summary>
    /// <param name="entries">Roster to write.</param>
    /// <param name="directory">Directory holding the file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entries"/> is null.</exception>
    public static void Save(IReadOnlyList<WizEntry> entries, string directory)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(directory);

        Directory.CreateDirectory(directory);

        string path = Path.Combine(directory, FileName);

        if (entries.Count == 0)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return;
        }

        using StreamWriter writer = new(path, append: false);

        foreach (WizEntry entry in entries)
        {
            writer.Write(entry.Name);
            writer.Write(' ');
            writer.WriteLine(entry.Level.ToString(CultureInfo.InvariantCulture));
        }
    }
}
