using System.Diagnostics;
using RotMud.Core.Domain;
using RotMud.Server.Diagnostics;
using RotMud.Server.Net;

namespace RotMud.Server.Loop;

/// <summary>Work the pulse loop runs on a schedule.</summary>
public interface IPulseHandler
{
    /// <summary>Phase this handler belongs to.</summary>
    PulsePhase Phase { get; }

    /// <summary>Runs the handler. Called on the loop thread only.</summary>
    void Execute();
}

/// <summary>
/// The deterministic pulse loop. One <see cref="Step"/> is one 250 ms pulse, and
/// it is the only place the world is allowed to change.
/// </summary>
/// <remarks>
/// <para>
/// The order inside a pulse follows <c>game_loop_unix</c> and
/// <c>update_handler</c> (<c>rot14-src/src/comm.c:951</c>,
/// <c>update.c:1178</c>): drain cross-thread actions, dispatch at most one
/// command per connection, run the timed phases, then flush output.
/// </para>
/// <para>
/// Every unit of client-caused work is guarded: command dispatch, connection flush, the pulse
/// phases, and the queued actions that carry teardown and login continuations. A fault is reported
/// through the host's error sink and the pulse continues, because the alternative is that one bad
/// program or one bad socket stops the world.
/// </para>
/// <para>
/// <see cref="AddConnection"/> and <see cref="RemoveConnection"/> mutate the
/// connection list and must be called from the loop thread, for example by
/// posting an action through <see cref="MudWorld.EnqueueAction"/>.
/// </para>
/// </remarks>
public sealed class GameLoop
{
    private readonly MudWorld _world;
    private readonly PulseScheduler _scheduler = new();
    private readonly IPulseHandler[] _handlers;
    private readonly List<ConnectionChannel> _connections = [];
    private readonly Action<ConnectionChannel, string>? _dispatcher;
    private readonly Action<ConnectionChannel>? _flush;
    private readonly Action<string, Exception?>? _reportError;
    private readonly Action? _countsPublished;
    private readonly TimeProvider _clock;
    private readonly IPulseTimerFactory _timers;
    private readonly RotMudTelemetry? _telemetry;

    /// <summary>How long the shutdown drain waits for a socket's teardown to be posted.</summary>
    private static readonly TimeSpan ShutdownDrainWindow = TimeSpan.FromSeconds(2);

    /// <summary>How long the queue must stay empty before the shutdown drain gives up.</summary>
    private const int ShutdownQuietRounds = 5;

    /// <summary>Pause between shutdown drain rounds.</summary>
    private static readonly TimeSpan ShutdownDrainPoll = TimeSpan.FromMilliseconds(20);

