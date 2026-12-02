// Ported from RoT 1.4 (rot14-src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>The sky state, from <c>merc.h</c>'s <c>SKY_*</c> constants.</summary>
/// <remarks>
/// Numeric values follow the C source so an area script or a saved world can round-trip them.
/// </remarks>
public enum Sky
{
    /// <summary><c>SKY_CLOUDLESS</c>.</summary>
    Cloudless = 0,

    /// <summary><c>SKY_CLOUDY</c>.</summary>
    Cloudy = 1,

    /// <summary><c>SKY_RAINING</c>.</summary>
    Raining = 2,

    /// <summary><c>SKY_LIGHTNING</c>.</summary>
    Lightning = 3,
}

/// <summary>
/// The weather state, the <c>weather_data</c> struct from <c>merc.h</c>.
/// </summary>
/// <remarks>
/// <para>
/// Pressure walks a random step each game hour and the sky follows it, which is the whole model:
/// there is no season table, only a lower pressure threshold in the back half of the year.
/// </para>
/// <para>
/// The sun phase lives here because the source keeps it in the same struct. It is read by
/// <c>room_is_dark</c>, so this is what makes an outdoor room dark at dusk.
/// </para>
/// </remarks>
public sealed class Weather
{
    /// <summary>Lowest pressure the model allows, <c>UMAX(mmhg, 960)</c>.</summary>
    public const int MinPressure = 960;

    /// <summary>Highest pressure the model allows, <c>UMIN(mmhg, 1040)</c>.</summary>
    public const int MaxPressure = 1040;

    /// <summary>Largest hourly pressure change the model keeps, <c>UMIN(UMAX(change, -12), 12)</c>.</summary>
    public const int MaxChange = 12;

    /// <summary>
    /// Pressure the port starts at, in the source's boot-time band. It gives a cloudy sky and
    /// leaves room to drift either way.
    /// </summary>
    public const int StartingPressure = 1010;

    /// <summary>Month where the air starts to cool, the low band of the pressure step.</summary>
    public const int ColdMonthFirst = 9;

    /// <summary>Last cold month.</summary>
    public const int ColdMonthLast = 16;

    /// <summary>Barometric pressure in millimetres of mercury.</summary>
    public int Pressure { get; set; } = StartingPressure;

    /// <summary>Last hourly pressure change, which <c>weather</c> reads for the wind.</summary>
    public int Change { get; set; }

    /// <summary>Current sky.</summary>
    public Sky Sky { get; set; } = SkyAt(StartingPressure);

    /// <summary>Sun phase, from <see cref="Sunlight"/>.</summary>
    public Sunlight Sunlight { get; set; } = SunlightAt(WorldTime.StartingHour);

    /// <summary>
    /// The sun phase an hour implies, the boot-time ladder in <c>db.c</c>.
    /// </summary>
    /// <param name="hour">Hour of the day, 0 to 23.</param>
    /// <returns>The phase.</returns>
    /// <remarks>
    /// This is the ladder the source runs once at boot. During play the hour switch in
    /// <c>weather_update</c> sets the phase instead, and the two disagree about hour five: the
    /// ladder calls it dawn, the update calls it daylight once the day has begun.
    /// </remarks>
    public static Sunlight SunlightAt(int hour) => hour switch
    {
        < 5 => Sunlight.Dark,
        < 6 => Sunlight.Dawn,
        < 19 => Sunlight.Day,
        < 20 => Sunlight.Dusk,
        _ => Sunlight.Dark,
    };

    /// <summary>The sky a pressure implies, the boot-time ladder in <c>db.c</c>.</summary>
    /// <param name="pressure">Barometric pressure.</param>
    /// <returns>The sky.</returns>
    public static Sky SkyAt(int pressure) => pressure switch
    {
        <= 980 => Sky.Lightning,
        <= 1000 => Sky.Raining,
        <= 1020 => Sky.Cloudy,
        _ => Sky.Cloudless,
    };
}
