namespace RotMud.TestKit;

/// <summary>
/// A throwaway directory for file-backed persistence tests, removed when the test ends.
/// </summary>
public sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rotmud-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    /// <summary>Absolute path of the directory.</summary>
    public string Path { get; }

    /// <summary>Writes a file into the directory.</summary>
    /// <param name="name">File name.</param>
    /// <param name="content">Text to write.</param>
    public void Write(string name, string content) =>
        File.WriteAllText(System.IO.Path.Combine(Path, name), content);

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp directory is harmless.
        }
    }
}
