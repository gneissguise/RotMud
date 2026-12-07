using IOPath = System.IO.Path;

namespace RotMud.Server.Logging;

/// <summary>
/// Settings for the file log sink, bound from <c>Logging:File</c>.
/// </summary>
/// <remarks>
/// <para>
/// The sink writes beside the console rather than replacing it: the terminal is still the first
/// place an operator looks at boot, and the file is what survives the scrollback.
/// </para>
/// <para>
/// It is off by default. A deployment that leaves it off writes only <c>RotMud:DatabasePath</c>,
/// and the log driver already collects stdout, so a file would be a second copy in a place the
/// operator did not choose. A console session that wants the record after the terminal has
/// scrolled sets <see cref="Enabled"/> explicitly, and the file then lives under
/// <c>content/logs/</c> beside the other shipped paths.
/// </para>
/// </remarks>
public sealed class FileLogOptions
{
    /// <summary>Configuration section the options are bound from.</summary>
    public const string SectionName = "Logging:File";

    /// <summary>
    /// Whether the sink writes at all. Off unless an operator asks for it, because the console is
    /// the one log a container already collects.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Log file path, relative to the repository root unless it is rooted. In a published bundle
    /// the repository root is the application directory.
    /// </summary>
    public string Path { get; set; } = "content/logs/rotmud.log";

    /// <summary>Minimum level the file sink accepts.</summary>
    /// <remarks>
    /// This is a floor for this sink only, so the file can be noisier or quieter than the console.
    /// The category rules under <c>Logging:LogLevel</c> still apply on top of it, which keeps
    /// <c>Microsoft.AspNetCore</c> at its configured level for both.
    /// </remarks>
    public LogLevel Level { get; set; } = LogLevel.Information;

    /// <summary>Entries that may wait for the writer before the oldest are dropped.</summary>
    public int QueueCapacity { get; set; } = 4096;

    /// <summary>Resolves <see cref="Path"/> against a content root.</summary>
    /// <param name="contentRootPath">Directory a relative path is joined to.</param>
    /// <returns>An absolute path.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="contentRootPath"/> is null.</exception>
    public string ResolvePath(string contentRootPath)
    {
        ArgumentNullException.ThrowIfNull(contentRootPath);

        return IOPath.IsPathRooted(Path)
            ? Path
            : IOPath.GetFullPath(IOPath.Combine(contentRootPath, Path));
    }
}
