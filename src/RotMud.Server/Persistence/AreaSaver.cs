using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.IO.Area;

namespace RotMud.Server.Persistence;

/// <summary>
/// Queues the area saves a builder asks for, the <c>asave</c> half of the store.
/// </summary>
/// <remarks>
/// <para>
/// The command layer cannot touch storage, so it reaches this class through
/// <see cref="IAreaSaver"/>. The text comes from <see cref="AreaWriter"/> on the pulse thread,
/// because rendering is pure string work, and the row is written by
/// <see cref="AreaSaveWorker"/> so the pulse loop never waits on SQLite.
/// </para>
/// <para>
/// The queue is bounded and drops the oldest item when full. A dropped write is recoverable
/// because every write is a whole-area snapshot: the next save of that area carries everything
/// the missed one held.
/// </para>
/// </remarks>
public sealed class AreaSaver : IAreaSaver
{
    /// <summary>How many pending writes are retained before the oldest is dropped.</summary>
    public const int QueueCapacity = 64;

    private readonly Channel<AreaWork> _queue;
    private readonly ILogger<AreaSaver> _log;

    /// <summary>Creates the saver.</summary>
    /// <param name="log">Logger for the refusal that reaches no player.</param>
    /// <exception cref="ArgumentNullException"><paramref name="log"/> is null.</exception>
    public AreaSaver(ILogger<AreaSaver> log)
    {
        ArgumentNullException.ThrowIfNull(log);

        _log = log;
        _queue = Channel.CreateBounded<AreaWork>(new BoundedChannelOptions(QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true,
        });
    }

    /// <summary>Queued writes not yet applied.</summary>
    public int PendingCount => _queue.Reader.Count;

    /// <inheritdoc />
    public string? Save(Area area)
    {
        ArgumentNullException.ThrowIfNull(area);

        return Enqueue(new SaveAreaDocument(area.Vnum, FileNameOf(area), AreaWriter.Write(area)));
    }

    /// <inheritdoc />
    public string? SaveList(IEnumerable<Area> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);

        return Enqueue(new SaveAreaList(AreaWriter.WriteAreaList(areas)));
    }

    /// <summary>Applies one unit of work, which the hosted worker calls.</summary>
    /// <param name="work">Work to apply.</param>
    /// <param name="store">Store the row is written through.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static void Apply(AreaWork work, AreaStore store)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(store);

        switch (work)
        {
            case SaveAreaDocument area:
                store.SaveArea(area.AreaVnum, area.FileName, area.Text);
                break;

            case SaveAreaList list:
                store.SaveList(list.Text);
                break;

            default:
                break;
        }
    }

    /// <summary>Waits for the next unit of work, which the hosted worker calls.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The work item, or null when the queue is closed.</returns>
    public async ValueTask<AreaWork?> ReadAsync(CancellationToken cancellationToken) =>
        await _queue.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false)
            && _queue.Reader.TryRead(out AreaWork? work)
            ? work
            : null;

    /// <summary>Takes one item without waiting, which the shutdown drain calls.</summary>
    /// <param name="work">The work item, or null when the queue is empty.</param>
    /// <returns><see langword="true"/> when an item was returned.</returns>
    public bool TryRead(out AreaWork? work) => _queue.Reader.TryRead(out work);

    /// <summary>Closes the queue, so the worker finishes what is pending and stops.</summary>
    public void Complete() => _queue.Writer.TryComplete();

    private string? Enqueue(AreaWork work)
    {
        if (_queue.Writer.TryWrite(work))
        {
            return null;
        }

        _log.LogError("RotMud: an area save was refused because the save queue is closed.");

        return "Area save failed: the server is shutting down.";
    }

    /// <summary>Adds the extension the loader matches when the header carries none.</summary>
    /// <param name="area">Area being written.</param>
    /// <returns>The stored file name.</returns>
    private static string FileNameOf(Area area)
    {
        string name = area.Header.FileName;

        return name.EndsWith(".are", StringComparison.OrdinalIgnoreCase) ? name : name + ".are";
    }
}

/// <summary>One unit of queued area work: an area document or the startup listing.</summary>
public abstract record AreaWork;

/// <summary>One area's text, queued for the worker.</summary>
/// <param name="AreaVnum">OLC number the area holds.</param>
/// <param name="FileName">Area file name.</param>
/// <param name="Text">Full <c>AreaWriter</c> output.</param>
public sealed record SaveAreaDocument(int AreaVnum, string FileName, string Text) : AreaWork;

/// <summary>The startup listing, queued for the worker.</summary>
/// <param name="Text">Listing text.</param>
public sealed record SaveAreaList(string Text) : AreaWork;
