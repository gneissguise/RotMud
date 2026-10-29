// Ported from RoT 1.4 (ROT1_4Src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_time</c> port from <c>act_info.c:2038</c>: the game clock on a twelve-hour face,
/// the day and month, and the server's own uptime.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The second pair of lines is operator flavour in the source, which reads the host clock for
/// it. The port takes both figures from the world instead, so a test can pin them: the boot
/// time the server recorded at startup and the clock it was given.
/// </para>
/// </remarks>
public static class TimeCommand
{
    /// <summary>Runs <c>time</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_time</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        WorldTime time = context.World.Time;
        int day = time.Day + 1;
        int face = time.Hour % 12 == 0 ? 12 : time.Hour % 12;

        SendToCharacter.WriteLine(
            context,
            "It is "
            + VerbText.Number(face)
            + " o'clock "
            + (time.Hour >= 12 ? "pm" : "am")
            + ", Day of "
            + GameCalendar.DayName(time.Day)
            + ", "
            + VerbText.Number(day)
            + GameCalendar.Ordinal(day)
            + " the Month of "
            + GameCalendar.MonthName(time.Month)
            + ".");

        SendToCharacter.WriteLine(
            context,
            "RotMud started up at " + Ctime(context.World.BootTime));

        SendToCharacter.WriteLine(
            context,
            "The system time is " + Ctime(context.World.Clock.GetLocalNow()));
    }

    /// <summary>Formats a moment the way <c>ctime</c> does, without the trailing newline.</summary>
    /// <param name="moment">Moment to format.</param>
    /// <returns>Day, date, time, and year on the invariant culture.</returns>
    private static string Ctime(DateTimeOffset moment) =>
        moment.ToString("ddd MMM dd HH:mm:ss yyyy", CultureInfo.InvariantCulture);
}
