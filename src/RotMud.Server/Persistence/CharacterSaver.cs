using System.Diagnostics;
using System.Threading.Channels;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Diagnostics;

namespace RotMud.Server.Persistence;

/// <summary>
/// Snapshots characters for persistence and hands the documents to a background
/// writer.
/// </summary>
/// <remarks>
/// <para>
/// Snapshotting is the part that must happen on the pulse thread, because only
/// that thread may read a character's live state. The document it produces is
/// immutable, so the write itself is free to run anywhere.
/// </para>
/// <para>
/// The queue is bounded and drops the oldest entry when full. Two saves of the
/// same character differ only in age, so discarding the older snapshot is the
/// correct overload behaviour: the row always converges on the newest state and
/// a save storm can never grow memory without limit.
/// </para>
/// </remarks>
public sealed class CharacterSaver
{
    /// <summary>How many pending snapshots are retained before the oldest is dropped.</summary>
    public const int QueueCapacity = 512;

    private readonly Channel<CharacterSaveData> _queue;
    private readonly TimeProvider _clock;
    private readonly object _writeGate = new();
    private readonly RotMudTelemetry? _telemetry;
    private TaskCompletionSource? _write;

    /// <summary>Creates the saver.</summary>
    /// <param name="clock">Clock used for the save timestamp.</param>
    /// <param name="telemetry">Meter and activity source, or null when saving is not instrumented.</param>
    /// <exception cref="ArgumentNullException"><paramref name="clock"/> is null.</exception>
    public CharacterSaver(TimeProvider clock, RotMudTelemetry? telemetry = null)
    {
        ArgumentNullException.ThrowIfNull(clock);

        _clock = clock;
        _telemetry = telemetry;
        _queue = Channel.CreateBounded<CharacterSaveData>(new BoundedChannelOptions(QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true,
        });
    }

    /// <summary>Snapshots a character and queues the document. Pulse thread only.</summary>
    /// <param name="character">Character to snapshot.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public void Save(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        // save_char_obj returns immediately for a mobile: only players persist.
        if (character.IsNpc)
        {
            return;
        }

        if (_telemetry is null)
        {
            SaveCore(character);
            return;
        }

        Activity? activity = _telemetry.StartSave();
        bool failed = false;

        try
        {
            SaveCore(character);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            _telemetry.RecordSave(activity, failed);
        }
    }

    private void SaveCore(Character character) =>
        _queue.Writer.TryWrite(CharacterSaveData.FromCharacter(character, _clock.GetUtcNow()));

    /// <summary>Snapshots already waiting to be written.</summary>
    public int PendingCount => _queue.Reader.Count;

    /// <summary>
    /// Closes the queue so the worker can finish and stop accepting snapshots.
    /// </summary>
    /// <remarks>
    /// Called once at shutdown by <see cref="CharacterSaveWorker.StopAsync"/>, after the pulse
    /// loop has stopped and after <c>ServerControl.Halt</c> has queued its snapshots. A write
    /// that arrives afterwards is dropped, because the process is leaving and nothing is left to
    /// drain it.
    /// </remarks>
    public void Complete() => _queue.Writer.TryComplete();

    /// <summary>Reads snapshots until the channel is completed and emptied.</summary>
    /// <returns>An asynchronous sequence of documents, oldest first.</returns>
    /// <remarks>
    /// There is deliberately no cancellation token. The only consumer is the save worker, and a
    /// token here is exactly what lost a shutdown's worth of snapshots: cancelling the read
    /// abandoned whatever the halt had just queued. <see cref="Complete"/> is the way to end the
    /// loop, and a hung write is bounded by the host's shutdown timeout instead.
    /// </remarks>
    public IAsyncEnumerable<CharacterSaveData> ReadAllAsync() => _queue.Reader.ReadAllAsync();

    /// <summary>Completes after the next snapshot is stored, so a caller can await a row.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes after the writer stores a snapshot, or cancels with the token.</returns>
    /// <remarks>
    /// <para>
    /// A host that has to know a character is durable would otherwise poll the table. The wake
    /// source exists only while somebody waits and is cleared as it is completed, so a caller that
    /// reads the row and gives up costs nothing.
    /// </para>
    /// <para>
    /// Any stored snapshot wakes every waiter, because the queue has no way to know which row a
    /// caller cares about. That is enough for the caller to re-read and decide, and it keeps the
    /// saver out of the business of indexing names.
    /// </para>
    /// </remarks>
    public Task WaitForWriteAsync(CancellationToken cancellationToken = default)
    {
        Task written;

        lock (_writeGate)
        {
            _write ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
            written = _write.Task;
        }

        return written.WaitAsync(cancellationToken);
    }

    /// <summary>Wakes everyone waiting for a stored snapshot. Called by the writer loop.</summary>
    internal void MarkWritten()
    {
        TaskCompletionSource? write;

        lock (_writeGate)
        {
            write = _write;
            _write = null;
        }

        write?.TrySetResult();
    }
}
