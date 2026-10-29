using RotMud.Core.Domain;

namespace RotMud.Commands.Interp;

/// <summary>
/// The ban list as a staff command sees it: a snapshot to read and two ways to change it.
/// </summary>
/// <remarks>
/// <para>
/// The command layer cannot reference the persistence layer, so the store stands behind this
/// interface exactly as <see cref="IConnectionDirectory"/> and <see cref="IServerControl"/>
/// stand behind theirs. The implementation lives in <c>RotMud.Server</c> and owns the file.
/// </para>
/// <para>
/// A context with no control behind it refuses the command rather than reporting a change
/// that never happened, which keeps a unit test from having to stand up a store.
/// </para>
/// </remarks>
public interface IBanControl
{
    /// <summary>The records that exist at the moment of the call, newest first.</summary>
    IReadOnlyList<BanEntry> Entries { get; }

    /// <summary>
    /// Records a ban, replacing any earlier record with the same name, and queues the file
    /// write. The write happens off the pulse loop.
    /// </summary>
    /// <param name="entry">Record to add.</param>
    void Add(BanEntry entry);

    /// <summary>Lifts the ban whose name matches, and queues the file write.</summary>
    /// <param name="name">Name of the record to remove.</param>
    /// <returns>Whether a record was removed.</returns>
    bool Remove(string name);
}
