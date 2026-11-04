using Microsoft.Extensions.Logging;
using RotMud.IO.Area;
using RotMud.IO.Lexing;

namespace RotMud.Server.Persistence;

/// <summary>
/// Lays the stored area documents over the parsed corpus, which is what makes a builder's save
/// survive a restart.
/// </summary>
/// <remarks>
/// <para>
/// This runs between reading the corpus and assembling the world, so a saved area replaces the
/// file it came from before any prototype is registered. Doing it that way means there is one
/// assembly and one set of indexes, and no room, mobile, or object is ever registered twice.
/// </para>
/// <para>
/// A document is matched to an area by file name, which is the identity the corpus and
/// <c>area.lst</c> already use. A document that matches nothing, or that no longer parses, is
/// logged and ignored, and the corpus copy stands: one bad row must not keep the world from
/// booting.
/// </para>
/// </remarks>
public static class AreaOverlay
{
    /// <summary>Applies every stored document to the parsed corpus.</summary>
    /// <param name="files">Areas parsed from the corpus, in load order.</param>
    /// <param name="store">Store holding the documents.</param>
    /// <param name="log">Logger for the rows that cannot be applied.</param>
    /// <returns>
    /// The same areas in the same order, with each stored document that parsed replacing the
    /// file it names.
    /// </returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static IReadOnlyList<AreaFile> Apply(
        IReadOnlyList<AreaFile> files,
        AreaStore store,
        ILogger log)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(log);

        IReadOnlyList<StoredArea> documents = store.LoadAreas();

        if (documents.Count == 0)
        {
            return files;
        }

        List<AreaFile> merged = [.. files];

        foreach (StoredArea document in documents)
        {
            int index = Find(merged, document);

            if (index < 0)
            {
                log.LogWarning(
                    "Stored area document {File} matches no loaded area and was ignored.",
                    document.FileName);
                continue;
            }

            AreaFile replacement;

            try
            {
                replacement = AreaLoader.Load(document.Text.AsSpan(), document.FileName);
            }
            catch (AreaFormatException error)
            {
                log.LogError(
                    error,
                    "Stored area document {File} no longer parses; the corpus copy stands.",
                    document.FileName);
                continue;
            }

            merged[index] = replacement with
            {
                FromDatabase = true,

                // save_area never writes #HELPS or #SOCIALS, so a stored document says nothing
                // about them. The corpus copy stays the source for those sections rather than
                // being replaced by an absence, which is the one way a save could lose data the
                // builder never touched. A document that does carry them wins.
                Helps = replacement.Helps.Count > 0 ? replacement.Helps : files[index].Helps,
                Socials = replacement.Socials.Count > 0 ? replacement.Socials : files[index].Socials,
            };
        }

        return merged;
    }

    /// <summary>Finds the parsed area a stored document replaces.</summary>
    /// <param name="files">Parsed areas.</param>
    /// <param name="document">Stored document.</param>
    /// <returns>The index, or -1 when nothing matches.</returns>
    /// <remarks>
    /// The file name is the corpus identity of an area and the key the row was stored under, so
    /// it is the only thing matched. The stored OLC number is not used: it is derived from load
    /// order, which a corpus change can shift, and a row that matched the wrong area would be
    /// worse than a row that matches none.
    /// </remarks>
    private static int Find(IReadOnlyList<AreaFile> files, StoredArea document)
    {
        string name = Normalize(document.FileName);

        for (int index = 0; index < files.Count; index++)
        {
            if (string.Equals(Normalize(files[index].Header.FileName), name, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Reduces a header or listing name to the file name the corpus uses.</summary>
    /// <param name="name">Area file name from a header, a row, or a listing.</param>
    /// <returns>The name with an <c>.are</c> extension.</returns>
    private static string Normalize(string name)
    {
        string file = Path.GetFileName(name.Trim());

        return file.EndsWith(".are", StringComparison.OrdinalIgnoreCase) ? file : file + ".are";
    }
}
