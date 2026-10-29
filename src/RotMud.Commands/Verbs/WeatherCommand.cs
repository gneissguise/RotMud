// Ported from RoT 1.4 (ROT1_4Src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_weather</c> port from <c>act_info.c:2065</c>: the sky and the wind, for anyone
/// standing outdoors.
/// </summary>
/// <remarks>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// The wind direction is the sign of the last pressure change rather than a wind model, which is
/// all the source has.
/// </remarks>
public static class WeatherCommand
{
    /// <summary>Refusal for a character under a roof.</summary>
    public const string Indoors = "You can't see the weather indoors.";

    /// <summary>The warm breeze line, for a rising or steady barometer.</summary>
    public const string WarmBreeze = "a warm southerly breeze blows";

    /// <summary>The cold gust line, for a falling barometer.</summary>
    public const string ColdGust = "a cold northern gust blows";

    private static readonly string[] SkyLook =
    [
        "cloudless",
        "cloudy",
        "rainy",
        "lit by flashes of lightning",
    ];

    /// <summary>Runs <c>weather</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_weather</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (character.InRoom is not Room room || (room.Flags & RoomFlags.Indoors) != 0)
        {
            SendToCharacter.WriteLine(context, Indoors);
            return;
        }

        Weather weather = context.World.Weather;
        int index = (int)weather.Sky;

        SendToCharacter.WriteLine(
            context,
            "The sky is "
            + ((uint)index < (uint)SkyLook.Length ? SkyLook[index] : SkyLook[0])
            + " and "
            + (weather.Change >= 0 ? WarmBreeze : ColdGust)
            + ".");
    }
}
