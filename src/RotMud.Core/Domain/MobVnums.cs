// Ported from RoT 1.4 (ROT1_4Src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The mobile vnums the engine needs by number rather than by name: the two creatures a
/// spell or a shop creates, and the fallback a corrupt pet record loads.
/// </summary>
/// <remarks>
/// <c>merc.h:612</c> and <c>merc.h:619</c>. The prototypes live in the shipped areas, so a
/// test world registers the ones it needs.
/// </remarks>
public static class MobVnums
{
    /// <summary><c>MOB_VNUM_FIDO</c>: the corpse-eating dog, and the stand-in a bad record loads.</summary>
    public const int Fido = 3090;

    /// <summary><c>MOB_VNUM_DEMON</c>: the creature <c>conjure</c> calls up from a demon stone.</summary>
    public const int Demon = 3181;
}
