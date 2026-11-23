using System.Threading.Channels;
using RotMud.Core.Domain;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit;

/// <summary>
/// The pulse scheduling seam: a scripted timer drives <see cref="GameLoop.RunAsync"/> without a
/// real 250 ms wait.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PulseTimerTests
{
    [Fact]
    public async Task RunAsync_StepsOnceForEveryTickAndStopsOnCancellation()
    {
        MudWorld world = new();
        ScriptedPulseTimerFactory timers = new();
        TaskCompletionSource threeSteps = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int steps = 0;

        GameLoop loop = new(
            world,
            stepCompleted: () =>
            {
                if (Interlocked.Increment(ref steps) == 3)
                {
                    threeSteps.TrySetResult();
                }
            },
            timers: timers);

        using CancellationTokenSource stopping = new();
        Task run = loop.RunAsync(stopping.Token);

        for (int tick = 0; tick < 3; tick++)
        {
            timers.Timer.Tick();
        }

        await threeSteps.Task.WaitAsync(TimeSpan.FromSeconds(5));
        stopping.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(3, steps);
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
        await run.WaitAsync(TimeSpan.FromSeconds(5));

        world.EnqueueAction(() => Interlocked.Increment(ref drained));
        world.DrainActions();
        Assert.Equal(1, drained);
    }

    private sealed class ScriptedPulseTimerFactory : IPulseTimerFactory
    {
        public ScriptedPulseTimer Timer { get; } = new();

        public IPulseTimer Create(TimeSpan period) => Timer;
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
