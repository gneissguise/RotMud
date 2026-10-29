// Ported from RoT 1.4 (ROT1_4Src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Flags;

/// <summary>
/// The <c>GATE_*</c> bits of a portal's <c>value[2]</c> (<c>merc.h:1173</c>).
/// </summary>
/// <remarks>
/// The letters are the source's own, starting at <c>A</c>, which is why the shifts start at
/// zero rather than at one.
/// </remarks>
[Flags]
public enum GateFlags : int
{
    /// <summary>No special behaviour.</summary>
    None = 0,

    /// <summary><c>GATE_NORMAL_EXIT</c> (<c>A</c>): an ordinary way out rather than a magical one.</summary>
    NormalExit = 1 << 0,

    /// <summary><c>GATE_NOCURSE</c> (<c>B</c>): works despite a curse or a no-recall room.</summary>
    NoCurse = 1 << 1,

    /// <summary><c>GATE_GOWITH</c> (<c>C</c>): the gate travels with whoever steps through.</summary>
    GoWith = 1 << 2,

    /// <summary><c>GATE_BUGGY</c> (<c>D</c>): one step in twenty goes somewhere else.</summary>
    Buggy = 1 << 3,

    /// <summary><c>GATE_RANDOM</c> (<c>E</c>): the destination is drawn rather than fixed.</summary>
    Random = 1 << 4,
}
