using System.Collections.Concurrent;

namespace RotMud.Core.Domain;

// The cross-thread action queue. The only mutable state a non-pulse thread may touch.
public sealed partial class MudWorld
{
    private readonly ConcurrentQueue<Action> _actions = new();
    private readonly object _wakeGate = new();
    private TaskCompletionSource? _wake;

    /// <summary>Number of queued actions not yet drained.</summary>
    public int PendingActionCount => _actions.Count;

    /// <summary>Queues a delegate for the next pulse. Safe to call from any thread.</summary>
    /// <param name="action">Work to run inside the pulse step.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    public void EnqueueAction(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        _actions.Enqueue(action);

        TaskCompletionSource? wake;

        lock (_wakeGate)
        {
            wake = _wake;
            _wake = null;
        }

        wake?.TrySetResult();
    }

    /// <summary>Completes once work is queued, so a host can pump without polling.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>
    /// A task that completes when the queue is non-empty. It completes at once if work is already
    /// waiting, so a pump that drains and then waits cannot miss an enqueue in between.
    /// </returns>
    /// <remarks>
    /// The pulse drains the queue on its own schedule and needs none of this. It exists for a host
    /// that has to run the queued work as fast as it arrives, which is what a test harness without
    /// a heartbeat does: the wake source is created only while somebody waits, so enqueueing stays
    /// allocation free when nobody does.
    /// </remarks>
    public Task WaitForActionAsync(CancellationToken cancellationToken = default)
    {
        Task queued;

        lock (_wakeGate)
        {
            if (_actions.IsEmpty)
            {
                // Shared between waiters on purpose: one wake is enough to make each of them
                // re-check the queue, and EnqueueAction clears the field so no completed source is
                // ever handed out.
                _wake ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
                queued = _wake.Task;
            }
            else
            {
                queued = Task.CompletedTask;
            }
        }

        return queued.WaitAsync(cancellationToken);
    }

    /// <summary>Runs queued actions in order, up to <paramref name="maxActions"/>.</summary>
    /// <param name="maxActions">Upper bound for this pulse. Defaults to <see cref="ActionDrainLimit"/>.</param>
    /// <param name="onError">
    /// Sink for an action that throws, or null to swallow. A faulting action must not stop the rest
    /// of the queue: teardown, login continuations, and archive replies all share it.
    /// </param>
    /// <returns>The number of actions that ran.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxActions"/> is negative.</exception>
    public int DrainActions(int maxActions = ActionDrainLimit, Action<string, Exception?>? onError = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxActions);

        int drained = 0;
        while (drained < maxActions && _actions.TryDequeue(out Action? action))
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                onError?.Invoke("A queued action failed.", exception);
            }

            drained++;
        }

        return drained;
    }
}
