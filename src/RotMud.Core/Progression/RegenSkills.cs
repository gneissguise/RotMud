// Ported from RoT 1.4 (rot14-src/src/const.c and rot14-src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

namespace RotMud.Core.Progression;

/// <summary>
/// The <c>gsn_*</c> slots the regeneration code reaches for by name, resolved once at startup
/// instead of on every tick.
/// </summary>
/// <remarks>
/// Both skills are rolled as a percentage chance to add a slice of free regeneration, so a name
/// the table does not carry resolves to -1, which no roll can beat.
/// </remarks>
public static class RegenSkills
{
    /// <summary><c>gsn_fast_healing</c>, the hit point boost.</summary>
    public static readonly int FastHealing = SkillTable.Lookup("fast healing");

    /// <summary><c>gsn_meditation</c>, the mana boost.</summary>
    public static readonly int Meditation = SkillTable.Lookup("meditation");
}
