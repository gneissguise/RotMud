using Microsoft.Extensions.Logging;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.IO.Area;

namespace RotMud.Server.Persistence;

/// <summary>
/// The area files on disk, which is where <c>asave</c> writes.
/// </summary>
/// <remarks>
/// <para>
/// The command layer cannot touch the disk, so it reaches this class through
/// <see cref="IAreaSaver"/>. The text itself comes from <see cref="AreaWriter"/>, and this class
/// only decides where it lands: one name from the area header for the area, and the configured
/// list path for the startup listing.
/// </para>
/// <para>
/// The write is synchronous because a builder typing <c>asave</c> is not a hot path and the
/// source reports success only after the file closed. A failure is returned as a line the
/// command prints, so the builder never reads "Area saved." over a file that was not written.
/// </para>
/// </remarks>
public sealed class AreaSaver : IAreaSaver
{
    private readonly string _directory;
    private readonly string _listPath;
    private readonly ILogger<AreaSaver> _log;

    /// <summary>Creates the saver.</summary>
    /// <param name="directory">Directory the area files live in.</param>
    /// <param name="listPath">Path of the startup listing.</param>
    /// <param name="log">Logger for the failures that reach no player.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public AreaSaver(string directory, string listPath, ILogger<AreaSaver> log)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(listPath);
        ArgumentNullException.ThrowIfNull(log);

        _directory = directory;
        _listPath = listPath;
        _log = log;
    }

    /// <inheritdoc />
    public string? Save(Area area)
    {
        ArgumentNullException.ThrowIfNull(area);

        return Write(Path.Combine(_directory, FileNameOf(area)), AreaWriter.Write(area));
    }

    /// <inheritdoc />
    public string? SaveList(IEnumerable<Area> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);

        return Write(_listPath, AreaWriter.WriteAreaList(areas));
    }

    /// <summary>Adds the extension the loader matches when the header carries none.</summary>
    /// <param name="area">Area being written.</param>
    /// <returns>The file name to write.</returns>
    private static string FileNameOf(Area area)
    {
        string name = area.Header.FileName;

        return name.EndsWith(".are", StringComparison.OrdinalIgnoreCase) ? name : name + ".are";
    }

    private string? Write(string path, string text)
    {
        try
        {
            File.WriteAllText(path, text);
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _log.LogError(error, "RotMud: writing {Path} failed.", path);
            return $"Area save failed: {error.Message}";
        }
    }
}
