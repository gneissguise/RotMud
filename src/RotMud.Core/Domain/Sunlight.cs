namespace RotMud.Core.Domain;

/// <summary>
/// The outdoor light phase, from <c>merc.h</c>'s <c>SUN_*</c> constants.
/// </summary>
/// <remarks>
/// Numeric values follow the C source (<c>SUN_DARK</c> 0, <c>SUN_RISE</c> 1,
/// <c>SUN_LIGHT</c> 2, <c>SUN_SET</c> 3) so a later weather phase can copy the
/// value straight out of <c>weather_info.sunlight</c>.
/// </remarks>
public enum Sunlight
{
    /// <summary><c>SUN_DARK</c>: night.</summary>
    Dark = 0,

    /// <summary><c>SUN_RISE</c>: dawn.</summary>
    Dawn = 1,

    /// <summary><c>SUN_LIGHT</c>: daylight.</summary>
    Day = 2,

    /// <summary><c>SUN_SET</c>: dusk.</summary>
    Dusk = 3,
}
