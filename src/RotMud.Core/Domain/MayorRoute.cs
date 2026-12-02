// Ported from RoT 1.4 (rot14-src/src/special.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The mayor's walking state: the route, the position on it, and whether he is still walking.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The C keeps all three in <c>static</c> variables inside <c>spec_mayor</c>, so one mayor
/// walks one route and a second mayor would advance the same counter. This type holds exactly
/// that state; the world owns the single instance, which is the port's stand-in for the
/// process-wide statics.
/// </para>
/// </remarks>
public sealed class MayorRoute
{
    /// <summary>
    /// The morning walk, <c>open_path</c>: wake, greet, cross the city, open the gate, sleep.
    /// </summary>
    /// <remarks>
    /// The digits are door directions, the letters are speech lines the procedure owns, and
    /// <c>O</c> and <c>C</c> open and close the gate. The trailing full stop ends the walk.
    /// </remarks>
    public const string OpenRoute = "W3a3003b33000c111d0d111Oe333333Oe22c222112212111a1S.";

    /// <summary>The evening walk, <c>close_path</c>: the same route with the gate closing.</summary>
    public const string CloseRoute = "W3a3003b33000c111d0d111CE333333CE22c222112212111a1S.";

    /// <summary>Hour the morning walk starts, the source's <c>time_info.hour == 6</c>.</summary>
    public const int OpenHour = 6;

    /// <summary>Hour the evening walk starts, the source's <c>time_info.hour == 20</c>.</summary>
    public const int CloseHour = 20;

    /// <summary>The route being walked, one character per pulse.</summary>
    public string Path { get; set; } = "";

    /// <summary>How far along <see cref="Path"/> the mayor has got.</summary>
    public int Position { get; set; }

    /// <summary>Whether a walk is in progress, the source's <c>move</c> flag.</summary>
    public bool Moving { get; set; }
}
