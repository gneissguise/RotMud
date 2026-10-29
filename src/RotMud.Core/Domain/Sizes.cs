// Ported from RoT 1.4 (ROT1_4Src/src/merc.h and ROT1_4Src/src/tables.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>The <c>SIZE_*</c> constants from <c>merc.h:946</c>, in <c>size_table</c> order.</summary>
public static class Sizes
{
    /// <summary><c>SIZE_TINY</c>.</summary>
    public const int Tiny = 0;

    /// <summary><c>SIZE_SMALL</c>.</summary>
    public const int Small = 1;

    /// <summary><c>SIZE_MEDIUM</c>. Anything above this eats and drinks more per tick.</summary>
    public const int Medium = 2;

    /// <summary><c>SIZE_LARGE</c>.</summary>
    public const int Large = 3;

    /// <summary><c>SIZE_HUGE</c>.</summary>
    public const int Huge = 4;

    /// <summary><c>SIZE_GIANT</c>.</summary>
    public const int Giant = 5;
}
