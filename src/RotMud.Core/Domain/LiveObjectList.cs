using System.Collections;

namespace RotMud.Core.Domain;

/// <summary>
/// The world's live objects in creation order, backed by an intrusive doubly linked list so
/// removal is constant time without reordering the survivors.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="MudWorld.AddGameObject"/> appends at the tail, which is the order the source's
/// <c>object_list</c> exposes once its head insertion is reversed. <see cref="MudWorld.RemoveGameObject"/>
/// unlinks through <see cref="GameObject.PrevLive"/> and <see cref="GameObject.NextLive"/>.
/// </para>
/// <para>
/// The indexer walks the list and exists for tests and the occasional staff read. The pulse paths
/// use <see cref="GetEnumerator"/> or <see cref="CopyTo"/>, never the indexer.
/// </para>
/// </remarks>
public sealed class LiveObjectList : IReadOnlyList<GameObject>
{
    private GameObject? _head;
    private GameObject? _tail;
    private int _count;

    /// <summary>Number of live objects.</summary>
    public int Count => _count;

    /// <summary>Oldest live object, or null when the world holds none.</summary>
    public GameObject? Head => _head;

    /// <summary>Newest live object, or null when the world holds none.</summary>
    public GameObject? Tail => _tail;

    /// <summary>Gets a live object by its creation-order position.</summary>
    /// <param name="index">Zero-based position.</param>
    /// <returns>The object at <paramref name="index"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the live range.</exception>
    public GameObject this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            GameObject? item = _head;

            for (int step = 0; step < index; step++)
            {
                item = item!.NextLive;
            }

            return item!;
        }
    }

    /// <summary>Appends an object, or reports that it already belongs to a live list.</summary>
    /// <param name="item">Object to append.</param>
    /// <returns>Whether the object was appended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    internal bool Add(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.LiveOwner is not null)
        {
            return false;
        }

        item.LiveOwner = this;
        item.PrevLive = _tail;
        item.NextLive = null;

        if (_tail is null)
        {
            _head = item;
        }
        else
        {
            _tail.NextLive = item;
        }

        _tail = item;
        _count++;
        return true;
    }

    /// <summary>Unlinks an object in constant time.</summary>
    /// <param name="item">Object to remove.</param>
    /// <returns>Whether the object belonged to this list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    internal bool Remove(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!ReferenceEquals(item.LiveOwner, this))
        {
            return false;
        }

        if (item.PrevLive is GameObject previous)
        {
            previous.NextLive = item.NextLive;
        }
        else
        {
            _head = item.NextLive;
        }

        if (item.NextLive is GameObject next)
        {
            next.PrevLive = item.PrevLive;
        }
        else
        {
            _tail = item.PrevLive;
        }

        item.PrevLive = null;
        item.NextLive = null;
        item.LiveOwner = null;
        _count--;
        return true;
    }

    /// <summary>Copies the live objects into a caller-supplied buffer.</summary>
    /// <param name="destination">Destination buffer, sized by <see cref="Count"/>.</param>
    /// <returns>Number of objects copied.</returns>
    public int CopyTo(Span<GameObject> destination)
    {
        int copied = 0;

        for (GameObject? item = _head; item is not null && copied < destination.Length; item = item.NextLive)
        {
            destination[copied++] = item;
        }

        return copied;
    }

    /// <summary>Enumerates the live objects from oldest to newest.</summary>
    public Enumerator GetEnumerator() => new(_head);

    IEnumerator<GameObject> IEnumerable<GameObject>.GetEnumerator()
    {
        for (GameObject? item = _head; item is not null; item = item.NextLive)
        {
            yield return item;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<GameObject>)this).GetEnumerator();

    /// <summary>A struct enumerator over the intrusive live chain.</summary>
    public struct Enumerator
    {
        private GameObject? _next;
        private GameObject? _current;

        internal Enumerator(GameObject? head)
        {
            _next = head;
            _current = null;
        }

        /// <summary>The current object.</summary>
        public readonly GameObject Current => _current!;

        /// <summary>Moves to the next live object.</summary>
        /// <returns>Whether another object exists.</returns>
        public bool MoveNext()
        {
            _current = _next;
            _next = _current?.NextLive;
            return _current is not null;
        }
    }
}
