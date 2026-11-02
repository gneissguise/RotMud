using RotMud.Core.Domain;

namespace RotMud.Core.Serialization;

/// <summary>
/// One carried object inside a <see cref="CharacterSaveData"/> document.
/// </summary>
/// <remarks>
/// <para>
/// The port has no ROT player-file equivalent to copy verbatim, because ROT writes
/// <c>#O</c> records with short descriptions and affect blocks. The keys here are named after
/// what <c>fwrite_obj</c> writes where the two agree, so a person who knows the C file can read
/// this document.
/// </para>
/// <para>
/// The vnum is the whole identity. A vnum the world no longer loads is dropped on load rather
/// than guessed at, because a renamed object would otherwise come back as the wrong thing.
/// </para>
/// <para>
/// Everything except the vnum is optional, and null means "take the prototype's value". That is
/// what a document written before the key existed reads as, and it is also the only safe default
/// for a field a builder can edit: a restring may legitimately set a description to an empty
/// string, so the fallback cannot be inferred from the value and has to be spelled out by the
/// absence of the key.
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
    public int WearLoc { get; init; } = WearSlots.None;

    /// <summary>Decay or forced-object timer.</summary>
    public int Timer { get; init; }

    /// <summary>Whether the object has been enchanted.</summary>
    public bool Enchanted { get; init; }

    /// <summary>Per-instance value slots, which containers and drinks change.</summary>
    public int[] Value { get; init; } = [];

    /// <summary>Per-instance keywords, or null to take the prototype's.</summary>
    /// <remarks>
    /// The <c>Name</c> key of <c>fwrite_obj</c>. A restring does not touch it, but
    /// <c>set obj name</c> writes it, so an untouched object and an edited one both have to
    /// travel.
    /// </remarks>
    public string? Keywords { get; init; }

    /// <summary>Per-instance short description, or null to take the prototype's.</summary>
    /// <remarks>
    /// The <c>ShD</c> key, and the one <c>restring</c> rewrites. Without it a restringed piece
    /// comes back under its old name.
    /// </remarks>
    public string? ShortDescription { get; init; }

    /// <summary>Per-instance long description, or null to take the prototype's.</summary>
    public string? Description { get; init; }

    /// <summary>Extra descriptions on the instance, or null when it carries none of its own.</summary>
    /// <remarks>
    /// The <c>Ed</c> key. <c>sign</c> writes these, and so does a cloned object.
    /// </remarks>
    public List<ItemExtraDescriptionSaveData>? ExtraDescriptions { get; init; }

    /// <summary>Affects applied to the instance, or null when it carries none.</summary>
    /// <remarks>
    /// The <c>Aff</c> key. This is where an enchant lives, and where acid's <c>APPLY_AC</c>
    /// etch deepens. The prototype's own affects are re-applied by <c>equip_char</c> rather than
    /// stored, so only the instance list travels.
    /// </remarks>
    public List<ItemAffectSaveData>? Affects { get; init; }

    /// <summary>Per-instance extra flags, or null to take the prototype's.</summary>
    public ulong? ExtraFlags { get; init; }

    /// <summary>Per-instance wear flags, or null to take the prototype's.</summary>
    /// <remarks>
    /// <c>flag obj wear</c> edits this per instance, and the readers that ask about taking and
    /// wielding ask the instance.
    /// </remarks>
    public ulong? WearFlags { get; init; }

    /// <summary>Per-instance clan, or null to take the prototype's.</summary>
    public int? Clan { get; init; }

    /// <summary>Per-instance class, or null to take the prototype's.</summary>
    public int? Class { get; init; }

    /// <summary>Per-instance cost, or null to take the prototype's.</summary>
    public int? Cost { get; init; }

    /// <summary>Per-instance weight, or null to take the prototype's.</summary>
    public int? Weight { get; init; }

    /// <summary>Objects inside this one, empty for anything that is not a container.</summary>
    public List<ItemSaveData> Contents { get; init; } = [];
}

/// <summary>One extra description on a carried object, the <c>extra_descr</c> chain.</summary>
public sealed record ItemExtraDescriptionSaveData
{
    /// <summary>Space-delimited keywords, matched with <c>is_name</c> semantics.</summary>
    public string Keywords { get; init; } = "";

    /// <summary>Text shown by <c>look</c> or <c>examine</c>.</summary>
    public string Description { get; init; } = "";
}

/// <summary>One affect on a carried object, the <c>affected</c> chain.</summary>
public sealed record ItemAffectSaveData
{
    /// <summary>Vector the affect targets, the <c>where</c> field.</summary>
    public AffectWhere Where { get; init; }

    /// <summary>Skill slot that created it, the <c>type</c> field.</summary>
    public int Type { get; init; }

    /// <summary>Level at which it was applied.</summary>
    public int Level { get; init; }

    /// <summary>Remaining ticks, or a negative value for a permanent affect.</summary>
    public int Duration { get; init; }

    /// <summary><c>APPLY_*</c> location.</summary>
    public int Location { get; init; }

    /// <summary>Amount applied at <see cref="Location"/>.</summary>
    public int Modifier { get; init; }

    /// <summary>Flag bits applied to the vector <see cref="Where"/> names.</summary>
    public ulong BitVector { get; init; }
}
