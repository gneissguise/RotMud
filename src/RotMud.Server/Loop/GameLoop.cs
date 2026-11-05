using RotMud.Core.Domain;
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
/// <c>update_handler</c> (<c>ROT1_4Src/src/comm.c:951</c>,
/// <c>update.c:1178</c>): drain cross-thread actions, dispatch at most one
/// command per connection, run the timed phases, then flush output.
/// </para>
/// <para>
/// Input dispatch is guarded so one broken client cannot stop the world. Phase
/// handlers and queued actions are not guarded, because a failure there means the
/// deterministic simulation is already inconsistent and continuing would corrupt
/// state silently.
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

    /// <summary>Creates a loop for a world.</summary>
    /// <param name="world">World the loop owns.</param>
    /// <param name="handlers">Phase handlers, in any order; sorted by phase here.</param>
    /// <param name="dispatcher">Command interpreter entry point, wired in Phase 4.</param>
    /// <param name="flush">Outbound flush hook, wired in Phase 3.3.</param>
    /// <param name="reportError">Sink for tolerated errors, wired to the server log in Phase 3.4.</param>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public GameLoop(
        MudWorld world,
        IEnumerable<IPulseHandler>? handlers = null,
        Action<ConnectionChannel, string>? dispatcher = null,
        Action<ConnectionChannel>? flush = null,
        Action<string, Exception?>? reportError = null)
    {
        ArgumentNullException.ThrowIfNull(world);

        _world = world;
        _dispatcher = dispatcher;
        _flush = flush;
        _reportError = reportError;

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
    public void Step()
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
    }

    /// <summary>Runs pulses on a 250 ms timer until cancelled.</summary>
    /// <param name="cancellationToken">Stops the loop.</param>
    /// <returns>A task that completes when the loop stops.</returns>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(PulseConstants.PulseMilliseconds));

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
            DrainQueuedActionsOnShutdown();
        }
    }

    /// <summary>
    /// Runs the cross-thread actions still queued when the pulse stops.
    /// </summary>
    /// <remarks>
    /// A closing socket posts its teardown, and the farewell snapshot with it, through
    /// <see cref="MudWorld.EnqueueAction"/> from the transport thread. Cancelling the timer ends
    /// the loop, so without this last drain that work would be stranded even though the save
    /// worker is still waiting to write it.
    /// </remarks>
    private void DrainQueuedActionsOnShutdown()
    {
        try
        {
            _world.DrainActions(onError: _reportError);
        }
        catch (Exception exception)
        {
            _reportError?.Invoke("The shutdown drain failed.", exception);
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
