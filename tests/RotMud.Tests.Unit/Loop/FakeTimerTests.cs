using System.Threading.Channels;
using RotMud.Core.Domain;
using RotMud.Server.Loop;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

/// <summary>
/// The pulse scheduling seam: a scripted timer and a fake clock drive <see cref="GameLoop.RunAsync"/>
/// without a real 250 ms wait.
/// </summary>
/// <remarks>
/// The clock is the point rather than a convenience. One pulse is a fixed
/// <see cref="PulseConstants.PulseMilliseconds"/>, so the violence round and the tick are periods of
/// real time only because the timer counts pulses: twelve of them for a combat round and two hundred
/// and forty for a tick. Counting ticks against the clock is what proves the two agree, which a test
/// that called the scheduler directly could not show.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FakeTimerTests
{
    [Fact]
    public async Task RunAsync_StepsOnceForEveryTickAndStopsOnCancellation()
    {
        MudWorld world = new();
        ScriptedPulseTimerFactory timers = new();
        TaskCompletionSource threeSteps = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CountingHandler counter = new();

        GameLoop loop = new(
            world,
            handlers: [counter],
            timers: timers);

        counter.Reached(3, threeSteps);

        using CancellationTokenSource stopping = new();
        Task run = loop.RunAsync(stopping.Token);

        for (int tick = 0; tick < 3; tick++)
        {
            timers.Timer.Tick();
        }

        await threeSteps.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        stopping.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(3, counter.Runs);
    }

    [Fact]
    public async Task RunAsync_PublishesTheCountsBeforeTheFirstPulse()
    {
        // The host answers /healthz as soon as it is listening, which is before the first 250 ms
        // tick, so a reader that waited for a pulse would see a zeroed snapshot of a world that was
        // already built. A probe catching that window reported a booted server as under-populated.
        MudWorld world = new();
        world.AddArea(TestAreaBuilder.CreateRange(3000, 3000));

        ServerMetrics metrics = new();
        ScriptedPulseTimerFactory timers = new();
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        GameLoop loop = new(
            world,
            countsPublished: () =>
            {
                metrics.Publish(world, new SessionRegistry());
                started.TrySetResult();
            },
            timers: timers);

        using CancellationTokenSource stopping = new();
        Task run = loop.RunAsync(stopping.Token);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        stopping.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // No timer tick was written, so nothing but the loop's own start could have published.
        Assert.Equal(1, metrics.Areas);
        Assert.Equal(1, metrics.Rooms);
    }

    [Fact]
    public async Task RunAsync_DrainsQueuedActionsAfterCancellation()
    {
        MudWorld world = new();
        ScriptedPulseTimerFactory timers = new();
        int drained = 0;

        GameLoop loop = new(world, timers: timers);

        using CancellationTokenSource stopping = new();
        Task run = loop.RunAsync(stopping.Token);

        stopping.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        world.EnqueueAction(() => Interlocked.Increment(ref drained));
        world.DrainActions();
        Assert.Equal(1, drained);
    }

    [Fact]
    public async Task ViolenceFiresEveryTwelvePulsesAndTheTickEveryTwoHundredAndForty()
    {
        MudWorld world = new();
        ScriptedPulseTimerFactory timers = new();
        RecordingHandler violence = new(PulsePhase.Violence);
        RecordingHandler tick = new(PulsePhase.Tick);
        TaskCompletionSource armed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // One combat round per tick period, which is what the two constants have to agree on.
        int roundsPerTick = PulseConstants.PulseTick / PulseConstants.PulseViolence;

        GameLoop loop = new(
            world,
            handlers: [violence, tick],
            countsPublished: () =>
            {
                // The last pulse of the run is the one that owes both phases, so the await below
                // needs no timeout of its own.
                if (violence.Runs == roundsPerTick && tick.Runs == 1)
                {
                    armed.TrySetResult();
                }
            },
            timers: timers);

        using CancellationTokenSource stopping = new();
        Task run = loop.RunAsync(stopping.Token);

        // The loop asks for one pulse, which is the interval every period is counted in.
        Assert.Equal(TimeSpan.FromMilliseconds(PulseConstants.PulseMilliseconds), timers.Requested);

        // Twenty rounds of twelve is a tick: a combat round every 3 s and a tick every 60 s, both
        // reached from the same 250 ms pulse rather than from a second constant.
        for (int pulse = 0; pulse < PulseConstants.PulseTick; pulse++)
        {
            timers.Timer.Tick();
        }

        await armed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        stopping.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(roundsPerTick, violence.Runs);
        Assert.Equal(1, tick.Runs);
    }

    private sealed class RecordingHandler(PulsePhase phase) : IPulseHandler
    {
        private int _runs;

        public PulsePhase Phase => phase;

        /// <summary>How many times the phase has run. Read after the loop stops.</summary>
        public int Runs => Volatile.Read(ref _runs);

        public void Execute() => Interlocked.Increment(ref _runs);
    }

    /// <summary>A handler that counts the pulses it ran in, for the cases that count steps.</summary>
    /// <remarks>
    /// A pulse is counted by a handler rather than by the publish hook, because the hook also runs
    /// once before the first tick: the counts a request thread reads are published when the loop
    /// starts so that <c>/healthz</c> never answers with a zeroed world.
    /// </remarks>
    private sealed class CountingHandler : IPulseHandler
    {
        private TaskCompletionSource? _target;
        private int _targetRuns;
        private int _runs;

        public PulsePhase Phase => PulsePhase.Every;

        public int Runs => Volatile.Read(ref _runs);

        public void Reached(int runs, TaskCompletionSource target)
        {
            _targetRuns = runs;
            _target = target;
        }

        public void Execute()
        {
            int runs = Interlocked.Increment(ref _runs);

            if (_target is { } target && runs == _targetRuns)
            {
                target.TrySetResult();
            }
        }
    }

    private sealed class ScriptedPulseTimerFactory : IPulseTimerFactory
    {
        public ScriptedPulseTimer Timer { get; } = new();

        /// <summary>The period the loop asked for, or null when it created no timer.</summary>
        public TimeSpan? Requested { get; private set; }

        public IPulseTimer Create(TimeSpan period)
        {
            Requested = period;
            return Timer;
        }
    }

    private sealed class ScriptedPulseTimer : IPulseTimer
    {
        private readonly Channel<bool> _ticks = Channel.CreateUnbounded<bool>();

        public void Tick() => _ticks.Writer.TryWrite(true);

        public async ValueTask<bool> WaitForNextTickAsync(CancellationToken cancellationToken)
        {
            bool available;

            try
            {
                available = await _ticks.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return false;
            }

            if (!available)
            {
                return false;
            }

            _ticks.Reader.TryRead(out _);
            return true;
        }

        public void Dispose() => _ticks.Writer.TryComplete();
    }
}
