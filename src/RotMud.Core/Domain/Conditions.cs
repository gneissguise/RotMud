// Ported from RoT 1.4 (rot14-src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The <c>COND_*</c> slots of <c>pcdata-&gt;condition</c> from <c>merc.h:1392</c>: the four counters
/// that decide whether a character is drunk, full, thirsty, or hungry.
/// </summary>
/// <remarks>
/// <para>
/// A condition is a counter from 0 to 48 rather than a flag, and it moves on the tick. A
/// character starts full, slaked, and sober, at 48 for the three that fill and 0 for drink,
/// which is what <c>save.c</c> writes into a brand new player.
/// </para>
/// <para>
/// Zero is the interesting value: it is what makes a character hungry or thirsty, halves
/// their regeneration, and prints the warning line exactly once, on the tick it reaches zero.
/// </para>
/// </remarks>
public static class Conditions
{
    /// <summary><c>COND_DRUNK</c>: how much the character has had to drink.</summary>
    public const int Drunk = 0;

    /// <summary><c>COND_FULL</c>: how fed the character is.</summary>
    public const int Full = 1;

    /// <summary><c>COND_THIRST</c>: how slaked the character is.</summary>
    public const int Thirst = 2;

    /// <summary><c>COND_HUNGER</c>: how fed the character is by food rather than drink.</summary>
    public const int Hunger = 3;

    /// <summary><c>MAX_COND</c>: slots in the array.</summary>
    public const int Count = 4;

    /// <summary>Lowest value a condition can hold.</summary>
    public const int Minimum = 0;

    /// <summary><c>URANGE</c> ceiling a condition is clamped to, which is a day's worth.</summary>
    public const int Maximum = 48;

    /// <summary>The value a brand new character starts at for the counters that fill.</summary>
    public const int StartingValue = 48;

    /// <summary>The counters a new character starts with: full, slaked, and sober.</summary>
    /// <returns>An array in <see cref="Conditions"/> order.</returns>
    public static int[] CreateDefault() => [0, StartingValue, StartingValue, StartingValue];
}
