// Ported from RoT 1.4 (ROT1_4Src/src/note.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Threading.Channels;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;

namespace RotMud.Server.Persistence;

/// <summary>
/// Queues note board writes and report lines so the pulse loop never touches storage, the
/// <c>save_notes</c> and <c>append_file</c> equivalents.
/// </summary>
/// <remarks>
/// <para>
/// The source rewrites a whole board file on every post and removal, and appends a line for
/// <c>bug</c> and <c>typo</c>. Both are blocking work, which the server instructions forbid on
/// the pulse loop, so the command snapshots what it changed and this queue does the writing.
/// </para>
/// <para>
/// The queue is bounded and drops the oldest item when full. A dropped board write is
/// recoverable because every write is a whole-board snapshot: the next write carries the state
/// that was missed.
/// </para>
/// </remarks>
public sealed class BoardSaver
{
    /// <summary>How many pending writes are retained before the oldest is dropped.</summary>
    public const int QueueCapacity = 64;

    private readonly Channel<BoardWork> _queue;
    private readonly SqliteDatabase _database;
    private readonly TimeProvider _clock;

    /// <summary>Creates the saver.</summary>
    /// <param name="database">Database the boards, reports, and roster live in.</param>
    /// <param name="clock">Clock for report stamps, or null for the system clock.</param>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> is null.</exception>
    public BoardSaver(SqliteDatabase database, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(database);

        _database = database;
        _clock = clock ?? TimeProvider.System;
        _queue = Channel.CreateBounded<BoardWork>(new BoundedChannelOptions(QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true,
        });
    }

    /// <summary>Queued writes not yet applied.</summary>
    public int PendingCount => _queue.Reader.Count;

    /// <summary>Snapshots every board and queues the write. Pulse thread only.</summary>
    /// <param name="book">Book to snapshot.</param>
    /// <exception cref="ArgumentNullException"><paramref name="book"/> is null.</exception>
    public void Save(NoteBook book)
    {
        ArgumentNullException.ThrowIfNull(book);

        List<NoteEntry>[] boards = new List<NoteEntry>[NoteKinds.Count];

        // The boards, not Enum.GetValues: the sign draft kind has no board to write.
        for (int index = 0; index < NoteKinds.Count; index++)
        {
            boards[index] = [.. book.Boards[index].Notes];
        }

        _queue.Writer.TryWrite(new SaveBoards(boards));
    }

    /// <summary>Queues one report line. Pulse thread only.</summary>
    /// <param name="channel">File stem, for example <c>bugs</c>.</param>
    /// <param name="author">Name of the character filing it.</param>
    /// <param name="text">Report text.</param>
    /// <exception cref="ArgumentNullException">The channel is null.</exception>
    public void LogReport(string channel, string author, string text)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _queue.Writer.TryWrite(new AppendReport(channel, author, text));
    }

    /// <summary>Snapshots the immortal roster and queues the write. Pulse thread only.</summary>
    /// <param name="roster">Roster to snapshot.</param>
    /// <exception cref="ArgumentNullException"><paramref name="roster"/> is null.</exception>
    public void SaveWizards(WizList roster)
    {
        ArgumentNullException.ThrowIfNull(roster);

        _queue.Writer.TryWrite(new SaveWizList([.. roster.Entries]));
    }

    /// <summary>Waits for the next unit of work, which the hosted worker calls.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The work item, or null when the queue is closed.</returns>
    public async ValueTask<BoardWork?> ReadAsync(CancellationToken cancellationToken) =>
        await _queue.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false)
            && _queue.Reader.TryRead(out BoardWork? work)
            ? work
            : null;

    /// <summary>Takes one item without waiting, which the shutdown drain calls.</summary>
    /// <param name="work">The work item, or null when the queue is empty.</param>
    /// <returns><see langword="true"/> when an item was returned.</returns>
    public bool TryRead(out BoardWork? work) => _queue.Reader.TryRead(out work);

    /// <summary>Closes the queue, so the worker finishes what is pending and stops.</summary>
    public void Complete() => _queue.Writer.TryComplete();

    /// <summary>Applies one unit of work, which the hosted worker calls.</summary>
    /// <param name="work">Work to apply.</param>
    /// <exception cref="ArgumentNullException"><paramref name="work"/> is null.</exception>
    public void Apply(BoardWork work)
    {
        ArgumentNullException.ThrowIfNull(work);

        switch (work)
        {
            case SaveBoards save:
                NoteRepository.Save(save.Boards, _database);
                break;

            case AppendReport report:
                NoteRepository.AppendReport(_database, report.Channel, report.Author, report.Text, _clock);
                break;

            case SaveWizList wizards:
                WizListRepository.Save(wizards.Entries, _database);
                break;

            default:
                break;
        }
    }
}

/// <summary>
/// One unit of queued board work: a board write, a report append, or the wizlist rewrite.
/// </summary>
public abstract record BoardWork;

/// <summary>A whole-roster write of the immortal list. The snapshot travels for the worker.</summary>
/// <param name="Entries">Entries to write, in roster order.</param>
public sealed record SaveWizList(IReadOnlyList<WizEntry> Entries) : BoardWork;

/// <summary>A whole-board write. The snapshot travels so the worker can see what changed.</summary>
/// <param name="Boards">Notes per board, in kind order.</param>
public sealed record SaveBoards(IReadOnlyList<NoteEntry>[] Boards) : BoardWork;

/// <summary>One appended report line.</summary>
/// <param name="Channel">Report channel, for example <c>bugs</c>.</param>
/// <param name="Author">Character name.</param>
/// <param name="Text">Report text.</param>
public sealed record AppendReport(string Channel, string Author, string Text) : BoardWork;