    /// <summary>Creates a loop for a world.</summary>
    /// <param name="world">World the loop owns.</param>
    /// <param name="handlers">Phase handlers, in any order; sorted by phase here.</param>
    /// <param name="dispatcher">Command interpreter entry point, wired in Phase 4.</param>
    /// <param name="flush">Outbound flush hook, wired in Phase 3.3.</param>
    /// <param name="reportError">Sink for tolerated errors, wired to the server log in Phase 3.4.</param>
    /// <param name="countsPublished">
    /// Runs once before the first pulse and after every pulse, on the loop thread, with the world's
    /// counts. Wired to the metrics a request thread reads, so nothing outside the loop ever walks a
    /// live collection. The call before the first pulse is what keeps <c>/healthz</c> from answering
    /// "no areas" for the up-to-250 ms between the host listening and the first tick.
    /// </param>
    /// <param name="clock">Clock for the drain window, or null for the system clock.</param>
    /// <param name="timers">Timer factory, or null for one over <paramref name="clock"/>.</param>
    /// <param name="telemetry">Meter and activity source, or null when the loop is not instrumented.</param>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public GameLoop(
        MudWorld world,
        IEnumerable<IPulseHandler>? handlers = null,
        Action<ConnectionChannel, string>? dispatcher = null,
        Action<ConnectionChannel>? flush = null,
        Action<string, Exception?>? reportError = null,
        Action? countsPublished = null,
        TimeProvider? clock = null,
        IPulseTimerFactory? timers = null,
        RotMudTelemetry? telemetry = null)
    {
        ArgumentNullException.ThrowIfNull(world);

        _world = world;
        _clock = clock ?? TimeProvider.System;
        _timers = timers ?? new TimeProviderPulseTimerFactory(_clock);
        _telemetry = telemetry;
        _dispatcher = dispatcher;
        _flush = flush;
        _reportError = reportError;
        _countsPublished = countsPublished;

        if (handlers is null)
        {
            _handlers = [];
        }
        else
        {
            IPulseHandler[] sorted = [.. handlers];
            Array.Sort(sorted, static (left, right) => left.Phase.CompareTo(right.Phase));
            _handlers = sorted;
        }
    }

    /// <summary>World this loop drives.</summary>
    public MudWorld World => _world;

    /// <summary>Connections drained and flushed each pulse, in registration order.</summary>
    public IReadOnlyList<ConnectionChannel> Connections => _connections;

    /// <summary>Registers a connection. Loop thread only.</summary>
    /// <param name="connection">Connection to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is null.</exception>
    public void AddConnection(ConnectionChannel connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        if (!_connections.Contains(connection))
        {
            _connections.Add(connection);
        }
    }

    /// <summary>Unregisters a connection. Loop thread only.</summary>
    /// <param name="connection">Connection to remove.</param>
    /// <returns>Whether the connection was registered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is null.</exception>
    public bool RemoveConnection(ConnectionChannel connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        return _connections.Remove(connection);
    }

    /// <summary>Runs exactly one pulse. Synchronous by design.</summary>
    /// <remarks>
    /// Loop thread only, and the only place world state may change: the step drains the action queue,
    /// dispatches one command per connection, runs the due phases, and flushes output. The steady state
    /// allocates nothing, which <c>PulseStaysWithinItsBudget</c> holds, so it is safe to call in a loop
    /// from a test that never sleeps.
    /// </remarks>
    public void Step()
    {
        if (_telemetry is null)
        {
            StepCore();
            return;
        }

        long started = Stopwatch.GetTimestamp();
        Activity? activity = _telemetry.StartPulse();

        try
        {
            StepCore();
        }
        finally
        {
            _telemetry.RecordPulse(started, activity);
        }
    }

    private void StepCore()
    {
        int drained = _world.DrainActions(onError: _reportError);
        if (drained >= MudWorld.ActionDrainLimit && _world.PendingActionCount > 0)
        {
            _reportError?.Invoke("The action queue reached the per-pulse drain limit.", null);
        }

        if (_dispatcher is not null)
        {
            for (int index = 0; index < _connections.Count; index++)
            {
                ConnectionChannel connection = _connections[index];
                if (!connection.TryDequeueCommand(out string command))
                {
                    continue;
                }

                try
                {
                    _dispatcher(connection, command);
                }
                catch (Exception exception)
                {
                    _reportError?.Invoke("Command dispatch failed.", exception);
                }
            }
        }

        PulseDue due = _scheduler.Advance();
        foreach (IPulseHandler handler in _handlers)
        {
            if (!IsDue(handler.Phase, due))
            {
                continue;
            }

            // A handler owns a client-caused failure, not the world: a faulting area reset or
            // combat round is reported and the remaining phases still run this pulse.
            try
            {
                handler.Execute();
            }
            catch (Exception exception)
            {
                _reportError?.Invoke("Pulse handler " + handler.GetType().Name + " failed.", exception);
            }
        }

        if (_flush is not null)
        {
            for (int index = 0; index < _connections.Count; index++)
            {
                ConnectionChannel connection = _connections[index];

                try
                {
                    _flush(connection);
                }
                catch (Exception exception)
                {
                    _reportError?.Invoke("Connection flush failed.", exception);
                }
            }
        }

        _countsPublished?.Invoke();
    }

    /// <summary>Runs pulses on a 250 ms timer until cancelled.</summary>
    /// <param name="cancellationToken">Stops the loop.</param>
    /// <returns>A task that completes when the loop stops.</returns>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using IPulseTimer timer = _timers.Create(TimeSpan.FromMilliseconds(PulseConstants.PulseMilliseconds));

        // Publish the counts before the first wait. The world is fully built by the time the loop
        // starts, and the host begins answering /healthz at the same moment, so waiting a pulse
        // first would let a probe read a zeroed snapshot of a world that is already there: the
        // health check answers "ok, no areas" for up to 250 ms after a boot.
        _countsPublished?.Invoke();

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                Step();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown path.
        }
        finally
        {
            await DrainQueuedActionsOnShutdownAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Runs the cross-thread actions still queued when the pulse stops, plus any a closing socket
    /// posts just after cancellation.
    /// </summary>
    /// <remarks>
    /// A closing socket posts its teardown, and the farewell snapshot with it, from the transport
    /// thread after <c>ApplicationStopping</c> asks it to close, so one drain can run before those
    /// posts land. The drain therefore repeats until the queue has stayed empty for a short quiet
    /// window, or the whole window expires, so a shutdown does not strand the last save.
    /// </remarks>
    private async Task DrainQueuedActionsOnShutdownAsync()
    {
        long started = _clock.GetTimestamp();
        int quietRounds = 0;

        while (_clock.GetElapsedTime(started) < ShutdownDrainWindow && quietRounds < ShutdownQuietRounds)
        {
            try
            {
                quietRounds = _world.DrainActions(onError: _reportError) == 0 ? quietRounds + 1 : 0;
            }
            catch (Exception exception)
            {
                _reportError?.Invoke("The shutdown drain failed.", exception);
                return;
            }

            if (quietRounds < ShutdownQuietRounds)
            {
                await Task.Delay(ShutdownDrainPoll, _clock, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private static bool IsDue(PulsePhase phase, PulseDue due) => phase switch
    {
        PulsePhase.Area => due.HasFlag(PulseDue.Area),
        PulsePhase.Music => due.HasFlag(PulseDue.Music),
        PulsePhase.Mobile => due.HasFlag(PulseDue.Mobile),
        PulsePhase.Violence => due.HasFlag(PulseDue.Violence),
        PulsePhase.Tick => due.HasFlag(PulseDue.Tick),
        PulsePhase.Every => true,
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, "Unhandled pulse phase."),
    };
}
