// Ported from RoT 1.4 (ROT1_4Src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The room vnums the engine needs by number rather than by name.
/// </summary>
/// <remarks>
/// The numbers are <c>merc.h:1249-1259</c>. Limbo and the corner are in <c>limbo.are</c>, the
/// one area a running world always loads, and the rest are in <c>midgaard.are</c> and the areas
/// beside it, so a reduced world may not hold them all.
/// </remarks>
public static class RoomVnums
{
    /// <summary><c>ROOM_VNUM_LIMBO</c>: where a link-dead player is parked.</summary>
    public const int Limbo = 2;

    /// <summary>
    /// <c>ROOM_VNUM_CORNER</c>: the punishment room, where a mortal may talk to nobody.
    /// </summary>
    public const int Corner = 3;

    /// <summary>
    /// <c>ROOM_VNUM_CHAT</c>: where an immortal lands when the save holds no room the world still
    /// loads. Heimdall's room in <c>midgaard.are</c>; the source names it after its other life as
    /// the immortal chat room, and the landing ladder is the only code that reads it.
    /// </summary>
    public const int Chat = 1200;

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
