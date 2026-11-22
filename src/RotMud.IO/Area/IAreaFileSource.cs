namespace RotMud.IO.Area;

/// <summary>
/// Where the loader reads its text from.
/// </summary>
/// <remarks>
/// Boot reads a corpus directory, a licence help file, an extra help file, and a song file from
/// disk. A test or a fuzzer wants the same parser over text it already holds, so the reader is a
/// seam rather than a direct <see cref="File.ReadAllText(string)"/> call. Paths are opaque to the
/// parser: the file system joins a directory and a name, an in-memory source looks the result up.
/// </remarks>
public interface IAreaFileSource
{
    /// <summary>Whether a path exists in this source.</summary>
    /// <param name="path">Path to look up.</param>
    /// <returns>Whether the source can read it.</returns>
    bool Exists(string path);

    /// <summary>Reads a path as text.</summary>
    /// <param name="path">Path to read.</param>
    /// <returns>Whole file text.</returns>
    string ReadText(string path);
}

/// <summary>The production source: the file system.</summary>
public sealed class FileSystemAreaFileSource : IAreaFileSource
{
    /// <summary>The shared instance, which holds no state.</summary>
    public static FileSystemAreaFileSource Instance { get; } = new();

    /// <inheritdoc/>
    public bool Exists(string path) => File.Exists(path);

    /// <inheritdoc/>
    public string ReadText(string path) => File.ReadAllText(path);
}

/// <summary>
/// A source over text a test or a fuzzer already holds.
/// </summary>
/// <remarks>
/// Keys are compared with the forward slash as the separator, so a path built with
/// <see cref="Path.Combine(string, string)"/> on Windows and on Linux matches the same entry.
/// </remarks>
public sealed class InMemoryAreaFileSource : IAreaFileSource
{
    private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);

    /// <summary>Creates a source over a set of paths and their text.</summary>
    /// <param name="files">Path and text pairs.</param>
    /// <exception cref="ArgumentNullException"><paramref name="files"/> is null.</exception>
    public InMemoryAreaFileSource(IEnumerable<KeyValuePair<string, string>> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        foreach ((string path, string text) in files)
        {
            _files[Normalize(path)] = text;
        }
    }

    /// <summary>Adds or replaces one path.</summary>
    /// <param name="path">Path to store.</param>
    /// <param name="text">Text to answer.</param>
    public void Add(string path, string text) => _files[Normalize(path)] = text;

    /// <inheritdoc/>
    public bool Exists(string path) => _files.ContainsKey(Normalize(path));

    /// <inheritdoc/>
    public string ReadText(string path) => _files[Normalize(path)];

    private static string Normalize(string path) => path.Replace('\\', '/');
}
