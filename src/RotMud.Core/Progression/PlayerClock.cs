using RotMud.Core.Domain;

namespace RotMud.Core.Progression;

/// <summary>
/// Time played, the <c>played</c>, <c>logon</c>, and <c>last_level</c> arithmetic from
/// <c>ROT1_4Src/src/merc.h:2170</c>, <c>handler.c:790</c>, and <c>update.c:80</c>.
/// </summary>
/// <remarks>
/// <para>
/// The source keeps three numbers. <c>played</c> is the banked total of whole seconds,
/// raised only when the character file is written. <c>logon</c> is the wall clock at the
/// start of the current session. <c>last_level</c> is the number of played hours at the
/// most recent level change. Elapsed time is therefore
/// <c>played + (current_time - logon)</c>, which every reader recomputes rather than
/// storing, so a save during a session never has to touch the in-memory totals.
/// </para>
/// <para>
/// The clock is a parameter, never a static: the server injects
/// <see cref="MudWorld.Clock"/> and the tests inject a fixed one. A caller with no clock
/// passes 0 and gets the banked total with no session on top, which is what a character
/// who has never logged in has.
/// </para>
/// </remarks>
public static class PlayerClock
{
    /// <summary>Age in years every character starts at, the <c>17</c> in <c>GET_AGE</c>.</summary>
    public const int StartAge = 17;

    /// <summary>Seconds of play per year of age, the <c>72000</c> divisor in <c>GET_AGE</c>.</summary>
    public const long SecondsPerYear = 72000;

    /// <summary>Seconds in an hour, the <c>3600</c> divisor for played hours.</summary>
    public const long SecondsPerHour = 3600;

    /// <summary>Total seconds played, banked plus this session.</summary>
    /// <param name="character">Character to measure.</param>
    /// <param name="nowSeconds">Unix epoch seconds, or 0 for no clock.</param>
    /// <returns>The <c>played + current_time - logon</c> sum.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// A session can only add time, so the running total is clamped at zero. The source
    /// needs no clamp because a character struct is allocated at connect and its
    /// <c>logon</c> is never earlier than the clock; the port stamps
    /// <see cref="Character.Logon"/> at login, and a clock that moves backwards between
    /// those two points would otherwise make a character younger than the day they were made.
    /// </remarks>
    public static long ElapsedSeconds(Character character, long nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (nowSeconds <= 0 || character.Logon <= 0)
        {
            return character.Played;
        }

        return character.Played + Math.Max(0, nowSeconds - character.Logon);
    }

    /// <summary>Whole hours played, the <c>/3600</c> every played-hours reader uses.</summary>
    /// <param name="character">Character to measure.</param>
    /// <param name="nowSeconds">Unix epoch seconds, or 0 for no clock.</param>
    /// <returns>Elapsed seconds divided by <see cref="SecondsPerHour"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static long HoursPlayed(Character character, long nowSeconds) =>
        ElapsedSeconds(character, nowSeconds) / SecondsPerHour;

    /// <summary>Age in years, the <c>get_age</c> port.</summary>
    /// <param name="character">Character to measure.</param>
    /// <param name="nowSeconds">Unix epoch seconds, or 0 for no clock.</param>
    /// <returns><c>17 + (played + current_time - logon) / 72000</c>, truncated.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// Twenty hours of play is one year of age. Nothing else in the source ages a
    /// character, and <c>APPLY_AGE</c> is a bare <c>break</c> in <c>affect_modify</c>
    /// (<c>handler.c:1048</c>), so an affect with that location changes no number at all.
    /// </remarks>
    public static int Age(Character character, long nowSeconds) =>
        (int)(StartAge + (ElapsedSeconds(character, nowSeconds) / SecondsPerYear));

    /// <summary>Stamps the start of a session, the <c>ch-&gt;logon = current_time</c> line.</summary>
    /// <param name="character">Character entering the world.</param>
    /// <param name="nowSeconds">Unix epoch seconds from the injected clock.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// <c>clear_char</c> stamps this when the character struct is allocated
    /// (<c>db.c:2530</c>) and <c>create_char</c> when it is reused (<c>recycle.c:419</c>),
    /// which for a player is the session they connect on. The port stamps it at the point
    /// the document is attached, which is the same moment with less bookkeeping.
    /// </remarks>
    public static void StampSession(Character character, long nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(character);

        character.Logon = nowSeconds;
    }

    /// <summary>Stamps the last level change, the <c>advance_level</c> line.</summary>
    /// <param name="character">Character whose level just changed.</param>
    /// <param name="nowSeconds">Unix epoch seconds, or 0 for no clock.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// <para>
    /// <c>update.c:80</c> and <c>update.c:154</c> both write
    /// <c>last_level = (played + (current_time - logon)) / 3600</c>, so the stamp is the
    /// played hours including the session so far, not the banked total.
    /// </para>
    /// <para>
    /// <c>reset_char</c> writes it a second way, as bare <c>played / 3600</c>
    /// (<c>handler.c:631</c>). That branch is unreachable here: it runs only when
    /// <c>perm_hit</c>, <c>perm_mana</c>, or <c>perm_move</c> is zero, and the port keeps no
    /// permanent pools, because the maximum vitals are already recomputed at load.
    /// </para>
    /// </remarks>
    public static void StampLastLevel(Character character, long nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(character);

        character.LastLevel = HoursPlayed(character, nowSeconds);
    }
}
