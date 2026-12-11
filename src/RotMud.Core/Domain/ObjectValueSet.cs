using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RotMud.Core.Domain;

/// <summary>
/// The five <c>obj-&gt;value[]</c> slots of a live object, stored inline instead of as a
/// separate array allocation.
/// </summary>
/// <remarks>
/// <para>
/// The layout is the same five integers the C struct carries. Indexing is a ref return, so a
/// spell or an editor writes through the object without copying it, and <see cref="AsSpan"/>
/// gives the read-only paths a zero-allocation view.
/// </para>
/// <para>
/// The implicit conversion to <c>int[]</c> exists for the save document and the older
/// tests that compare a whole row. It allocates, so it belongs off the pulse path.
/// </para>
/// </remarks>
[InlineArray(ValueCount)]
public struct ObjectValueSet : IEquatable<ObjectValueSet>
{
    /// <summary>Number of value slots, the source's <c>MAX_OBJ_VALUE</c>.</summary>
    public const int ValueCount = 5;

    private int _element0;

    /// <summary>Copies up to <see cref="ValueCount"/> values into a new inline set.</summary>
    /// <param name="source">Prototype values to copy.</param>
    public ObjectValueSet(ReadOnlySpan<int> source)
    {
        this = default;
        source[..Math.Min(source.Length, ValueCount)].CopyTo(AsSpan());
    }

    /// <summary>Number of value slots.</summary>
    public readonly int Length => ValueCount;

    /// <summary>The five slots as a mutable span.</summary>
    public Span<int> AsSpan() => MemoryMarshal.CreateSpan(ref _element0, ValueCount);

    /// <summary>Enumerates the slots, for collection expressions and pattern-based loops.</summary>
    public Span<int>.Enumerator GetEnumerator() => AsSpan().GetEnumerator();

    /// <summary>Copies the slots into a new array.</summary>
    /// <param name="value">Set to copy.</param>
    public static implicit operator int[](ObjectValueSet value)
    {
        int[] array = new int[ValueCount];
        value.AsSpan().CopyTo(array);
        return array;
    }

    /// <inheritdoc />
    public bool Equals(ObjectValueSet other) => AsSpan().SequenceEqual(other.AsSpan());

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ObjectValueSet other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        int hash = 17;

        foreach (int value in AsSpan())
        {
            hash = (hash * 31) + value;
        }

        return hash;
    }

    /// <summary>Compares two sets slot by slot.</summary>
    public static bool operator ==(ObjectValueSet left, ObjectValueSet right) => left.Equals(right);

    /// <summary>Compares two sets slot by slot.</summary>
    public static bool operator !=(ObjectValueSet left, ObjectValueSet right) => !left.Equals(right);
}
