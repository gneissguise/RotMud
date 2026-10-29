namespace RotMud.Core.Domain;

/// <summary>
/// The <c>dir_name</c> table from <c>const.c</c>, used by movement and by
/// <c>look &lt;direction&gt;</c>.
/// </summary>
/// <remarks>
/// Slots 0 to 5 are the standard exits. Slots 6 to 11 repeat the same words for
/// the evil-aligned underground variants that <c>move_char</c> prefers, which is
/// why the C table lists each name twice.
/// </remarks>
public static class Directions
{
    /// <summary><c>DIR_NORTH</c>.</summary>
    public const int North = 0;

    /// <summary><c>DIR_EAST</c>.</summary>
    public const int East = 1;

    /// <summary><c>DIR_SOUTH</c>.</summary>
    public const int South = 2;

    /// <summary><c>DIR_WEST</c>.</summary>
    public const int West = 3;

    /// <summary><c>DIR_UP</c>.</summary>
    public const int Up = 4;

    /// <summary><c>DIR_DOWN</c>.</summary>
    public const int Down = 5;

    /// <summary>Number of exit slots on a room, matching <c>DoorData.DirectionCount</c>.</summary>
    public const int Count = 12;

    private static readonly string[] Names =
    [
        "north", "east", "south", "west", "up", "down",
        "north", "east", "south", "west", "up", "down",
    ];

    // rev_dir from const.c: the slot that leads back the way you came.
    private static readonly int[] ReverseDirections =
    [
        South, West, North, East, Down, Up,
        South, West, North, East, Down, Up,
    ];

    /// <summary>The slot that faces back through an exit, the <c>rev_dir</c> table.</summary>
    /// <param name="direction">Slot index from 0 to 11.</param>
    /// <returns>The reverse slot, or -1 for an out-of-range slot.</returns>
    public static int Reverse(int direction) =>
        (uint)direction < (uint)ReverseDirections.Length ? ReverseDirections[direction] : -1;

    /// <summary>Direction word for an exit slot.</summary>
    /// <param name="direction">Slot index from 0 to 11.</param>
    /// <returns>The direction word, or an empty string for an out-of-range slot.</returns>
    public static string Name(int direction) =>
        (uint)direction < (uint)Names.Length ? Names[direction] : "";
}
