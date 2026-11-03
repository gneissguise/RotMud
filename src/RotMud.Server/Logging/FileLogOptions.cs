using IOPath = System.IO.Path;

namespace RotMud.Server.Logging;

/// <summary>
/// Settings for the file log sink, bound from <c>Logging:File</c>.
/// </summary>
/// <remarks>
/// The sink writes beside the console rather than replacing it: the terminal is still the first
/// place an operator looks at boot, and the file is what survives the scrollback.
/// </remarks>
public sealed class FileLogOptions
{
    /// <summary>Configuration section the options are bound from.</summary>
    public const string SectionName = "Logging:File";

    /// <summary>Whether the sink writes at all.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Log file path, relative to the content root unless it is rooted.</summary>
    public string Path { get; set; } = "logs/rotmud.log";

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
