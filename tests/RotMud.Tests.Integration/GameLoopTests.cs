using RotMud.Core.Domain;
using RotMud.Server.Loop;
using RotMud.Server.Net;

namespace RotMud.Tests.Integration;

/// <summary>
/// Behavioral tests for <see cref="GameLoop"/>. The ordering under test comes from
/// <c>game_loop_unix</c> and <c>update_handler</c> in <c>rot14-src/src/comm.c</c>
/// and <c>update.c</c>, plus the one-command-per-pulse hold documented in
/// <c>docs/architecture/overview.md</c>.
/// </summary>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class GameLoopTests
{
    [Fact]
    public void Step_DrainsActionsBeforeDispatchingCommands()
    {
        MudWorld world = new();
        using ConnectionChannel connection = new();
        connection.TryEnqueue("look");
        List<string> order = [];

        world.EnqueueAction(() => order.Add("action"));
        GameLoop loop = new(world, dispatcher: (_, command) => order.Add($"command:{command}"));
        loop.AddConnection(connection);

        loop.Step();

        Assert.Equal(["action", "command:look"], order);
    }

    [Fact]
    public void Step_DispatchesAtMostOneCommandPerConnectionPerPulse()
    {
        MudWorld world = new();
        using ConnectionChannel connection = new();
        connection.TryEnqueue("one");
        connection.TryEnqueue("two");
        connection.TryEnqueue("three");
        List<string> dispatched = [];

        GameLoop loop = new(world, dispatcher: (_, command) => dispatched.Add(command));
        loop.AddConnection(connection);

        loop.Step();
        Assert.Equal(["one"], dispatched);

        loop.Step();
        loop.Step();

        Assert.Equal(["one", "two", "three"], dispatched);
        Assert.False(connection.HasPendingCommand);
    }

    [Fact]
    public void Step_RunsPhaseHandlersOnlyWhenThePhaseIsDue()
    {
        MudWorld world = new();
        List<PulsePhase> log = [];
        GameLoop loop = new(world, [new RecordingHandler(PulsePhase.Violence, log)]);

        for (int pulse = 0; pulse < 13; pulse++)
        {
            loop.Step();
        }

        Assert.Equal([PulsePhase.Violence, PulsePhase.Violence], log);
    }

    [Fact]
    public void Step_RunsEveryPulseHandlersOnEveryPulse()
    {
        MudWorld world = new();
        List<PulsePhase> log = [];
        GameLoop loop = new(world, [new RecordingHandler(PulsePhase.Every, log)]);

        loop.Step();
        loop.Step();
        loop.Step();

        Assert.Equal(3, log.Count);
    }

    [Fact]
    public void Step_RunsHandlersInPhaseOrderRegardlessOfRegistrationOrder()
    {
        MudWorld world = new();
        List<PulsePhase> log = [];
        GameLoop loop = new(
            world,
            [
                new RecordingHandler(PulsePhase.Every, log),
                new RecordingHandler(PulsePhase.Tick, log),
                new RecordingHandler(PulsePhase.Music, log),
                new RecordingHandler(PulsePhase.Area, log),
                new RecordingHandler(PulsePhase.Violence, log),
                new RecordingHandler(PulsePhase.Mobile, log),
            ]);

        loop.Step();

        Assert.Equal(
            [PulsePhase.Area, PulsePhase.Music, PulsePhase.Mobile, PulsePhase.Violence, PulsePhase.Tick, PulsePhase.Every],
            log);
    }

    [Fact]
    public void Step_ContinuesAfterADispatchThrows()
    {
        MudWorld world = new();
        using ConnectionChannel first = new();
        using ConnectionChannel second = new();
        first.TryEnqueue("boom");
        second.TryEnqueue("fine");
        List<string> dispatched = [];
        List<string> errors = [];

        GameLoop loop = new(
            world,
            dispatcher: (connection, command) =>
            {
                if (command == "boom")
                {
                    throw new InvalidOperationException("bad command");
                }

                dispatched.Add(command);
            },
            reportError: (message, exception) => errors.Add($"{message} {exception?.Message}"));

        loop.AddConnection(first);
        loop.AddConnection(second);

        loop.Step();

        Assert.Equal(["fine"], dispatched);
        Assert.Single(errors);
        Assert.Contains("bad command", errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Step_ContinuesAfterAQueuedActionThrows()
    {
        MudWorld world = new();
        List<string> order = [];
        List<string> errors = [];

        world.EnqueueAction(() => throw new InvalidOperationException("bad action"));
        world.EnqueueAction(() => order.Add("second"));

        GameLoop loop = new(
            world,
            reportError: (message, exception) => errors.Add($"{message} {exception?.Message}"));

        loop.Step();

        // The queue carries teardown, login continuations, and archive replies. One fault must
        // not strand the rest of the pulse's work.
        Assert.Equal(["second"], order);
        Assert.Single(errors);
        Assert.Contains("bad action", errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Step_ContinuesAfterAPulseHandlerThrows()
    {
        MudWorld world = new();
        List<PulsePhase> ran = [];
        List<string> errors = [];

        GameLoop loop = new(
            world,
            [
                new DelegateHandler(PulsePhase.Area, () => throw new InvalidOperationException("bad handler")),
                new RecordingHandler(PulsePhase.Every, ran),
            ],
            reportError: (message, exception) => errors.Add($"{message} {exception?.Message}"));

        loop.Step();

        Assert.Equal([PulsePhase.Every], ran);
        Assert.Single(errors);
        Assert.Contains("bad handler", errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Step_TellsTheHostWhenThePulseFinished()
    {
        MudWorld world = new();
        int completed = 0;
        GameLoop loop = new(world, countsPublished: () => completed++);

        loop.Step();
        loop.Step();

        Assert.Equal(2, completed);
    }

    [Fact]
    public async Task RunAsync_DrainsActionsQueuedAfterCancellation()
    {
        MudWorld world = new();
        GameLoop loop = new(world);
        CancellationTokenSource cancellation = new();
        Task running = loop.RunAsync(cancellation.Token);
        int drained = 0;

        // A closing socket posts its teardown from the transport thread after ApplicationStopping,
        // which is after the loop's timer has been cancelled.
        await cancellation.CancelAsync();
        world.EnqueueAction(() => drained++);

        await running.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(1, drained);
    }

    [Fact]
    public void Step_FlushesEveryConnection()
    {
        MudWorld world = new();
        using ConnectionChannel first = new();
        using ConnectionChannel second = new();
        List<ConnectionChannel> flushed = [];

        GameLoop loop = new(world, flush: flushed.Add);
        loop.AddConnection(first);
        loop.AddConnection(second);

        loop.Step();

        Assert.Equal([first, second], flushed);
    }

    [Fact]
    public void AddConnection_IsIdempotentAndRemoveReportsMissing()
    {
        MudWorld world = new();
        using ConnectionChannel connection = new();
        GameLoop loop = new(world);

        loop.AddConnection(connection);
        loop.AddConnection(connection);

        Assert.Single(loop.Connections);
        Assert.True(loop.RemoveConnection(connection));
        Assert.False(loop.RemoveConnection(connection));
        Assert.Empty(loop.Connections);
    }

    [Fact]
    public void Constructor_RejectsANullWorld()
    {
        Assert.Throws<ArgumentNullException>(() => new GameLoop(null!));
    }

    [Fact]
    public async Task RunAsync_StepsUntilCancelled()
    {
        MudWorld world = new();
        TaskCompletionSource stepped = new(TaskCreationOptions.RunContinuationsAsynchronously);
        GameLoop loop = new(world, [new DelegateHandler(PulsePhase.Every, () => stepped.TrySetResult())]);

        using CancellationTokenSource cancellation = new();
        Task running = loop.RunAsync(cancellation.Token);

        await stepped.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        await running.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(running.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task RunAsync_DrainsQueuedActionsBeforeCompleting()
    {
        MudWorld world = new();
        TaskCompletionSource stepped = new(TaskCreationOptions.RunContinuationsAsynchronously);
        GameLoop loop = new(world, [new DelegateHandler(PulsePhase.Every, () => stepped.TrySetResult())]);

        using CancellationTokenSource cancellation = new();
        Task running = loop.RunAsync(cancellation.Token);

        await stepped.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // The transport posts socket teardown this way, and that teardown queues the farewell
        // snapshot. A cancelled timer must not strand it.
        int drained = 0;
        world.EnqueueAction(() => drained++);

        await cancellation.CancelAsync();
        await running.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(1, drained);
    }

    private sealed class RecordingHandler(PulsePhase phase, List<PulsePhase> log) : IPulseHandler
    {
        public PulsePhase Phase { get; } = phase;

        public void Execute() => log.Add(Phase);
    }

    private sealed class DelegateHandler(PulsePhase phase, Action action) : IPulseHandler
    {
        public PulsePhase Phase { get; } = phase;

        public void Execute() => action();
    }
}
