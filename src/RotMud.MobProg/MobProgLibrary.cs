// Ported from RoT 1.4 (rot14-src/src/db.c, mprog_list and get_mprog_index).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

namespace RotMud.MobProg;

/// <summary>
/// Every area's runnable programs in one index, keyed by the area a vnum resolves to.
/// </summary>
/// <remarks>
/// The source keeps one linked list of program records and finds them with
/// <c>get_mprog_index</c>; the port keeps one <see cref="MobProgSet"/> per area, because a set is
/// what an area reload replaces. <see cref="Find"/> resolves a vnum to its area and asks that
/// set, which is a dictionary lookup per trigger rather than a walk of a list.
/// </remarks>
public sealed class MobProgLibrary : IDisposable
{
    private readonly MudWorld _world;
    private readonly Dictionary<Area, MobProgSet> _sets = [];
    private bool _disposed;

    private MobProgLibrary(MudWorld world) => _world = world;

    /// <summary>How many programs the library can run, across every area.</summary>
    public int Count
    {
        get
        {
            int count = 0;

            foreach (MobProgSet set in _sets.Values)
            {
                count += set.Count;
            }

            return count;
        }
    }

    /// <summary>Every program that could not be parsed, with the area that carries it.</summary>
    public IReadOnlyList<string> Failures { get; private set; } = [];

    /// <summary>Parses every <c>#MOBPROGS</c> record the world loaded, one area at a time.</summary>
    /// <remarks>
    /// The name is the one the C port used when it emitted a delegate; nothing is compiled now. A
    /// record that fails to parse lands in <see cref="Failures"/> and the rest of the area still loads.
    /// </remarks>
    /// <param name="world">World whose areas carry the records.</param>
    /// <returns>The library, which the caller disposes when the world is dropped.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static MobProgLibrary Compile(MudWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        MobProgLibrary library = new(world);
        List<string> failures = [];

        foreach (Area area in world.Areas)
        {
            if (area.MobProgs.Count == 0)
            {
                continue;
            }

            MobProgSet set = MobProgSet.Compile(area.Header.FileName, area.MobProgs);
            library._sets[area] = set;

            foreach (MobProgFailure failure in set.Failures)
            {
                failures.Add($"{area.Header.FileName}: {failure}");
            }
        }

        library.Failures = failures;

        return library;
    }

    /// <summary>Finds a program by vnum, ready to be invoked.</summary>
    /// <param name="vnum">Program vnum a binding names.</param>
    /// <returns>The delegate, or null when no loaded area holds that program.</returns>
    public Action<ProgContext>? Find(int vnum)
    {
        if (_disposed || _world.GetAreaForVnum(vnum) is not Area area)
        {
            return null;
        }

        return _sets.TryGetValue(area, out MobProgSet? set) ? set.Find(vnum) : null;
    }

    /// <summary>Drops every area's programs. The library cannot answer after this.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (MobProgSet set in _sets.Values)
        {
            set.Dispose();
        }

        _sets.Clear();
    }
}
