// Ported from RoT 1.4 (ROT1_4Src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The game clock, the <c>time_info_data</c> struct from <c>merc.h</c>.
/// </summary>
/// <remarks>
/// <para>
/// One tick of the pulse loop is one game hour, so a day is twenty-four ticks, a month is
/// thirty-five days, and a year is seventeen months. That is 14280 ticks, or a little under four
/// real hours, which is the pace the source was tuned for.
/// </para>
/// <para>
/// The source seeds the clock from the host's wall time at boot. The port starts at six in the
/// morning on the first day of the first year instead, so the world opens in daylight and never
/// depends on when the operator happened to restart it.
/// </para>
/// </remarks>
public sealed class WorldTime
{
    /// <summary>Hours in a game day.</summary>
    public const int HoursPerDay = 24;

    /// <summary>Days in a game month.</summary>
    public const int DaysPerMonth = 35;

    /// <summary>Months in a game year.</summary>
    public const int MonthsPerYear = 17;

    /// <summary>Hour the port starts at, which is daylight on the boot-time sun ladder.</summary>
    public const int StartingHour = 6;

    /// <summary>Hour of the day, 0 to 23.</summary>
    public int Hour { get; set; } = StartingHour;

    /// <summary>Day of the month, 0 to 34.</summary>
    public int Day { get; set; }

    /// <summary>Month of the year, 0 to 16.</summary>
    public int Month { get; set; }

    /// <summary>Years since the clock started.</summary>
    public int Year { get; set; }

    /// <summary>
    /// Advances one hour and rolls the calendar over, the <c>++time_info.hour</c> block of
    /// <c>weather_update</c>.
    /// </summary>
    /// <returns>The new hour, 0 to 23, which the caller switches on for the sun phase.</returns>
    public int AdvanceHour()
    {
        Hour++;

        if (Hour >= HoursPerDay)
        {
            Hour = 0;
            Day++;
        }

        if (Day >= DaysPerMonth)
        {
            Day = 0;
            Month++;
        }

        if (Month >= MonthsPerYear)
        {
            Month = 0;
            Year++;
        }

        return Hour;
    }
}
