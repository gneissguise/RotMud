namespace RotMud.IO.Area;

/// <summary>
/// Loads a whole <c>area.lst</c> driven corpus, which is what <c>boot_db</c>
/// does before it fixes exits and converts legacy objects
/// (<c>ROT1_4Src/src/db.c:267-470</c>).
/// </summary>
/// <remarks>
/// The list is read in order and stops at the <c>$</c> terminator. Blank lines
/// and <c>*</c> comment lines are skipped so hand-edited lists still load.
/// </remarks>
public static class AreaCorpusLoader
{
    /// <summary>Reads the file names listed in an <c>area.lst</c>.</summary>
    /// <param name="areaListPath">Path to the list file.</param>
    /// <returns>File names in load order, without the terminator.</returns>
    /// <exception cref="FileNotFoundException">The list file does not exist.</exception>
    public static IReadOnlyList<string> ReadAreaList(string areaListPath) =>
        ReadAreaList(FileSystemAreaFileSource.Instance, areaListPath);

    /// <summary>Reads the file names listed in an <c>area.lst</c> through a source.</summary>
    /// <param name="source">Where the list text comes from.</param>
    /// <param name="areaListPath">Path to the list file.</param>
    /// <returns>File names in load order, without the terminator.</returns>
    /// <exception cref="FileNotFoundException">The list file does not exist.</exception>
    public static IReadOnlyList<string> ReadAreaList(IAreaFileSource source, string areaListPath)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(areaListPath);

        if (!source.Exists(areaListPath))
        {
            throw new FileNotFoundException("Area list not found.", areaListPath);
        }

        return ParseAreaList(source.ReadText(areaListPath));
    }

    /// <summary>Reads file names out of listing text, the stored-listing path.</summary>
    /// <param name="text">Listing text, the same shape an <c>area.lst</c> has.</param>
    /// <returns>File names in load order, without the terminator.</returns>
    /// <remarks>
    /// A listing a builder saved with <c>asave list</c> is kept in the database, so it arrives as
    /// text rather than as a path. The parsing is shared with the file reader so the two cannot
    /// disagree about blanks, comments, or the <c>$</c> terminator. A name that already appeared
    /// is dropped, because <c>save_area_list</c> writes the five fixed helper entries and then
    /// every loaded area, and the helper files are areas themselves; loading one twice would
    /// duplicate its help entries on every save and restart.
    /// </remarks>
    public static IReadOnlyList<string> ParseAreaList(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        List<string> files = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (ReadOnlySpan<char> line in text.AsSpan().EnumerateLines())
        {
            ReadOnlySpan<char> name = line.Trim();

            if (name.IsEmpty || name[0] == '*')
            {
                continue;
            }

            if (name[0] == '$')
            {
                break;
            }

            if (seen.Add(name.ToString()))
            {
                files.Add(name.ToString());
            }
        }

        return files;
    }

    /// <summary>Loads the named areas from a directory.</summary>
    /// <param name="files">File names in load order.</param>
    /// <param name="areaDirectory">Directory that contains the listed files.</param>
    /// <returns>Parsed areas in load order.</returns>
    /// <exception cref="ArgumentException">A file name or the directory is blank.</exception>
    public static IReadOnlyList<AreaFile> Load(IReadOnlyList<string> files, string areaDirectory) =>
        Load(FileSystemAreaFileSource.Instance, files, areaDirectory);

    /// <summary>Loads the named areas through a source.</summary>
    /// <param name="source">Where the text comes from.</param>
    /// <param name="files">File names in load order.</param>
    /// <param name="areaDirectory">Directory that contains the listed files.</param>
    /// <returns>Parsed areas in load order.</returns>
    /// <exception cref="ArgumentException">A file name or the directory is blank.</exception>
    public static IReadOnlyList<AreaFile> Load(
        IAreaFileSource source,
        IReadOnlyList<string> files,
        string areaDirectory)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentException.ThrowIfNullOrWhiteSpace(areaDirectory);

        List<AreaFile> areas = new(files.Count);

        foreach (string file in files)
        {
            string path = Path.Combine(areaDirectory, file);
            areas.Add(AreaLoader.Load(source.ReadText(path), Path.GetFileName(path)));
        }

        return areas;
    }

    /// <summary>Loads every area listed by <paramref name="areaListPath"/>.</summary>
    /// <param name="areaListPath">Path to the list file.</param>
    /// <param name="areaDirectory">Directory that contains the listed files.</param>
    /// <returns>Parsed areas in load order.</returns>
    /// <exception cref="FileNotFoundException">The list file does not exist.</exception>
    public static IReadOnlyList<AreaFile> Load(string areaListPath, string areaDirectory)
    {
        ArgumentNullException.ThrowIfNull(areaListPath);

        return Load(FileSystemAreaFileSource.Instance, ReadAreaList(areaListPath), areaDirectory);
    }

    /// <summary>Loads every area listed by <paramref name="areaListPath"/> through a source.</summary>
    /// <param name="source">Where the text comes from.</param>
    /// <param name="areaListPath">Path to the list file.</param>
    /// <param name="areaDirectory">Directory that contains the listed files.</param>
    /// <returns>Parsed areas in load order.</returns>
    /// <exception cref="FileNotFoundException">The list file does not exist.</exception>
    public static IReadOnlyList<AreaFile> Load(
        IAreaFileSource source,
        string areaListPath,
        string areaDirectory)
    {
        ArgumentNullException.ThrowIfNull(source);

        return Load(source, ReadAreaList(source, areaListPath), areaDirectory);
    }

    /// <summary>Loads every area listed by the <c>area.lst</c> inside a directory.</summary>
    /// <param name="areaDirectory">Directory holding <c>area.lst</c> and the area files.</param>
    /// <returns>Parsed areas in load order.</returns>
    /// <exception cref="FileNotFoundException">The list file does not exist.</exception>
    public static IReadOnlyList<AreaFile> LoadDirectory(string areaDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(areaDirectory);

        return Load(FileSystemAreaFileSource.Instance, Path.Combine(areaDirectory, "area.lst"), areaDirectory);
    }

    /// <summary>Loads every area listed by the <c>area.lst</c> inside a directory through a source.</summary>
    /// <param name="source">Where the text comes from.</param>
    /// <param name="areaDirectory">Directory holding <c>area.lst</c> and the area files.</param>
    /// <returns>Parsed areas in load order.</returns>
    /// <exception cref="FileNotFoundException">The list file does not exist.</exception>
    public static IReadOnlyList<AreaFile> LoadDirectory(IAreaFileSource source, string areaDirectory)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(areaDirectory);

        return Load(source, Path.Combine(areaDirectory, "area.lst"), areaDirectory);
    }
}
