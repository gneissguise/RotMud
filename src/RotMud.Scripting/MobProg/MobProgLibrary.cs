// Ported from RoT 1.4 (rot14-src/src/db.c, mprog_list and get_mprog_index).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

namespace RotMud.Scripting.MobProg;

/// <summary>
/// Every area's compiled programs in one index, the source's global <c>mprog_list</c> viewed
/// the way a trigger needs it: by vnum.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source keeps one linked list of program records and finds them with
/// <c>get_mprog_index</c>; the port keeps one <see cref="MobProgSet"/> per area, because a set is
/// what an area reload replaces. <see cref="Find"/> resolves a vnum to its area and asks that
/// set, which is a dictionary lookup per trigger rather than a walk of a list.
/// </para>
/// <para>
/// <see cref="Compile"/> is the boot and reload step: every record in every area is parsed,
/// transpiled, compiled, and loaded, and each area's failures are reported with the area's name.
/// </para>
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

    /// <summary>Every program that could not be built, with the area that carries it.</summary>
    public IReadOnlyList<string> Failures { get; private set; } = [];

    /// <summary>
    /// Compiles every <c>#MOBPROGS</c> record the world loaded, one area at a time.
    /// </summary>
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

    /// <summary>Finds a compiled program by vnum, ready to be invoked.</summary>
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

    /// <summary>Unloads every area's images. The library cannot answer after this.</summary>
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
