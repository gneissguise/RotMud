namespace RotMud.Core.Domain;

/// <summary>
/// Position values for <c>char_data.position</c>, from <c>merc.h:1402-1410</c>.
/// </summary>
/// <remarks>
/// Kept as constants rather than an enum because the value is stored as a plain
/// <see cref="int"/> in the area files and compared with <c>&lt;</c> and
/// <c>&gt;=</c> throughout the C engine.
/// </remarks>
public static class Positions
{
    /// <summary><c>POS_DEAD</c>: dead.</summary>
    public const int Dead = 0;

    /// <summary><c>POS_MORTAL</c>: mortally wounded.</summary>
    public const int Mortal = 1;

    /// <summary><c>POS_INCAP</c>: incapacitated.</summary>
    public const int Incap = 2;

    /// <summary><c>POS_STUNNED</c>: stunned.</summary>
    public const int Stunned = 3;

    /// <summary><c>POS_SLEEPING</c>: asleep.</summary>
    public const int Sleeping = 4;

    /// <summary><c>POS_RESTING</c>: resting.</summary>
    public const int Resting = 5;

    /// <summary><c>POS_SITTING</c>: sitting.</summary>
    public const int Sitting = 6;

    /// <summary><c>POS_FIGHTING</c>: in combat.</summary>
    public const int Fighting = 7;

    /// <summary><c>POS_STANDING</c>: standing.</summary>
    public const int Standing = 8;
}
