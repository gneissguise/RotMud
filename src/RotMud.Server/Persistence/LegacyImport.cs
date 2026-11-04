using Microsoft.Extensions.Logging;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;

namespace RotMud.Server.Persistence;

/// <summary>
/// Imports the legacy board, report, and roster files into the database, once.
/// </summary>
/// <remarks>
/// <para>
/// The boards, the <c>bug</c>, <c>typo</c>, <c>dump</c>, and <c>shutdown</c> reports, and the
/// immortal roster used to be files under <c>data/boards</c>. They are rows now, so a container
/// needs one writable path. A row written by the C server still loads, because the import reads
/// the same formats the source wrote.
/// </para>
/// <para>
/// Each import runs only when its table is empty, so it happens once per database. After that the
/// database is the source and the files are never read again, which is what makes an edited file
/// harmless and a backup of one file a backup of the game.
/// </para>
/// </remarks>
public static class LegacyImport
{
    /// <summary>Imports the legacy board files when no note is stored.</summary>
    /// <param name="book">Live book, empty at boot.</param>
    /// <param name="database">Database the rows are written to.</param>
    /// <param name="directory">Directory the legacy files lived in.</param>
    /// <param name="log">Logger for the import line.</param>
    /// <returns>How many notes were imported, zero when there was nothing to do.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static int Boards(NoteBook book, SqliteDatabase database, string directory, ILogger log)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(log);

        if (NoteRepository.Count(database) > 0 || !Directory.Exists(directory))
        {
            return 0;
        }

        int loaded = NoteRepository.LoadLegacy(book, directory);

        if (loaded == 0)
        {
            return 0;
        }

        NoteRepository.Save(book, database);

        log.LogInformation(
            "Imported {Notes} notes from the legacy board files in {Path}.",
            loaded,
            directory);

        return loaded;
    }

    /// <summary>Imports the legacy roster file when the table is empty.</summary>
    /// <param name="roster">Live roster, empty at boot.</param>
    /// <param name="database">Database the rows are written to.</param>
    /// <param name="directory">Directory the legacy file lived in.</param>
    /// <param name="log">Logger for the import line.</param>
    /// <returns>How many entries were imported, zero when there was nothing to do.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static int Wizards(WizList roster, SqliteDatabase database, string directory, ILogger log)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(log);

        if (WizListRepository.Count(database) > 0)
        {
            return 0;
        }

        int loaded = WizListRepository.LoadLegacy(roster, directory);

        if (loaded == 0)
        {
            return 0;
        }

        WizListRepository.Save(roster.Entries, database);

        log.LogInformation(
            "Imported {Immortals} roster entries from the legacy file in {Path}.",
            loaded,
            directory);

        return loaded;
    }
}
