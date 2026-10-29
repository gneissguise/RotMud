using System.Threading.Channels;

namespace RotMud.Server.Persistence;

/// <summary>
/// Queues character removals so the row is dropped off the pulse thread.
/// </summary>
/// <remarks>
/// <para>
/// A delete is one statement, but it is still disk I/O and the server instructions
/// forbid that on the pulse loop. The verb queues the normalised name here and a
/// background worker performs the removal, which is the same shape as
/// <see cref="CharacterSaver"/>.
/// </para>
/// <para>
/// The queue is separate from the save queue on purpose. A save queued before a
/// delete may run after it, and because <see cref="CharacterRepository.SaveAsync"/>
/// is an update rather than an upsert that late save matches no row and is discarded.
/// Nothing can therefore resurrect a deleted character.
/// </para>
/// </remarks>
public sealed class CharacterDeleter
{
    /// <summary>How many pending removals are retained before the oldest is dropped.</summary>
    public const int QueueCapacity = 64;

    private readonly Channel<string> _queue;

    /// <summary>Creates the queue.</summary>
    public CharacterDeleter()
    {
        _queue = Channel.CreateBounded<string>(new BoundedChannelOptions(QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true,
        });
    }

    /// <summary>Queues a removal. Pulse thread only.</summary>
    /// <param name="nameNormalized">Login key of the character to remove.</param>
    /// <exception cref="ArgumentException">The name is empty or whitespace.</exception>
    public void Delete(string nameNormalized)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameNormalized);

        _queue.Writer.TryWrite(nameNormalized);
    }

    /// <summary>Removals still waiting to be performed.</summary>
    public int PendingCount => _queue.Reader.Count;

    /// <summary>Reads names until the token is cancelled.</summary>
    /// <param name="cancellationToken">Stops the read loop.</param>
    /// <returns>An asynchronous sequence of normalised names, oldest first.</returns>
    public IAsyncEnumerable<string> ReadAllAsync(CancellationToken cancellationToken) =>
        _queue.Reader.ReadAllAsync(cancellationToken);
}
