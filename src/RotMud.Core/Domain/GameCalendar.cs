// Ported from RoT 1.4 (rot14-src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The game calendar: the <c>day_name</c> and <c>month_name</c> tables and the ordinal suffix
/// rule that <c>do_time</c> uses.
/// </summary>
/// <remarks>
/// The tables live in the domain rather than beside the command because MobProg expressions and
/// the area editor both read the calendar, and the C source only keeps them in <c>act_info.c</c>
/// by accident.
/// </remarks>
public static class GameCalendar
{
    private static readonly string[] DayNames =
    [
        "the Moon",
        "the Bull",
        "Deception",
        "Thunder",
        "Freedom",
        "the Great Gods",
        "the Sun",
    ];

    private static readonly string[] MonthNames =
    [
        "Winter",
        "the Winter Wolf",
        "the Frost Giant",
        "the Old Forces",
        "the Grand Struggle",
        "the Spring",
        "Nature",
        "Futility",
        "the Dragon",
        "the Sun",
        "the Heat",
        "the Battle",
        "the Dark Shades",
        "the Shadows",
        "the Long Shadows",
        "the Ancient Darkness",
        "the Great Evil",
    ];

    /// <summary>Day names, indexed by <c>day % 7</c>.</summary>
    public static ReadOnlySpan<string> Days => DayNames;

    /// <summary>Month names, indexed by month.</summary>
    public static ReadOnlySpan<string> Months => MonthNames;

    /// <summary>
    /// The ordinal suffix for a day number, the <c>suf</c> ladder in <c>do_time</c>.
    /// </summary>
    /// <param name="day">Day number as printed, that is <c>time_info.day + 1</c>.</param>
    /// <returns><c>st</c>, <c>nd</c>, <c>rd</c>, or <c>th</c>.</returns>
    public static string Ordinal(int day)
    {
        if (day is > 4 and < 20)
        {
            return "th";
        }

        return (day % 10) switch
        {
            1 => "st",
            2 => "nd",
            3 => "rd",
            _ => "th",
        };
    }

    /// <summary>The day name for a zero-based day of the month.</summary>
    /// <param name="day">Day of the month, 0 to 34.</param>
    /// <returns>The name, which cycles every seven days.</returns>
    public static string DayName(int day) => DayNames[(day + 1) % DayNames.Length];

    /// <summary>The month name for a zero-based month.</summary>
    /// <param name="month">Month of the year, 0 to 16.</param>
    /// <returns>The name, or an empty string for a month outside the table.</returns>
    public static string MonthName(int month) =>
        (uint)month < (uint)MonthNames.Length ? MonthNames[month] : "";
}
