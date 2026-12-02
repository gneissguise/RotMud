// Ported from RoT 1.4 (rot14-src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// A live <c>affect_data</c> node: one spell or equipment effect currently applied to a
/// character.
/// </summary>
/// <remarks>
/// <para>
/// The prototype record <see cref="AffectData"/> is what an area file declares. This class is
/// the runtime copy, which carries a duration that ticks down, so it is mutable and lives on
/// a list rather than in a value type.
/// </para>
/// <para>
/// <see cref="Duration"/> keeps the C conventions: a positive value counts down on the tick,
/// a negative value never expires, and zero is what triggers the wear-off message and the
/// removal.
/// </para>
/// </remarks>
public sealed class Affect
{
    /// <summary>Vector the affect targets, the <c>where</c> field.</summary>
    public required AffectWhere Where { get; init; }

    /// <summary>Skill slot that created it, the <c>type</c> field.</summary>
    public required int Type { get; init; }

    /// <summary>Level at which it was applied, which a saving throw reads.</summary>
    public int Level { get; set; }

    /// <summary>Remaining ticks, or a negative value for a permanent affect.</summary>
    public int Duration { get; set; }

    /// <summary><c>APPLY_*</c> location, or <see cref="ApplyLocations.None"/>.</summary>
    public int Location { get; init; }

    /// <summary>Amount applied at <see cref="Location"/>.</summary>
    public int Modifier { get; set; }

    /// <summary>
    /// Flag bits applied to the vector <see cref="Where"/> names, which is what makes
    /// <c>AFF_SANCTUARY</c>-style effects visible to the rest of the engine.
    /// </summary>
    public ulong BitVector { get; init; }

    /// <summary>Copies this affect so a caster can hand the same definition to several targets.</summary>
    /// <returns>A new affect with the same values.</returns>
    public Affect Clone() => new()
    {
        Where = Where,
        Type = Type,
        Level = Level,
        Duration = Duration,
        Location = Location,
        Modifier = Modifier,
        BitVector = BitVector,
    };
}
