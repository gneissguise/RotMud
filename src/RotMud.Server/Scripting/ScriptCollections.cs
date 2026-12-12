using System.Collections;

namespace RotMud.Server.Scripting;

/// <summary>A mutable list the interpreter can index and iterate.</summary>
public sealed class ScriptList : IReadOnlyList<ScriptValue>
{
    private readonly List<ScriptValue> _items;

    /// <summary>Creates an empty list.</summary>
    public ScriptList() => _items = [];

    /// <summary>Creates a list from a sequence.</summary>
    /// <param name="items">Initial items.</param>
    public ScriptList(IEnumerable<ScriptValue> items) => _items = [.. items];

    /// <inheritdoc/>
    public int Count => _items.Count;

    /// <inheritdoc/>
    public ScriptValue this[int index]
    {
        get => _items[index];
        set => _items[index] = value;
    }

    /// <summary>Appends one value.</summary>
    public void Add(ScriptValue value) => _items.Add(value);

    /// <summary>Removes the first matching value.</summary>
    public bool Remove(ScriptValue value) => _items.Remove(value);

    /// <summary>Whether the list holds a value.</summary>
    public bool Contains(ScriptValue value) => _items.Contains(value);

    /// <summary>Removes every value.</summary>
    public void Clear() => _items.Clear();

    /// <inheritdoc/>
    public IEnumerator<ScriptValue> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>A mutable dictionary the interpreter can index and iterate.</summary>
public sealed class ScriptDictionary
{
    private readonly Dictionary<object, ScriptValue> _items = [];

    /// <summary>Number of entries.</summary>
    public int Count => _items.Count;

    /// <summary>Reads or writes one entry.</summary>
    /// <param name="key">Entry to read or write; boxed, so a struct key allocates once per access.</param>
    public ScriptValue this[ScriptValue key]
    {
        get => _items.TryGetValue(Key(key), out ScriptValue value)
            ? value
            : throw new ScriptRuntimeException("The dictionary has no key " + ScriptRenderer.RenderInline(key) + ".");
        set => _items[Key(key)] = value;
    }

    /// <summary>Adds one entry.</summary>
    public void Add(ScriptValue key, ScriptValue value) => _items.Add(Key(key), value);

    /// <summary>Removes one entry.</summary>
    public bool Remove(ScriptValue key) => _items.Remove(Key(key));

    /// <summary>Whether a key exists.</summary>
    public bool ContainsKey(ScriptValue key) => _items.ContainsKey(Key(key));

    /// <summary>The keys, in insertion order as far as the runtime provides one.</summary>
    public IReadOnlyList<ScriptValue> Keys
    {
        get
        {
            List<ScriptValue> keys = new(_items.Count);

            foreach (object key in _items.Keys)
            {
                keys.Add(ReferenceEquals(key, NullKey.Instance)
                    ? ScriptValue.Null
                    : ScriptValue.FromObject(key));
            }

            return keys;
        }
    }

    /// <summary>The values.</summary>
    public IReadOnlyList<ScriptValue> Values => [.. _items.Values];

    /// <summary>Removes every entry.</summary>
    public void Clear() => _items.Clear();

    /// <summary>Whether a key exists, for the <c>ContainsKey</c> member.</summary>
    public bool TryGetValue(ScriptValue key, out ScriptValue value) =>
        _items.TryGetValue(Key(key), out value);

    private static object Key(ScriptValue key) => key.Box ?? NullKey.Instance;

    private sealed class NullKey
    {
        public static NullKey Instance { get; } = new();
    }
}

/// <summary>A mutable set the interpreter can test and iterate.</summary>
public sealed class ScriptSet : IReadOnlyCollection<ScriptValue>
{
    private readonly HashSet<object> _items = [];

    /// <summary>Number of entries.</summary>
    public int Count => _items.Count;

    /// <summary>Adds one value.</summary>
    public void Add(ScriptValue value) => _items.Add(value.Box ?? NullKey.Instance);

    /// <summary>Removes one value.</summary>
    public bool Remove(ScriptValue value) => _items.Remove(value.Box ?? NullKey.Instance);

    /// <summary>Whether the set holds a value.</summary>
    public bool Contains(ScriptValue value) => _items.Contains(value.Box ?? NullKey.Instance);

    /// <summary>Removes every value.</summary>
    public void Clear() => _items.Clear();

    /// <inheritdoc/>
    public IEnumerator<ScriptValue> GetEnumerator()
    {
        foreach (object item in _items)
        {
            yield return ReferenceEquals(item, NullKey.Instance)
                ? ScriptValue.Null
                : ScriptValue.FromObject(item);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed class NullKey
    {
        public static NullKey Instance { get; } = new();
    }
}
