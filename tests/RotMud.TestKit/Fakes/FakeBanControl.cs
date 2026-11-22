using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.TestKit;

/// <summary>An in-memory ban list, newest first, that records what a verb changed.</summary>
public sealed class FakeBanControl : IBanControl
{
    private List<BanEntry> _entries = [];

    /// <inheritdoc/>
    public IReadOnlyList<BanEntry> Entries => _entries;

    /// <summary>Records added, in order.</summary>
    public List<BanEntry> Added { get; } = [];

    /// <summary>Names asked for removal, in order.</summary>
    public List<string> Removed { get; } = [];

    /// <inheritdoc/>
    public void Add(BanEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        Added.Add(entry);
        _entries = [entry, .. _entries.Where(existing => existing.Name != entry.Name)];
    }

    /// <inheritdoc/>
    public bool Remove(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        Removed.Add(name);
        int before = _entries.Count;
        _entries = [.. _entries.Where(existing => existing.Name != name)];
        return _entries.Count != before;
    }
}
