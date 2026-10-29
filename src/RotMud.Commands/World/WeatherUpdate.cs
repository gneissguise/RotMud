// Ported from RoT 1.4 (ROT1_4Src/src/update.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.World;

/// <summary>
/// The whole <c>weather_update</c> from <c>update.c:558</c>: the hour, the calendar, the sun
/// phase, the barometer, and the sky, with the lines each of them says.
/// </summary>
/// <remarks>
/// <para>
/// This is the clock of the game. It runs first in the tick, before <c>char_update</c>, so a
/// sunrise is announced before the characters it wakes are updated.
/// </para>
/// <para>
/// The source builds one buffer with <c>strcat</c> and hands it to every awake player who is
/// outdoors. The port keeps the same lines in the same order and writes them per recipient, at
/// most two of them: the hour line and the sky line. The rain branch is the only one with two
/// tests, and its thresholds cannot both fire in one hour.
/// </para>
/// <para>
/// The pressure walk is the only randomness: one roll for the direction, two for the rising air,
/// and two for the falling air, in the order the C expression reads.
/// </para>
/// </remarks>
public static class WeatherUpdate
{
    /// <summary>Line for hour five, the start of the day.</summary>
    public const string DayBegun = "The day has begun.";

    /// <summary>Line for hour six.</summary>
    public const string SunRises = "The sun rises in the east.";

    /// <summary>Line for hour nineteen.</summary>
    public const string SunSets = "The sun slowly disappears in the west.";

    /// <summary>Line for hour twenty.</summary>
    public const string NightBegins = "The night has begun.";

    /// <summary>Line when a clear sky turns overcast.</summary>
    public const string SkyCloudsOver = "The sky is getting cloudy.";

    /// <summary>Line when the clouds start to rain.</summary>
    public const string RainStarts = "It starts to rain.";

    /// <summary>Line when the clouds break.</summary>
    public const string CloudsClear = "The clouds disappear.";

    /// <summary>Line when the rain turns to a storm.</summary>
    public const string LightningFlashes = "Lightning flashes in the sky.";

    /// <summary>Line when the rain eases.</summary>
    public const string RainStops = "The rain stopped.";

    /// <summary>Line when the storm eases.</summary>
    public const string LightningStops = "The lightning has stopped.";

    /// <summary>Advances the clock and the weather by one game hour.</summary>
    /// <param name="world">World whose clock and weather move.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="random">Gameplay generator, for the pressure walk and the sky rolls.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void Tick(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);

        ReadOnlySpan<char> sun = AdvanceSun(world);
        ReadOnlySpan<char> sky = AdvanceSky(world.Weather, world.Time.Month, random);

        if (sun.IsEmpty && sky.IsEmpty)
        {
            return;
        }

        foreach (Character character in world.Characters)
        {
            if (!CanHear(character))
            {
                continue;
            }

            CommandContext context = new(character, world, sink, random);

            if (!sun.IsEmpty)
            {
                SendToCharacter.WriteLine(context, sun);
            }

            if (!sky.IsEmpty)
            {
                SendToCharacter.WriteLine(context, sky);
            }
        }
    }

    /// <summary>
    /// Advances the clock by an hour and sets the sun phase, the hour switch of
    /// <c>weather_update</c>.
    /// </summary>
    /// <param name="world">World whose clock moves.</param>
    /// <returns>The line the hour says, or an empty span for an ordinary hour.</returns>
    private static ReadOnlySpan<char> AdvanceSun(MudWorld world)
    {
        int hour = world.Time.AdvanceHour();

        switch (hour)
        {
            case 5:
                world.Weather.Sunlight = Sunlight.Day;
                return DayBegun;

            case 6:
                world.Weather.Sunlight = Sunlight.Dawn;
                return SunRises;

            case 19:
                world.Weather.Sunlight = Sunlight.Dusk;
                return SunSets;

            case 20:
                world.Weather.Sunlight = Sunlight.Dark;
                return NightBegins;

            default:
                return default;
        }
    }

    /// <summary>
    /// Walks the barometer and the sky, the pressure and sky halves of <c>weather_update</c>.
    /// </summary>
    /// <param name="weather">Weather to advance.</param>
    /// <param name="month">Current month, which sets the pressure threshold for the day.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <returns>The sky line, or an empty span when the sky did not change.</returns>
    public static ReadOnlySpan<char> AdvanceSky(Weather weather, int month, Random random)
    {
        ArgumentNullException.ThrowIfNull(weather);
        ArgumentNullException.ThrowIfNull(random);

        bool cold = month >= Weather.ColdMonthFirst && month <= Weather.ColdMonthLast;
        int direction = (cold ? weather.Pressure > 985 : weather.Pressure > 1015) ? -2 : 2;

        // diff * dice(1, 4) + dice(2, 6) - dice(2, 6), read left to right.
        int step = direction * Roll.Range(random, 1, 4);
        step += Roll.Range(random, 1, 6) + Roll.Range(random, 1, 6);
        step -= Roll.Range(random, 1, 6) + Roll.Range(random, 1, 6);

        weather.Change = Math.Clamp(weather.Change + step, -Weather.MaxChange, Weather.MaxChange);
        weather.Pressure = Math.Clamp(
            weather.Pressure + weather.Change,
            Weather.MinPressure,
            Weather.MaxPressure);

        switch (weather.Sky)
        {
            case Sky.Cloudless:
                if (weather.Pressure < 990 || (weather.Pressure < 1010 && Roll.Bits(random, 2) == 0))
                {
                    weather.Sky = Sky.Cloudy;
                    return SkyCloudsOver;
                }

                return default;

            case Sky.Cloudy:
                if (weather.Pressure < 970 || (weather.Pressure < 990 && Roll.Bits(random, 2) == 0))
                {
                    weather.Sky = Sky.Raining;
                    return RainStarts;
                }

                if (weather.Pressure > 1030 && Roll.Bits(random, 2) == 0)
                {
                    weather.Sky = Sky.Cloudless;
                    return CloudsClear;
                }

                return default;

            case Sky.Raining:
                if (weather.Pressure < 970 && Roll.Bits(random, 2) == 0)
                {
                    weather.Sky = Sky.Lightning;
                    return LightningFlashes;
                }

                if (weather.Pressure > 1030 || (weather.Pressure > 1010 && Roll.Bits(random, 2) == 0))
                {
                    weather.Sky = Sky.Cloudy;
                    return RainStops;
                }

                return default;

            case Sky.Lightning:
                if (weather.Pressure > 1010 || (weather.Pressure > 990 && Roll.Bits(random, 2) == 0))
                {
                    weather.Sky = Sky.Raining;
                    return LightningStops;
                }

                return default;

            default:
                weather.Sky = Sky.Cloudless;
                return default;
        }
    }

    /// <summary>Whether a character is an awake player standing outdoors.</summary>
    /// <param name="character">Character to test.</param>
    /// <returns><c>true</c> when the weather lines reach them.</returns>
    private static bool CanHear(Character character) =>
        !character.IsNpc
        && character.IsAwake
        && character.InRoom is Room room
        && (room.Flags & RoomFlags.Indoors) == 0;
}
