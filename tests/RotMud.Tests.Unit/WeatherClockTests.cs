using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Commands.World;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The world clock and the weather: the hour and calendar rollover, the four sun phases, the sky
/// transitions that follow the barometer, the two commands that report them, and the shop hours
/// the clock now enforces.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class WeatherClockTests
{
    [Fact]
    public void Tick_AdvanceTheHourByOne()
    {
        (MudWorld world, _) = Setup();

        Tick(world);

        Assert.Equal(WorldTime.StartingHour + 1, world.Time.Hour);
    }

    [Fact]
    public void Tick_StartsTheWorldAtSixInTheMorningInDaylight()
    {
        (MudWorld world, _) = Setup();

        Assert.Equal(6, world.Time.Hour);
        Assert.Equal(Sunlight.Day, world.Sunlight);
        Assert.Equal(Sky.Cloudy, world.Weather.Sky);
    }

    [Fact]
    public void Tick_RollsTheDayAndTheHourAtMidnight()
    {
        (MudWorld world, _) = Setup();
        world.Time.Hour = 23;
        world.Time.Day = 4;

        Tick(world);

        Assert.Equal(0, world.Time.Hour);
        Assert.Equal(5, world.Time.Day);
    }

    [Fact]
    public void Tick_RollsTheMonthAfterThirtyFiveDays()
    {
        (MudWorld world, _) = Setup();
        world.Time.Hour = 23;
        world.Time.Day = 34;
        world.Time.Month = 2;

        Tick(world);

        Assert.Equal(0, world.Time.Day);
        Assert.Equal(3, world.Time.Month);
    }

    [Fact]
    public void Tick_RollsTheYearAfterSeventeenMonths()
    {
        (MudWorld world, _) = Setup();
        world.Time.Hour = 23;
        world.Time.Day = 34;
        world.Time.Month = 16;

        Tick(world);

        Assert.Equal(0, world.Time.Month);
        Assert.Equal(1, world.Time.Year);
    }

    [Fact]
    public void Tick_AnnouncesTheDayAtFiveAndTurnsTheSunOn()
    {
        (MudWorld world, Character ch) = Setup();
        world.Time.Hour = 4;
        world.Weather.Sunlight = Sunlight.Dark;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sunlight.Day, world.Sunlight);
        Assert.Contains(WeatherUpdate.DayBegun, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_AnnouncesSunriseAtSix()
    {
        (MudWorld world, Character ch) = Setup();
        world.Time.Hour = 5;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sunlight.Dawn, world.Sunlight);
        Assert.Contains(WeatherUpdate.SunRises, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_AnnouncesSunsetAtNineteen()
    {
        (MudWorld world, Character ch) = Setup();
        world.Time.Hour = 18;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sunlight.Dusk, world.Sunlight);
        Assert.Contains(WeatherUpdate.SunSets, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_AnnouncesNightAtTwenty()
    {
        (MudWorld world, Character ch) = Setup();
        world.Time.Hour = 19;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sunlight.Dark, world.Sunlight);
        Assert.Contains(WeatherUpdate.NightBegins, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_SaysNothingOnAnOrdinaryHour()
    {
        (MudWorld world, Character ch) = Setup();
        world.Weather.Pressure = 1010;

        RecordingSink sink = Tick(world);

        Assert.Equal("", sink.TextFor(ch));
    }

    [Theory]
    [InlineData(0, Sunlight.Dark)]
    [InlineData(4, Sunlight.Dark)]
    [InlineData(5, Sunlight.Dawn)]
    [InlineData(6, Sunlight.Day)]
    [InlineData(18, Sunlight.Day)]
    [InlineData(19, Sunlight.Dusk)]
    [InlineData(20, Sunlight.Dark)]
    [InlineData(23, Sunlight.Dark)]
    public void SunlightAt_FollowsTheBootLadder(int hour, Sunlight expected) =>
        Assert.Equal(expected, Weather.SunlightAt(hour));

    [Theory]
    [InlineData(960, Sky.Lightning)]
    [InlineData(980, Sky.Lightning)]
    [InlineData(990, Sky.Raining)]
    [InlineData(1000, Sky.Raining)]
    [InlineData(1010, Sky.Cloudy)]
    [InlineData(1020, Sky.Cloudy)]
    [InlineData(1030, Sky.Cloudless)]
    public void SkyAt_FollowsTheBootLadder(int pressure, Sky expected) =>
        Assert.Equal(expected, Weather.SkyAt(pressure));

    [Fact]
    public void Tick_ReachesOnlyAwakePlayersWhoAreOutdoors()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, sectorType: Sectors.Field),
            CommandFixtures.CreateRoomData(
                3002,
                sectorType: Sectors.Inside,
                flags: RoomFlags.Indoors));
        Room outside = world.GetRoom(3001)!;
        Room inside = world.GetRoom(3002)!;

        Character awake = CommandFixtures.CreatePlayer(world, "Awake", outside);
        Character asleep = CommandFixtures.CreatePlayer(world, "Asleep", outside);
        Character sheltered = CommandFixtures.CreatePlayer(world, "Sheltered", inside);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "A guard", outside);

        asleep.Position = Positions.Sleeping;
        world.Time.Hour = 4;

        RecordingSink sink = Tick(world);

        Assert.Contains(WeatherUpdate.DayBegun, sink.TextFor(awake));
        Assert.Equal("", sink.TextFor(asleep));
        Assert.Equal("", sink.TextFor(sheltered));
        Assert.Equal("", sink.TextFor(mobile));
    }

    [Fact]
    public void Tick_CloudsOverWhenThePressureFalls()
    {
        (MudWorld world, Character ch) = Setup();
        world.Weather.Sky = Sky.Cloudless;
        world.Weather.Pressure = 960;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sky.Cloudy, world.Weather.Sky);
        Assert.Contains(WeatherUpdate.SkyCloudsOver, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_StartsTheRainWhenThePressureFallsFurther()
    {
        (MudWorld world, Character ch) = Setup();
        world.Weather.Sky = Sky.Cloudy;
        world.Weather.Pressure = 965;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sky.Raining, world.Weather.Sky);
        Assert.Contains(WeatherUpdate.RainStarts, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_TurnsTheRainIntoAStorm()
    {
        (MudWorld world, Character ch) = Setup();
        world.Weather.Sky = Sky.Raining;
        world.Weather.Pressure = 965;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sky.Lightning, world.Weather.Sky);
        Assert.Contains(WeatherUpdate.LightningFlashes, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_StopsTheStorm()
    {
        (MudWorld world, Character ch) = Setup();
        world.Weather.Sky = Sky.Lightning;
        world.Weather.Pressure = 1020;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sky.Raining, world.Weather.Sky);
        Assert.Contains(WeatherUpdate.LightningStops, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_StopsTheRain()
    {
        (MudWorld world, Character ch) = Setup();
        world.Weather.Sky = Sky.Raining;
        world.Weather.Pressure = 1035;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sky.Cloudy, world.Weather.Sky);
        Assert.Contains(WeatherUpdate.RainStops, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_ClearsTheClouds()
    {
        (MudWorld world, Character ch) = Setup();
        world.Weather.Sky = Sky.Cloudy;
        world.Weather.Pressure = 1035;

        RecordingSink sink = Tick(world);

        Assert.Equal(Sky.Cloudless, world.Weather.Sky);
        Assert.Contains(WeatherUpdate.CloudsClear, sink.TextFor(ch));
    }

    [Fact]
    public void Tick_KeepsThePressureAndTheChangeInRange()
    {
        (MudWorld world, _) = Setup();
        world.Weather.Pressure = 960;

        for (int i = 0; i < 200; i++)
        {
            Tick(world, roll: i);

            Assert.InRange(world.Weather.Pressure, Weather.MinPressure, Weather.MaxPressure);
            Assert.InRange(world.Weather.Change, -Weather.MaxChange, Weather.MaxChange);
        }
    }

    [Fact]
    public void AdvanceSky_UsesTheColdThresholdInTheBackHalfOfTheYear()
    {
        Weather warm = new() { Pressure = 1000, Sky = Sky.Cloudless };
        Weather cold = new() { Pressure = 1000, Sky = Sky.Cloudless };

        // Above 985 in a cold month the air falls, below it the air rises, so the same reading
        // drifts in opposite directions either side of month nine.
        WeatherUpdate.AdvanceSky(warm, month: 0, new ScriptedRandom(0));
        WeatherUpdate.AdvanceSky(cold, month: 9, new ScriptedRandom(0));

        Assert.Equal(1002, warm.Pressure);
        Assert.Equal(998, cold.Pressure);
    }

    [Theory]
    [InlineData(1, "st")]
    [InlineData(2, "nd")]
    [InlineData(3, "rd")]
    [InlineData(4, "th")]
    [InlineData(11, "th")]
    [InlineData(12, "th")]
    [InlineData(13, "th")]
    [InlineData(21, "st")]
    [InlineData(22, "nd")]
    [InlineData(23, "rd")]
    [InlineData(25, "th")]
    public void Ordinal_UsesTheSourceSuffixes(int day, string expected) =>
        Assert.Equal(expected, GameCalendar.Ordinal(day));

    [Fact]
    public void TimeCommand_PrintsTheDateAndTheHour()
    {
        (MudWorld world, Character ch) = Setup();
        world.Time.Hour = 15;
        world.Time.Day = 0;
        world.Time.Month = 0;

        string text = CommandFixtures.Run(world, ch, "time");

        Assert.Contains("It is 3 o'clock pm, Day of the Bull, 1st the Month of Winter.", text);
    }

    [Fact]
    public void TimeCommand_PrintsMidnightAndNoonAsTwelve()
    {
        (MudWorld world, Character ch) = Setup();

        world.Time.Hour = 0;
        Assert.Contains("It is 12 o'clock am", CommandFixtures.Run(world, ch, "time"));

        world.Time.Hour = 12;
        Assert.Contains("It is 12 o'clock pm", CommandFixtures.Run(world, ch, "time"));
    }

    [Fact]
    public void TimeCommand_ReportsTheBootTimeAndTheSystemTime()
    {
        (MudWorld world, Character ch) = Setup();
        world.BootTime = new DateTimeOffset(2026, 10, 26, 9, 30, 0, TimeSpan.Zero);
        world.Clock = new FixedClock(new DateTimeOffset(2026, 10, 26, 11, 45, 0, TimeSpan.Zero));

        string text = CommandFixtures.Run(world, ch, "time");

        Assert.Contains("RotMud started up at Mon Oct 26 09:30:00 2026", text);
        Assert.Contains("The system time is Mon Oct 26 11:45:00 2026", text);
    }

    [Fact]
    public void WeatherCommand_ReportsTheSkyAndTheWind()
    {
        (MudWorld world, Character ch) = Setup();
        world.Weather.Sky = Sky.Raining;
        world.Weather.Change = -3;

        string text = CommandFixtures.Run(world, ch, "weather");

        Assert.Contains("The sky is rainy and a cold northern gust blows.", text);
    }

    [Fact]
    public void WeatherCommand_ReportsAWarmBreezeWhenThePressureRises()
    {
        (MudWorld world, Character ch) = Setup();
        world.Weather.Sky = Sky.Lightning;
        world.Weather.Change = 4;

        string text = CommandFixtures.Run(world, ch, "weather");

        Assert.Contains("The sky is lit by flashes of lightning and a warm southerly breeze blows.", text);
    }

    [Fact]
    public void WeatherCommand_RefusesIndoors()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(
            3001,
            sectorType: Sectors.Inside,
            flags: RoomFlags.Indoors));
        Character ch = CommandFixtures.CreatePlayer(world, "Sheltered", world.GetRoom(3001)!);

        Assert.Contains(WeatherCommand.Indoors, CommandFixtures.Run(world, ch, "weather"));
    }

    private static (MudWorld World, Character Character) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, sectorType: Sectors.Field));
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", world.GetRoom(3001)!);

        return (world, ch);
    }

    private static RecordingSink Tick(MudWorld world, int roll = 0)
    {
        RecordingSink sink = new();

        WeatherUpdate.Tick(world, sink, new ScriptedRandom(roll));

        return sink;
    }

    /// <summary>A clock stuck at one moment, so the <c>time</c> command prints a fixed line.</summary>
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        private readonly DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
