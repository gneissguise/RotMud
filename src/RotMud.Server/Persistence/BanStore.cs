using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Server.Persistence;

/// <summary>
/// Holds the ban list and stores it in the <c>bans</c> table.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4 (<c>ban.c</c>), copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Reading is a snapshot field, so the login path can ask a question without a lock and
/// without a query. Writing keeps the source's filter: only a permanent record is stored, so a
/// temporary ban disappears on restart, which is the only thing separating <c>ban</c> from
/// <c>permban</c>. The write itself is queued and performed by <see cref="BanSaveWorker"/>, so
/// no staff command blocks the pulse loop on the disk.
/// </para>
/// <para>
/// The source kept this list in <c>ban.txt</c>. The port keeps it beside the characters, in the
/// same file and under the same WAL settings, because a second hand-maintained format is one
/// more thing an operator can get wrong on a live server.
/// </para>
/// </remarks>
public sealed class BanStore : IBanControl
{
    private readonly Channel<BanList> _queue;
    private readonly SqliteDatabase _database;

    /// <summary>The published snapshot. Swapped with <see cref="Interlocked.CompareExchange{T}(ref T, T, T)"/>.</summary>
    private BanList _current = BanList.Empty;

    /// <summary>Creates the store.</summary>
    /// <param name="database">Database that owns the <c>bans</c> table.</param>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> is null.</exception>
    public BanStore(SqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

        _database = database;
        _queue = Channel.CreateBounded<BanList>(new BoundedChannelOptions(16)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,

            // The snapshot swap is a compare-exchange loop, so a caller off the pulse thread can
            // publish too; the channel only carries the newest snapshot to the save worker.
            SingleWriter = false,
        });
    }

    /// <inheritdoc />
    public IReadOnlyList<BanEntry> Entries => Volatile.Read(ref _current).Entries;

    /// <summary>The snapshot the login path reads.</summary>
    public BanList Current => Volatile.Read(ref _current);

    /// <summary>Reads the table once, at boot, before any connection is accepted.</summary>
    /// <returns>The number of records loaded.</returns>
    public int Load()
    {
        using SqliteConnection connection = _database.Open();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = "SELECT name, level, flags FROM bans ORDER BY id DESC;";

        BanList list = BanList.Empty;

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            list = list.With(new BanEntry(
                reader.GetString(0),
                reader.GetInt32(1),
                (BanFlags)(ulong)reader.GetInt64(2)));
        }

        _current = list;

        return list.Entries.Count;
    }

    /// <inheritdoc />
    public void Add(BanEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        BanList current = Volatile.Read(ref _current);

        while (true)
        {
            BanList next = current.With(entry);
            BanList? observed = Interlocked.CompareExchange(ref _current, next, current);

            if (ReferenceEquals(observed, current))
            {
                _queue.Writer.TryWrite(next);
                return;
            }

            current = observed;
        }
    }

    /// <inheritdoc />
    public bool Remove(string name)
    {
        BanList current = Volatile.Read(ref _current);

        while (true)
        {
            BanList next = current.Without(name, out BanEntry? removed);

            if (removed is null)
            {
                return false;
            }

            BanList? observed = Interlocked.CompareExchange(ref _current, next, current);

            if (ReferenceEquals(observed, current))
            {
                _queue.Writer.TryWrite(next);
                return true;
            }

            current = observed;
        }
    }

    /// <summary>Closes the queue so the worker can finish, the twin of the character queues.</summary>
    /// <remarks>
    /// Called once at shutdown by <see cref="BanSaveWorker.StopAsync"/>. A change queued
    /// afterwards is dropped, because the process is leaving and nothing is left to write it.
    /// </remarks>
    public void Complete() => _queue.Writer.TryComplete();

    /// <summary>Reads the queued snapshots until the channel is completed and emptied.</summary>
    /// <returns>An asynchronous sequence of snapshots, oldest first.</returns>
    /// <remarks>
    /// No cancellation token, for the same reason as `CharacterSaver.ReadAllAsync`: a cancelled
    /// read abandons a change a shutdown has already queued. <see cref="Complete"/> ends the loop.
    /// </remarks>
    public IAsyncEnumerable<BanList> ReadAllAsync() => _queue.Reader.ReadAllAsync();

    /// <summary>Writes a snapshot to the table. Background worker only.</summary>
    /// <param name="list">Snapshot to write.</param>
    /// <returns>Whether any permanent record was stored.</returns>
    /// <remarks>
    /// The table is rewritten inside one transaction from the newest snapshot, which has the
    /// same net effect the file had: the newest change wins, a write lost to a crash
    /// self-corrects on the next change, and the permanent filter is the only thing that
    /// decides what survives a restart.
    /// </remarks>
    public bool Save(BanList list)
    {
        ArgumentNullException.ThrowIfNull(list);

        using SqliteConnection connection = _database.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();

        using (SqliteCommand clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM bans;";
            clear.ExecuteNonQuery();
        }

        bool stored = false;

        foreach (BanEntry entry in list.Entries)
        {
            if (!entry.IsPermanent)
            {
                continue;
            }

            using SqliteCommand insert = connection.CreateCommand();

            insert.Transaction = transaction;
            insert.CommandText = "INSERT INTO bans (name, level, flags) VALUES (@name, @level, @flags);";
            insert.Parameters.AddWithValue("@name", entry.Name);
            insert.Parameters.AddWithValue("@level", entry.Level);
            insert.Parameters.AddWithValue("@flags", (long)(ulong)entry.Flags);
            insert.ExecuteNonQuery();

            stored = true;
        }

        transaction.Commit();

        return stored;
    }
}

