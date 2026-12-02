// Ported from RoT 1.4 (rot14-src/src/ban.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The <c>BAN_*</c> bits of a ban record, the closed six-letter vector <c>ban.c</c> writes
/// to <c>ban.txt</c>.
/// </summary>
/// <remarks>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </remarks>
[Flags]
public enum BanFlags : ulong
{
    /// <summary>No bit, which matches nothing.</summary>
    None = 0,

    /// <summary><c>BAN_SUFFIX</c> (<c>A</c>): the name is matched against the end of a host.</summary>
    Suffix = 1UL << 0,

    /// <summary><c>BAN_PREFIX</c> (<c>B</c>): the name is matched against the start of a host.</summary>
    Prefix = 1UL << 1,

    /// <summary><c>BAN_NEWBIES</c> (<c>C</c>): refuses a name that has no character yet.</summary>
    Newbies = 1UL << 2,

    /// <summary><c>BAN_ALL</c> (<c>D</c>): refuses the connection at accept time.</summary>
    All = 1UL << 3,

    /// <summary><c>BAN_PERMIT</c> (<c>E</c>): refuses the connection unless the character is permitted.</summary>
    Permit = 1UL << 4,

    /// <summary><c>BAN_PERMANENT</c> (<c>F</c>): the record survives a restart, which is the only kind written to the file.</summary>
    Permanent = 1UL << 5,
}

/// <summary>One ban record: the site pattern, the trust of whoever set it, and its bits.</summary>
/// <param name="Name">Host fragment, without the <c>*</c> wildcards the pattern prints.</param>
/// <param name="Level">Trust of the staff member who set it, the <c>pban-&gt;level</c> field.</param>
/// <param name="Flags">Which tests the record answers and whether it is permanent.</param>
public sealed record BanEntry(string Name, int Level, BanFlags Flags)
{
    /// <summary>Whether the record survives a restart.</summary>
    public bool IsPermanent => (Flags & BanFlags.Permanent) != 0;

    /// <summary>
    /// The record as the listing prints it: a leading <c>*</c> for a prefix record and a
    /// trailing one for a suffix record.
    /// </summary>
    public string Pattern =>
        ((Flags & BanFlags.Prefix) != 0 ? "*" : "")
        + Name
        + ((Flags & BanFlags.Suffix) != 0 ? "*" : "");
}

/// <summary>
/// An immutable snapshot of the ban list, the <c>ban_list</c> the source walks.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source keeps a mutable linked list guarded by nothing, which is safe only because the
/// login path and the staff commands both run on the same thread. The port keeps the same
/// guarantee by replacing the whole snapshot on every change, so a reader that took a
/// reference can never observe a half-edited list.
/// </para>
/// </remarks>
public sealed class BanList
{
    /// <summary>The empty list.</summary>
    public static readonly BanList Empty = new([]);

    private readonly BanEntry[] _entries;

    private BanList(BanEntry[] entries) => _entries = entries;

    /// <summary>Every record, newest first, as the source prepends.</summary>
    public IReadOnlyList<BanEntry> Entries => _entries;

    /// <summary>
    /// Adds a record, replacing any earlier one with the same name, the delete-then-prepend
    /// the source's <c>ban_site</c> performs.
    /// </summary>
    /// <param name="entry">Record to add.</param>
    /// <returns>A new snapshot.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="entry"/> is null.</exception>
    public BanList With(BanEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        List<BanEntry> next = new(_entries.Length + 1) { entry };

        foreach (BanEntry existing in _entries)
        {
            if (!existing.Name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                next.Add(existing);
            }
        }

        return new BanList([.. next]);
    }

    /// <summary>Removes the record whose name matches, the <c>do_allow</c> path.</summary>
    /// <param name="name">Exact name to remove.</param>
    /// <param name="removed">The record that was removed, or null.</param>
    /// <returns>A new snapshot, or this instance when nothing matched.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    public BanList Without(string name, out BanEntry? removed)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        removed = null;
        List<BanEntry> next = new(_entries.Length);

        foreach (BanEntry existing in _entries)
        {
            if (removed is null && existing.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                removed = existing;
                continue;
            }

            next.Add(existing);
        }

        return removed is null ? this : new BanList([.. next]);
    }

    /// <summary>Finds the record with an exact name, or null.</summary>
    /// <param name="name">Name to look for.</param>
    /// <returns>The record, or null.</returns>
    public BanEntry? Find(string name)
    {
        // A plain loop rather than a LINQ search: this runs on the login path, where the closure
        // and the enumerator are the only allocations the query would add.
        foreach (BanEntry entry in _entries)
        {
            if (entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether a host matches a record of the given kind, the <c>check_ban</c> port.
    /// </summary>
    /// <param name="host">Remote address the transport recorded.</param>
    /// <param name="kind">One <c>BAN_*</c> bit, which selects which records are considered.</param>
    /// <returns>Whether the host is banned for that reason.</returns>
    /// <remarks>
    /// The source lowercases the host, then runs four tests. The first three require a
    /// wildcard bit and one comparison; the fourth compares all three ways with no wildcard
    /// condition at all. That last branch makes the first three redundant, so a record with
    /// <c>*</c> markers matches exactly the hosts a record without them would, and the
    /// wildcards only change how the listing prints. The port keeps the one test the four
    /// reduce to rather than transcribing branches that cannot change an answer. It also
    /// compares the host span directly, because the source's lowercased copy was one string
    /// per connection and a case-insensitive span comparison needs none.
    /// </remarks>
    public bool Matches(ReadOnlySpan<char> host, BanFlags kind)
    {
        if (kind == BanFlags.None || host.IsEmpty || _entries.Length == 0)
        {
            return false;
        }

        foreach (BanEntry entry in _entries)
        {
            if ((entry.Flags & kind) == 0)
            {
                continue;
            }

            ReadOnlySpan<char> name = entry.Name;

            if (host.Contains(name, StringComparison.OrdinalIgnoreCase)
                || host.EndsWith(name, StringComparison.OrdinalIgnoreCase)
                || host.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
