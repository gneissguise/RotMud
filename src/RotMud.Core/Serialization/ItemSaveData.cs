namespace RotMud.Core.Serialization;

/// <summary>
/// One carried object inside a <see cref="CharacterSaveData"/> document.
/// </summary>
/// <remarks>
/// <para>
/// The port has no ROT player-file equivalent to copy verbatim, because ROT writes
/// <c>#O</c> records with short descriptions and affect blocks. This keeps only what the
/// engine can rebuild exactly: the prototype to look up, the per-instance numbers that can
/// differ from it, and the contents of a container.
/// </para>
/// <para>
/// The vnum is the whole identity. A vnum the world no longer loads is dropped on load
/// rather than guessed at, because a renamed object would otherwise come back as the wrong
/// thing.
/// </para>
/// </remarks>
public sealed record ItemSaveData
{
    /// <summary>Prototype vnum to instantiate.</summary>
    public int Vnum { get; init; }

    /// <summary>Per-instance level, matching <c>obj-&gt;level</c>.</summary>
    public int Level { get; init; }

    /// <summary>
    /// Equipment slot from <c>WearSlots</c>, or <c>WearSlots.None</c> when the object is
    /// carried rather than worn.
    /// </summary>
    public int WearLoc { get; init; } = Domain.WearSlots.None;

    /// <summary>Decay or forced-object timer.</summary>
    public int Timer { get; init; }

    /// <summary>Whether the object has been enchanted.</summary>
    public bool Enchanted { get; init; }

    /// <summary>Per-instance value slots, which containers and drinks change.</summary>
    public int[] Value { get; init; } = [];

    /// <summary>Objects inside this one, empty for anything that is not a container.</summary>
    public List<ItemSaveData> Contents { get; init; } = [];
}
