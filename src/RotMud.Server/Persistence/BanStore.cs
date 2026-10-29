using System.Globalization;
using System.Threading.Channels;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Server.Persistence;

/// <summary>
/// Holds the ban list and writes it to <c>ban.txt</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4 (<c>ban.c</c>), copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Reading is a snapshot field, so the login path can ask a question without a lock. Writing
/// follows the boards: only a permanent record reaches the file, the file is removed when no
/// permanent record is left, and the write itself is queued so a staff command never blocks
/// the pulse loop on the disk.
/// </para>
/// <para>
/// A temporary ban therefore disappears on restart, which is exactly what the source does: the
/// distinction between <c>ban</c> and <c>permban</c> is this filter and nothing else.
/// </para>
/// </remarks>
public sealed class BanStore : IBanControl
{
    /// <summary>File name the source uses, <c>BAN_FILE</c> in <c>merc.h</c>.</summary>
    public const string FileName = "ban.txt";

    private readonly Channel<BanList> _queue;
    private readonly string _path;
    private volatile BanList _current = BanList.Empty;

    /// <summary>Creates the store.</summary>
    /// <param name="path">Absolute path of the ban file.</param>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    public BanStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        _path = path;
        _queue = Channel.CreateBounded<BanList>(new BoundedChannelOptions(16)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true,
        });
    }

    /// <inheritdoc />
    public IReadOnlyList<BanEntry> Entries => _current.Entries;

    /// <summary>The snapshot the login path reads.</summary>
    public BanList Current => _current;

    /// <summary>Reads the file once, at boot, before any connection is accepted.</summary>
    /// <returns>The number of records loaded.</returns>
    public int Load()
    {
        _current = File.Exists(_path) ? Parse(File.ReadAllLines(_path)) : BanList.Empty;

        return _current.Entries.Count;
    }

    /// <inheritdoc />
    public void Add(BanEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        BanList next = _current.With(entry);
        _current = next;
        _queue.Writer.TryWrite(next);
    }

    /// <inheritdoc />
    public bool Remove(string name)
    {
        BanList next = _current.Without(name, out BanEntry? removed);

        if (removed is null)
        {
            return false;
        }

        _current = next;
        _queue.Writer.TryWrite(next);

        return true;
    }

    /// <summary>Reads the queued snapshots until the token is cancelled.</summary>
    /// <param name="cancellationToken">Stops the read loop.</param>
    /// <returns>An asynchronous sequence of snapshots, oldest first.</returns>
    public IAsyncEnumerable<BanList> ReadAllAsync(CancellationToken cancellationToken) =>
        _queue.Reader.ReadAllAsync(cancellationToken);

    /// <summary>Writes a snapshot to disk. Background worker only.</summary>
    /// <param name="list">Snapshot to write.</param>
    /// <returns>Whether a file was written, which is false when nothing permanent is left.</returns>
    public bool Save(BanList list)
    {
        ArgumentNullException.ThrowIfNull(list);

        List<string> lines = [];

        foreach (BanEntry entry in list.Entries)
        {
            if (entry.IsPermanent)
            {
                lines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0,-20} {1,-2} {2}",
                    entry.Name,
                    entry.Level,
                    FormatFlags(entry.Flags)));
            }
        }

        if (lines.Count == 0)
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }

            return false;
        }

        File.WriteAllLines(_path, lines);
        return true;
    }

    /// <summary>Parses the file the source writes.</summary>
    /// <param name="lines">File contents.</param>
    /// <returns>The snapshot.</returns>
    /// <remarks>
    /// Each line is a name, a level, and the flag letters, which is what
    /// <c>fread_word</c>, <c>fread_number</c>, and <c>fread_flag</c> read in that order.
    /// A malformed line is skipped rather than aborting the boot, because one bad line must
    /// not leave the server unbootable.
    /// </remarks>
    public static BanList Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        BanList list = BanList.Empty;

        foreach (string line in lines)
        {
            ReadOnlySpan<char> remaining = line.AsSpan().Trim();

            if (remaining.IsEmpty)
            {
                continue;
            }

            int nameEnd = remaining.IndexOf(' ');
            if (nameEnd <= 0)
            {
                continue;
            }

            ReadOnlySpan<char> name = remaining[..nameEnd];
            remaining = remaining[(nameEnd + 1)..].TrimStart();

            int levelEnd = remaining.IndexOf(' ');
            ReadOnlySpan<char> levelText = levelEnd < 0 ? remaining : remaining[..levelEnd];
            ReadOnlySpan<char> flagText = levelEnd < 0 ? default : remaining[(levelEnd + 1)..].Trim();

            if (!int.TryParse(levelText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
            {
                continue;
            }

            list = list.With(new BanEntry(name.ToString(), level, ParseFlags(flagText)));
        }

        return list;
    }

    private static BanFlags ParseFlags(ReadOnlySpan<char> text)
    {
        BanFlags flags = BanFlags.None;

        foreach (char letter in text)
        {
            flags |= letter switch
            {
                'A' or 'a' => BanFlags.Suffix,
                'B' or 'b' => BanFlags.Prefix,
                'C' or 'c' => BanFlags.Newbies,
                'D' or 'd' => BanFlags.All,
                'E' or 'e' => BanFlags.Permit,
                'F' or 'f' => BanFlags.Permanent,
                _ => BanFlags.None,
            };
        }

        // A record whose flags failed to parse is still a record; the source would have read
        // zero and treated it the same way.
        return flags;
    }

    private static string FormatFlags(BanFlags flags)
    {
        Span<char> text = stackalloc char[6];
        int length = 0;

        if ((flags & BanFlags.Suffix) != 0)
        {
            text[length++] = 'A';
        }

        if ((flags & BanFlags.Prefix) != 0)
        {
            text[length++] = 'B';
        }

        if ((flags & BanFlags.Newbies) != 0)
        {
            text[length++] = 'C';
        }

        if ((flags & BanFlags.All) != 0)
        {
            text[length++] = 'D';
        }

        if ((flags & BanFlags.Permit) != 0)
        {
            text[length++] = 'E';
        }

        if ((flags & BanFlags.Permanent) != 0)
        {
            text[length++] = 'F';
        }

        return new string(text[..length]);
    }
}
