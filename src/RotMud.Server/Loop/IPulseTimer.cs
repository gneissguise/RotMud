using System.Threading.Channels;

namespace RotMud.Server.Loop;

/// <summary>
/// The timer that paces one pulse step.
/// </summary>
/// <remarks>
/// A seam exists so a test can drive the loop without waiting on a real 250 ms period. Production
/// uses <see cref="TimeProviderPulseTimerFactory"/>, which creates its timer through the host's
/// <see cref="TimeProvider"/>.
/// </remarks>
public interface IPulseTimer : IDisposable
{
    /// <summary>Waits for the next tick.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns><see langword="true"/> for a tick, <see langword="false"/> when the timer stopped.</returns>
    ValueTask<bool> WaitForNextTickAsync(CancellationToken cancellationToken);
}

/// <summary>Creates one pulse timer.</summary>
public interface IPulseTimerFactory
{
    /// <summary>Creates a timer that ticks every <paramref name="period"/>.</summary>
    /// <param name="period">Time between ticks.</param>
    /// <returns>The timer the loop owns for one run.</returns>
    IPulseTimer Create(TimeSpan period);
}

/// <summary>
/// The production timer: <see cref="TimeProvider.CreateTimer"/> feeding a one-slot channel.
/// </summary>
/// <remarks>
/// The slot holds a single pending tick with drop-oldest, so a step that overruns its period cannot
/// build a backlog and run two pulses back to back. That is the same guarantee
/// <see cref="PeriodicTimer"/> gives.
/// </remarks>
public sealed class TimeProviderPulseTimerFactory : IPulseTimerFactory
{
    private readonly TimeProvider _clock;

    /// <summary>Creates the factory.</summary>
    /// <param name="clock">Clock the timers are created from.</param>
    /// <exception cref="ArgumentNullException"><paramref name="clock"/> is null.</exception>
    public TimeProviderPulseTimerFactory(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        _clock = clock;
    }

    /// <inheritdoc/>
    public IPulseTimer Create(TimeSpan period) => new Timer(_clock, period);

    private sealed class Timer : IPulseTimer
    {
        private readonly Channel<bool> _ticks;
        private readonly ITimer _timer;

        public Timer(TimeProvider clock, TimeSpan period)
        {
            _ticks = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false,
            });

            _timer = clock.CreateTimer(
                static state => ((Channel<bool>)state!).Writer.TryWrite(true),
                _ticks,
                period,
                period);
        }

        public async ValueTask<bool> WaitForNextTickAsync(CancellationToken cancellationToken)
        {
            try
            {
                if (!await _ticks.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    return false;
                }
            }
            catch (OperationCanceledException)
            {
                return false;
            }

            _ticks.Reader.TryRead(out _);
            return true;
        }

        public void Dispose()
        {
            _timer.Dispose();
            _ticks.Writer.TryComplete();
        }
    }
}
