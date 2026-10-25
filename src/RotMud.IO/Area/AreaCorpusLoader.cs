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
    public static IReadOnlyList<string> ReadAreaList(string areaListPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(areaListPath);

        if (!File.Exists(areaListPath))
        {
            throw new FileNotFoundException("Area list not found.", areaListPath);
        }

        List<string> files = [];
        foreach (string raw in File.ReadLines(areaListPath))
        {
            string name = raw.Trim();
            if (name.Length == 0 || name[0] == '*')
            {
                continue;
            }

            if (name[0] == '$')
            {
                break;
            }

            files.Add(name);
        }

        return files;
    }

    /// <summary>Loads every area listed by <paramref name="areaListPath"/>.</summary>
    /// <param name="areaListPath">Path to the list file.</param>
    /// <param name="areaDirectory">Directory that contains the listed files.</param>
    /// <returns>Parsed areas in load order.</returns>
    /// <exception cref="FileNotFoundException">The list file does not exist.</exception>
    public static IReadOnlyList<AreaFile> Load(string areaListPath, string areaDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(areaDirectory);

        IReadOnlyList<string> files = ReadAreaList(areaListPath);
        List<AreaFile> areas = new(files.Count);

        foreach (string file in files)
        {
            areas.Add(AreaLoader.Load(Path.Combine(areaDirectory, file)));
        }

        return areas;
    }

    /// <summary>Loads every area listed by the <c>area.lst</c> inside a directory.</summary>
    /// <param name="areaDirectory">Directory holding <c>area.lst</c> and the area files.</param>
    /// <returns>Parsed areas in load order.</returns>
    /// <exception cref="FileNotFoundException">The list file does not exist.</exception>
    public static IReadOnlyList<AreaFile> LoadDirectory(string areaDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(areaDirectory);

        return Load(Path.Combine(areaDirectory, "area.lst"), areaDirectory);
    }
}
