namespace RotMud.Core.Domain;

/// <summary>
/// Sector types for <c>room_index_data.sector_type</c>, from
/// <c>merc.h:1337-1347</c>, and the movement costs of <c>const.c</c>.
/// </summary>
/// <remarks>
/// Kept as constants rather than an enum because the value is stored as a plain
/// <see cref="int"/> in the area files and clamped with <c>UMIN</c> throughout
/// the C engine.
/// </remarks>
public static class Sectors
{
    /// <summary><c>SECT_INSIDE</c>: indoors.</summary>
    public const int Inside = 0;

    /// <summary><c>SECT_CITY</c>: paved streets.</summary>
    public const int City = 1;

    /// <summary><c>SECT_FIELD</c>: open ground.</summary>
    public const int Field = 2;

    /// <summary><c>SECT_FOREST</c>: woodland.</summary>
    public const int Forest = 3;

    /// <summary><c>SECT_HILLS</c>: hills.</summary>
    public const int Hills = 4;

    /// <summary><c>SECT_MOUNTAIN</c>: mountains.</summary>
    public const int Mountain = 5;

    /// <summary><c>SECT_WATER_SWIM</c>: swimmable water.</summary>
    public const int WaterSwim = 6;

    /// <summary><c>SECT_WATER_NOSWIM</c>: water that needs a boat.</summary>
    public const int WaterNoSwim = 7;

    /// <summary><c>SECT_UNUSED</c>: unused slot kept for value parity.</summary>
    public const int Unused = 8;

    /// <summary><c>SECT_AIR</c>: open sky, which needs flight.</summary>
    public const int Air = 9;

    /// <summary><c>SECT_DESERT</c>: desert.</summary>
    public const int Desert = 10;

    /// <summary><c>SECT_MAX</c>: number of sector types.</summary>
    public const int Max = 11;

    private static readonly int[] MovementLosses = [1, 2, 2, 3, 4, 6, 4, 1, 6, 10, 6];

    /// <summary>
    /// Movement points charged for one side of a room with this sector, from
    /// <c>movement_loss[]</c> in <c>const.c</c>. Out-of-range values clamp the
    /// way <c>UMIN(SECT_MAX - 1, sector_type)</c> does.
    /// </summary>
    /// <param name="sectorType">Sector type from a room prototype.</param>
    /// <returns>Movement cost for entering or leaving that sector.</returns>
    public static int MovementLoss(int sectorType) =>
        MovementLosses[Math.Clamp(sectorType, 0, Max - 1)];
}
