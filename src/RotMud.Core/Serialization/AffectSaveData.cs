using RotMud.Core.Domain;

namespace RotMud.Core.Serialization;

// Ported from RoT 1.4 (rot14-src/src/save.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

/// <summary>
/// One live <c>affect_data</c> node as it is written to a document, which is the
/// <c>Affc '%s' %3d %3d %3d %3d %3d %10d</c> line of <c>fwrite_char</c>.
/// </summary>
/// <remarks>
/// <para>
/// The seven fields travel in the order the source prints them: the skill name, then
/// <see cref="Where"/>, <see cref="Level"/>, <see cref="Duration"/>, <see cref="Modifier"/>,
/// <see cref="Location"/>, and <see cref="BitVector"/>. The name is resolved back to a slot by
/// <c>skill_lookup</c> on load, so the vector itself is what a document stores.
/// </para>
/// <para>
/// Both chains that carry affects use this record: the affected list of a carried object
/// (<c>fwrite_obj</c>) and the affected list of a character or pet (<c>fwrite_char</c> and
/// <c>fwrite_pet</c>, which write the same block).
/// </para>
/// </remarks>
public sealed record AffectSaveData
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
