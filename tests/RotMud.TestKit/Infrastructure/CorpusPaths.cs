namespace RotMud.TestKit;

/// <summary>
/// Locates the shipped corpus and the help files that sit beside it.
/// </summary>
/// <remarks>
/// A case loads what the server loads: the editable copy under <c>content/</c>, not the read-only
/// <c>rot14-src/</c> reference tree. Reading the reference tree here would prove nothing about what
/// ships, and an edit to the shipped corpus would pass unnoticed.
/// </remarks>
public static class CorpusPaths
{
    /// <summary>The checkout root, found by walking up for the shipped area list.</summary>
    public static string RepositoryRoot { get; } = Locate();

    /// <summary>The shipped area directory; <c>RotMud:AreasDirectory</c> defaults here.</summary>
    public static string AreaDirectory => Path.Combine(RepositoryRoot, "content", "area");

    /// <summary>The shipped area list.</summary>
    public static string AreaList => Path.Combine(AreaDirectory, "area.lst");

    /// <summary>The licensed help entries every build has to ship.</summary>
    public static string LicensingHelp => Path.Combine(RepositoryRoot, "content", "licensing.are");

    /// <summary>The help entries the corpus does not list.</summary>
    public static string ExtraHelp => Path.Combine(RepositoryRoot, "content", "game-help.are");

    /// <summary>Resolves a file beside the corpus.</summary>
    /// <param name="name">Bare file name, for example <c>midgaard.are</c>.</param>
    /// <returns>Absolute path of the shipped file.</returns>
    public static string AreaFile(string name) => Path.Combine(AreaDirectory, name);

    /// <summary>Resolves a path relative to the checkout root.</summary>
    /// <param name="relativePath">Path relative to the root, with <c>/</c> separators.</param>
    /// <returns>Absolute path.</returns>
    public static string File(string relativePath) =>
        Path.Combine(RepositoryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static string Locate()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (System.IO.File.Exists(Path.Combine(directory.FullName, "content", "area", "area.lst")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate content/area/area.lst above the test binary.");
    }
}
