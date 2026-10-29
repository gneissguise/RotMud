namespace RotMud.Core.Domain;

/// <summary>
/// The furniture bits in an <c>ITEM_FURNITURE</c> object's <c>value[2]</c>
/// (<c>merc.h:1180-1191</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>. The letters run <c>A</c> to <c>L</c> through
/// <c>flag_convert</c>, so the bit positions here are the C values, not a new encoding.
/// </para>
/// <para>
/// A bit says which verb may use the piece and which preposition the sentence takes:
/// <c>stand at a fountain</c>, <c>sit on a stool</c>, <c>rest in a bed</c>. The
/// <c>at</c>, <c>on</c>, and <c>in</c> families are separate bits rather than a
/// single "usable" bit, which is why one object can accept sitting but not sleeping.
/// </para>
/// </remarks>
public static class FurnitureFlags
{
    /// <summary><c>STAND_AT</c> (<c>A</c>).</summary>
    public const int StandAt = 1 << 0;

    /// <summary><c>STAND_ON</c> (<c>B</c>).</summary>
    public const int StandOn = 1 << 1;

    /// <summary><c>STAND_IN</c> (<c>C</c>).</summary>
    public const int StandIn = 1 << 2;

    /// <summary><c>SIT_AT</c> (<c>D</c>).</summary>
    public const int SitAt = 1 << 3;

    /// <summary><c>SIT_ON</c> (<c>E</c>).</summary>
    public const int SitOn = 1 << 4;

    /// <summary><c>SIT_IN</c> (<c>F</c>).</summary>
    public const int SitIn = 1 << 5;

    /// <summary><c>REST_AT</c> (<c>G</c>).</summary>
    public const int RestAt = 1 << 6;

    /// <summary><c>REST_ON</c> (<c>H</c>).</summary>
    public const int RestOn = 1 << 7;

    /// <summary><c>REST_IN</c> (<c>I</c>).</summary>
    public const int RestIn = 1 << 8;

    /// <summary><c>SLEEP_AT</c> (<c>J</c>).</summary>
    public const int SleepAt = 1 << 9;

    /// <summary><c>SLEEP_ON</c> (<c>K</c>).</summary>
    public const int SleepOn = 1 << 10;

    /// <summary><c>SLEEP_IN</c> (<c>L</c>).</summary>
    public const int SleepIn = 1 << 11;
}
