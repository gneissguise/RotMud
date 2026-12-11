using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RotMud.Core.Domain;

/// <summary>
/// The twelve resolved exits of a live room, stored inline instead of as a separate array
/// allocation.
/// </summary>
/// <remarks>
/// The slots are nullable because an area file may declare no exit in a direction. Indexing is a
/// ref return so the OLC and the world assembler can replace one exit without copying the room.
/// </remarks>
[InlineArray(DoorData.DirectionCount)]
public struct ExitSet : IEquatable<ExitSet>
{
    private Exit? _element0;

    /// <summary>Number of directions, the source's <c>MAX_DIR</c>.</summary>
    public readonly int Length => DoorData.DirectionCount;

    /// <summary>The twelve slots as a mutable span.</summary>
    public Span<Exit?> AsSpan() => MemoryMarshal.CreateSpan(ref _element0, DoorData.DirectionCount);

    /// <summary>Enumerates the slots, for pattern-based loops.</summary>
    public Span<Exit?>.Enumerator GetEnumerator() => AsSpan().GetEnumerator();

    /// <summary>Copies the slots into a new array.</summary>
    /// <param name="value">Set to copy.</param>
    public static implicit operator Exit?[](ExitSet value)
    {
        Exit?[] array = new Exit?[DoorData.DirectionCount];
        value.AsSpan().CopyTo(array);
        return array;
    }

    /// <inheritdoc />
    public bool Equals(ExitSet other) => AsSpan().SequenceEqual(other.AsSpan());

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ExitSet other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        int hash = 17;

        foreach (Exit? exit in AsSpan())
        {
            hash = (hash * 31) + (exit?.GetHashCode() ?? 0);
        }

        return hash;
    }

    /// <summary>Compares two sets slot by slot.</summary>
    public static bool operator ==(ExitSet left, ExitSet right) => left.Equals(right);

    /// <summary>Compares two sets slot by slot.</summary>
    public static bool operator !=(ExitSet left, ExitSet right) => !left.Equals(right);
}
