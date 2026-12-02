using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// The cross-thread action queue, the <c>WorldActions</c> partial: what
/// <c>MudWorld.EnqueueAction</c> posts and what a pulse drains, mirroring the drain at the start of
/// <c>game_loop_unix</c> in <c>ROT1_4Src/src/comm.c</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ActionQueueTests
{
    [Fact]
    public void EnqueueAction_RunsDelegatesInOrder()
    {
        MudWorld world = new();
        List<int> order = [];

        world.EnqueueAction(() => order.Add(1));
        world.EnqueueAction(() => order.Add(2));
        world.EnqueueAction(() => order.Add(3));

        int drained = world.DrainActions();

        Assert.Equal(3, drained);
        Assert.Equal([1, 2, 3], order);
        Assert.Equal(0, world.PendingActionCount);
    }

    [Fact]
    public void DrainActions_StopsAtTheLimitAndLeavesTheRestQueued()
    {
        MudWorld world = new();
        int ran = 0;
        for (int i = 0; i < 5; i++)
        {
            world.EnqueueAction(() => ran++);
        }

        int drained = world.DrainActions(2);

        Assert.Equal(2, drained);
        Assert.Equal(2, ran);
        Assert.Equal(3, world.PendingActionCount);

        Assert.Equal(3, world.DrainActions());
        Assert.Equal(5, ran);
    }

    [Fact]
    public void DrainActions_RejectsNegativeLimits()
    {
        MudWorld world = new();

        Assert.Throws<ArgumentOutOfRangeException>(() => world.DrainActions(-1));
    }

    [Fact]
    public void EnqueueAction_RejectsNulls()
    {
        MudWorld world = new();

        Assert.Throws<ArgumentNullException>(() => world.EnqueueAction(null!));
    }

    [Fact]
    public async Task WaitForActionAsync_CompletesWhenWorkIsQueued()
    {
        MudWorld world = new();

        Task queued = world.WaitForActionAsync(TestContext.Current.CancellationToken);

        Assert.False(queued.IsCompleted);

        world.EnqueueAction(() => { });

        await queued.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task WaitForActionAsync_CompletesAtOnceWhenWorkIsAlreadyQueued()
    {
        MudWorld world = new();
        world.EnqueueAction(() => { });

        Task queued = world.WaitForActionAsync(TestContext.Current.CancellationToken);

        Assert.True(queued.IsCompleted);
        await queued;
    }

    [Fact]
    public async Task WaitForActionAsync_HonoursCancellation()
    {
        MudWorld world = new();
        using CancellationTokenSource stopping = new();

        Task queued = world.WaitForActionAsync(stopping.Token);
        await stopping.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
    }
}
