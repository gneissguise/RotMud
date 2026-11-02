using RotMud.Core.Domain;

namespace RotMud.Commands.Interp;

/// <summary>
/// The area files as the builder commands see them: one way to write an area and one to write
/// the startup listing.
/// </summary>
/// <remarks>
/// <para>
/// The command layer cannot reference the file layer, so the writer stands behind this
/// interface exactly as <see cref="IBanControl"/> and <see cref="ICharacterArchive"/> stand
/// behind theirs. The implementation lives beside the transport and owns the directory the area
/// files are read from.
/// </para>
/// <para>
/// Each call answers with the failure to report, or <see langword="null"/> when the file was
/// written, so a command can print the source's success line only when the write happened.
/// </para>
/// </remarks>
public interface IAreaSaver
{
    /// <summary>Writes one area file, replacing the copy on disk.</summary>
    /// <param name="area">Area to write.</param>
    /// <returns>The failure to report, or <see langword="null"/> on success.</returns>
    string? Save(Area area);

    /// <summary>Writes the startup listing, the <c>area.lst</c> the loader reads.</summary>
    /// <param name="areas">Loaded areas, in load order.</param>
    /// <returns>The failure to report, or <see langword="null"/> on success.</returns>
    string? SaveList(IEnumerable<Area> areas);
}
