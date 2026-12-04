using System.Buffers;
using System.Runtime.CompilerServices;

namespace RotMud.Core.Domain;

/// <summary>
/// A rented, fixed-length view of the world's entity lists, used by the pulse and tick
/// passes that must not walk a list a fight can mutate underneath them.
/// </summary>
/// <remarks>
/// <para>
/// The array comes from <see cref="ArrayPool{T}.Shared"/> and is returned with its
/// references cleared, so a dead character is not kept alive by a pooled buffer. The
/// first pulse that needs a given size allocates; every later pulse rents the same array
/// back and allocates nothing.
/// </para>
/// <para>
/// This is a <see langword="ref struct"/>: a rental is scoped to one pass and can never be
/// stored on a heap object. Nested passes rent independently, so a call that starts another
/// snapshot cannot overwrite a buffer still being walked.
/// </para>
/// </remarks>
/// <typeparam name="T">Entity type, either <see cref="Character"/> or <see cref="GameObject"/>.</typeparam>
public ref struct EntitySnapshot<T>
    where T : class
{
    private T[]? _items;
    private int _count;

    /// <summary>Copies an entity list into a pooled buffer.</summary>
    /// <param name="source">List to copy, taken in its current order.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    public EntitySnapshot(IReadOnlyList<T> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _count = source.Count;

        if (_count == 0)
        {
            _items = null;
            return;
        }

        _items = ArrayPool<T>.Shared.Rent(_count);

        for (int index = 0; index < _count; index++)
        {
            _items[index] = source[index];
        }
    }

    private EntitySnapshot(T[] items, int count)
    {
        _items = items;
        _count = count;
    }

    /// <summary>Number of entities in the view.</summary>
    public readonly int Count => _count;

    /// <summary>The copied entities, in list order.</summary>
    public readonly ReadOnlySpan<T> Span => _items is null
        ? ReadOnlySpan<T>.Empty
        : _items.AsSpan(0, _count);

    /// <summary>Gets one copied entity by index.</summary>
    /// <param name="index">Zero-based position.</param>
    /// <returns>The entity at <paramref name="index"/>.</returns>
    public readonly T this[int index] => _items![index];

    /// <summary>Copies a room's character list into a pooled buffer.</summary>
    /// <param name="room">Room whose occupant list is snapshotted.</param>
    /// <returns>The rented occupant view.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="room"/> is null.</exception>
    public static EntitySnapshot<Character> FromRoom(Room room)
    {
        ArgumentNullException.ThrowIfNull(room);

        int count = room.CharacterCount;

        if (count == 0)
        {
            return default;
        }

        Character[] items = ArrayPool<Character>.Shared.Rent(count);
        int copied = room.CopyCharacters(items);

        return new EntitySnapshot<Character>(items, copied);
    }

    /// <summary>Copies the world's live-object list into a pooled buffer.</summary>
    /// <param name="source">Live objects in creation order.</param>
    /// <returns>The rented object view.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    public static EntitySnapshot<GameObject> FromLiveObjects(LiveObjectList source)
    {
        ArgumentNullException.ThrowIfNull(source);

        int count = source.Count;

        if (count == 0)
        {
            return default;
        }

        GameObject[] items = ArrayPool<GameObject>.Shared.Rent(count);
        int copied = source.CopyTo(items);

        return new EntitySnapshot<GameObject>(items, copied);
    }

    /// <summary>Returns the buffer to the shared pool and drops its references.</summary>
    public void Dispose()
    {
        if (_items is not null)
        {
            ArrayPool<T>.Shared.Return(
                _items,
                clearArray: RuntimeHelpers.IsReferenceOrContainsReferences<T>());
            _items = null;
        }

        _count = 0;
    }
}
