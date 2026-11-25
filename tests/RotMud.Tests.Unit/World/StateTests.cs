using RotMud.Core.Dice;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// The ambient simulation state, the <c>WorldState</c> partial: the clock, the sky, the mayor, the
/// dice, and the trigger switch, all of which belong to one world rather than to the process.
/// </summary>
/// <remarks>
/// Every case here is about ownership, because that is the property the source gets from globals and
/// the port has to get from the world: two worlds in one process must never read each other's clock,
/// weather, or dice.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class StateTests
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ANewWorldStartsWithTheSourceDefaults()
    {
        MudWorld world = new();

        // The port starts at hour six, which is the first daylight hour on the boot ladder, and the
        // sky is derived from that hour rather than defaulted separately.
        Assert.Equal(WorldTime.StartingHour, world.Time.Hour);
        Assert.Equal(Sunlight.Day, world.Sunlight);
        Assert.False(world.GlobalQuest);
        Assert.Equal(0, world.PeakPlayers);
        Assert.True(world.MobTriggerEnabled);
        Assert.Equal(DateTimeOffset.UnixEpoch, world.BootTime);
    }

    [Fact]
    public void SunlightFollowsTheWeatherItIsStoredIn()
    {
        MudWorld world = new();

        // The property is the source's macro over weather_info.sunlight rather than a second field,
        // so writing it has to be visible from both names.
        world.Sunlight = Sunlight.Dusk;

        Assert.Equal(Sunlight.Dusk, world.Weather.Sunlight);
    }

    [Fact]
    public void NowSecondsComesFromTheInjectedClock()
    {
        MudWorld world = new() { Clock = new FakeTimeProvider(Noon) };

        Assert.Equal(Noon.ToUnixTimeSeconds(), world.NowSeconds);
    }

    [Fact]
    public void TwoWorldsKeepTheirOwnState()
    {
        MudWorld first = new() { Clock = new FakeTimeProvider(Noon) };
        MudWorld second = new();

        first.GlobalQuest = true;
        first.PeakPlayers = 12;
        first.MobTriggerEnabled = false;
        first.Time.Hour = 7;

        Assert.False(second.GlobalQuest);
        Assert.Equal(0, second.PeakPlayers);
        Assert.True(second.MobTriggerEnabled);
        Assert.NotEqual(7, second.Time.Hour);
        Assert.NotEqual(first.NowSeconds, second.NowSeconds);
    }

    [Fact]
    public void EachWorldRollsFromItsOwnGenerator()
    {
        MudWorld first = new() { Generator = new ScriptedRandom(0) };
        MudWorld second = new() { Generator = new ScriptedRandom(9) };

        Assert.Equal(1, Roll.Percent(first.Generator));
        Assert.Equal(10, Roll.Percent(second.Generator));
    }
}
