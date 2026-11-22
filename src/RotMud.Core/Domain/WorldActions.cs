using System.Collections.Concurrent;

namespace RotMud.Core.Domain;

// The cross-thread action queue. The only mutable state a non-pulse thread may touch.
public sealed partial class MudWorld
{
    private readonly ConcurrentQueue<Action> _actions = new();

    /// <summary>Number of queued actions not yet drained.</summary>
    public int PendingActionCount => _actions.Count;

    /// <summary>Queues a delegate for the next pulse. Safe to call from any thread.</summary>
    /// <param name="action">Work to run inside the pulse step.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    public void EnqueueAction(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        _actions.Enqueue(action);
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
