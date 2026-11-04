using RotMud.Core.Domain;

namespace RotMud.Commands.Interp;

/// <summary>
/// The area store as the builder commands see it: one way to save an area and one to save the
/// startup listing.
/// </summary>
/// <remarks>
/// <para>
/// The command layer cannot reach storage, so the writer stands behind this interface exactly as
/// <see cref="IBanControl"/> and <see cref="ICharacterArchive"/> stand behind theirs. The
/// implementation renders the text on the pulse thread and queues the row, so the loop never
/// waits on SQLite.
/// </para>
/// <para>
/// Each call answers with the failure to report, or <see langword="null"/> when the work was
/// accepted, so a command can print the source's success line instead of a refusal. A storage
/// failure after acceptance is logged by the worker, like every other queued write in the port.
/// </para>
/// </remarks>
public interface IAreaSaver
{
    /// <summary>Saves one area, replacing the stored copy.</summary>
    /// <param name="area">Area to save.</param>
    /// <returns>The failure to report, or <see langword="null"/> when the save was queued.</returns>
    string? Save(Area area);

    /// <summary>Saves the startup listing, the <c>area.lst</c> the loader reads.</summary>
    /// <param name="areas">Loaded areas, in load order.</param>
    /// <returns>The failure to report, or <see langword="null"/> when the save was queued.</returns>
    string? SaveList(IEnumerable<Area> areas);
}
