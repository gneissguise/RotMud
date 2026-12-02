using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="PulseConstants"/> and
/// <see cref="PulseScheduler"/>. Periods come from <c>merc.h:207-212</c> and the
/// firing order from <c>update_handler</c> in <c>rot14-src/src/update.c</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PulseSchedulerTests
{
    [Theory]
    [InlineData(4, PulseConstants.PulsesPerSecond)]
    [InlineData(250, PulseConstants.PulseMilliseconds)]
    [InlineData(12, PulseConstants.PulseViolence)]
    [InlineData(16, PulseConstants.PulseMobile)]
    [InlineData(24, PulseConstants.PulseMusic)]
    [InlineData(240, PulseConstants.PulseTick)]
    [InlineData(480, PulseConstants.PulseArea)]
    public void Constants_MatchTheSourceSchedule(int expected, int actual)
    {
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void FirstPulse_RunsEveryPhase()
    {
        PulseScheduler scheduler = new();

        Assert.Equal(PulseDue.All, scheduler.Advance());
    }

    [Fact]
    public void Violence_RepeatsEveryTwelvePulses()
    {
        PulseScheduler scheduler = new();
        List<int> due = [];

        for (int pulse = 1; pulse <= 25; pulse++)
        {
            if (scheduler.Advance().HasFlag(PulseDue.Violence))
            {
                due.Add(pulse);
            }
        }

        Assert.Equal([1, 13, 25], due);
    }

    [Fact]
    public void FourHundredEightyPulses_FireEachPhaseOnItsOwnPeriod()
    {
        PulseScheduler scheduler = new();

        int area = 0;
        int music = 0;
        int mobile = 0;
        int violence = 0;
        int tick = 0;

        for (int pulse = 0; pulse < PulseConstants.PulseArea; pulse++)
        {
            PulseDue due = scheduler.Advance();

            if (due.HasFlag(PulseDue.Area))
            {
                area++;
            }

            if (due.HasFlag(PulseDue.Music))
            {
                music++;
            }

            if (due.HasFlag(PulseDue.Mobile))
            {
                mobile++;
            }

            if (due.HasFlag(PulseDue.Violence))
            {
                violence++;
            }

            if (due.HasFlag(PulseDue.Tick))
            {
                tick++;
            }
        }

        Assert.Equal(1, area);
        Assert.Equal(20, music);
        Assert.Equal(30, mobile);
        Assert.Equal(40, violence);
        Assert.Equal(2, tick);
    }

    [Fact]
    public void Advance_ReportsNoPhaseMidwayThroughAPeriod()
    {
        PulseScheduler scheduler = new();
        scheduler.Advance();

        for (int pulse = 2; pulse < PulseConstants.PulseViolence; pulse++)
        {
            PulseDue due = scheduler.Advance();

            Assert.False(due.HasFlag(PulseDue.Violence));
            Assert.False(due.HasFlag(PulseDue.Mobile));
            Assert.False(due.HasFlag(PulseDue.Music));
            Assert.False(due.HasFlag(PulseDue.Tick));
            Assert.False(due.HasFlag(PulseDue.Area));
            Assert.Equal(PulseDue.None, due);
        }
    }

    [Fact]
    public void Reset_RearmsEveryPhase()
    {
        PulseScheduler scheduler = new();
        for (int pulse = 0; pulse < 3; pulse++)
        {
            scheduler.Advance();
        }

        scheduler.Reset();

        Assert.Equal(PulseDue.All, scheduler.Advance());
    }
}
