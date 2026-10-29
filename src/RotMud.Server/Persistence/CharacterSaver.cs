using System.Threading.Channels;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;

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

    /// <summary>Creates the saver.</summary>
    /// <param name="clock">Clock used for the save timestamp.</param>
    /// <exception cref="ArgumentNullException"><paramref name="clock"/> is null.</exception>
    public CharacterSaver(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        _clock = clock;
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

        _queue.Writer.TryWrite(CharacterSaveData.FromCharacter(character, _clock.GetUtcNow()));
    }

    /// <summary>Snapshots already waiting to be written.</summary>
    public int PendingCount => _queue.Reader.Count;

    /// <summary>Reads snapshots until the token is cancelled or the channel completes.</summary>
    /// <param name="cancellationToken">Stops the read loop.</param>
    /// <returns>An asynchronous sequence of documents, oldest first.</returns>
    public IAsyncEnumerable<CharacterSaveData> ReadAllAsync(CancellationToken cancellationToken) =>
        _queue.Reader.ReadAllAsync(cancellationToken);
}
