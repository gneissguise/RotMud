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
/// The write targets are not the loader's. <c>ROT1_4Src</c> is ground truth and is never written,
/// so this class refuses any resolved target that is the corpus directory or sits under it, even
/// when a deployment points <c>RotMud:AreasWriteDirectory</c> there on purpose. The builder reads
/// the refusal instead of a success line, and the file is left alone.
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
    private readonly string _corpusRoot;
    private readonly ILogger<AreaSaver> _log;

    /// <summary>Creates the saver.</summary>
    /// <param name="directory">Directory the area files are written to.</param>
    /// <param name="listPath">Path of the startup listing.</param>
    /// <param name="corpusDirectory">Directory the loader reads, which is never written.</param>
    /// <param name="log">Logger for the failures that reach no player.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public AreaSaver(string directory, string listPath, string corpusDirectory, ILogger<AreaSaver> log)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(listPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(corpusDirectory);
        ArgumentNullException.ThrowIfNull(log);

        _directory = Path.GetFullPath(directory);
        _listPath = Path.GetFullPath(listPath);
        _corpusRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(corpusDirectory));
        _log = log;

        if (IsInsideCorpus(_directory) || IsInsideCorpus(_listPath))
        {
            _log.LogError(
                "RotMud: the area write target resolves inside the read-only corpus {Corpus}; every save will be refused.",
                _corpusRoot);
        }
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
        string target = Path.GetFullPath(path);

        if (IsInsideCorpus(target))
        {
            _log.LogError(
                "RotMud: refusing to write {Path}; it is inside the read-only corpus {Corpus}.",
                target,
                _corpusRoot);

            return "Area save refused: the area files are read-only.";
        }

        try
        {
            if (Path.GetDirectoryName(target) is { Length: > 0 } parent)
            {
                Directory.CreateDirectory(parent);
            }

            File.WriteAllText(target, text);
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _log.LogError(error, "RotMud: writing {Path} failed.", target);
            return $"Area save failed: {error.Message}";
        }
    }

    /// <summary>
    /// Whether a fully resolved path is the corpus directory or sits under it.
    /// </summary>
    /// <param name="path">Absolute path to test.</param>
    /// <returns><see langword="true"/> when the corpus would be written.</returns>
    /// <remarks>
    /// The comparison is ordinal, or case-insensitive on a case-insensitive file system, and it
    /// requires the directory separator so a sibling such as <c>area-old</c> is not mistaken for a
    /// child of <c>area</c>. A symbolic link into the corpus is not resolved: the guard is a
    /// configuration check, not a sandbox.
    /// </remarks>
    private bool IsInsideCorpus(string path)
    {
        StringComparison comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        return string.Equals(path, _corpusRoot, comparison)
            || path.StartsWith(_corpusRoot + Path.DirectorySeparatorChar, comparison);
    }
}
