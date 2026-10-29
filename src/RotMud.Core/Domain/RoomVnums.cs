// Ported from RoT 1.4 (ROT1_4Src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The room vnums the engine needs by number rather than by name.
/// </summary>
/// <remarks>
/// Both are in <c>limbo.are</c>, the one area a running world always loads, so the
/// code that reads them can assume they exist.
/// </remarks>
public static class RoomVnums
{
    /// <summary><c>ROOM_VNUM_LIMBO</c>: where a link-dead player is parked.</summary>
    public const int Limbo = 2;

    /// <summary>
    /// <c>ROOM_VNUM_CORNER</c>: the punishment room, where a mortal may talk to nobody.
    /// </summary>
    public const int Corner = 3;

    /// <summary><c>ROOM_VNUM_TEMPLE</c>: where a good or neutral caster recalls to.</summary>
    public const int Temple = 3001;

    /// <summary><c>ROOM_VNUM_TEMPLEB</c>: the evil temple, for a caster whose alignment is below zero.</summary>
    public const int TempleEvil = 3365;

    /// <summary>
    /// <c>ROOM_VNUM_ALTAR</c>: the neutral altar. A clan whose hall is this room has no hall to
    /// recall to, which is what the recall and flee checks test for.
    /// </summary>
    public const int Altar = 3054;

    /// <summary><c>ROOM_VNUM_PIT</c>: the donation pit's room.</summary>
    public const int Pit = 3367;
}
