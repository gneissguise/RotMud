using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="MudWorld"/>: vnum indexes, the cross-thread
/// action queue, and the follower scan. The queue mirrors
/// <c>MudWorld.EnqueueAction</c> draining at the start of each pulse in
/// <c>ROT1_4Src/src/comm.c</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MudWorldTests
{
    private static GameObject Object(int vnum) =>
        GameObject.FromPrototype(new ObjectData
        {
            Vnum = vnum,
            Name = "item",
            ShortDescription = "an item",
            Description = "An item lies here.",
        });

    [Fact]
    public void GetFirstObjectOfVnum_ReturnsTheOldestLiveCopyThenTheNext()
    {
        MudWorld world = new();
        GameObject first = Object(3301);
        GameObject second = Object(3301);

        Assert.Null(world.GetFirstObjectOfVnum(3301));

        world.AddGameObject(first);
        world.AddGameObject(second);
        Assert.Same(first, world.GetFirstObjectOfVnum(3301));

        Assert.True(world.RemoveGameObject(first));
        Assert.Same(second, world.GetFirstObjectOfVnum(3301));

        Assert.True(world.RemoveGameObject(second));
        Assert.Null(world.GetFirstObjectOfVnum(3301));
    }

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

        Task queued = world.WaitForActionAsync();

        Assert.False(queued.IsCompleted);

        world.EnqueueAction(() => { });

        await queued.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task WaitForActionAsync_CompletesAtOnceWhenWorkIsAlreadyQueued()
    {
        MudWorld world = new();
        world.EnqueueAction(() => { });

        Task queued = world.WaitForActionAsync();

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

    [Fact]
    public void AddArea_RegistersEveryPrototypeKind()
    {
        MudWorld world = new();
        world.AddArea(MakeArea(1000, 1009));

        Assert.Single(world.Areas);
        Assert.Equal(10, world.Rooms.Count);
        Assert.True(world.TryGetRoom(1005, out Room room));
        Assert.Equal(1005, room.Vnum);
        Assert.Same(world.Areas[0], room.Area);
        Assert.True(world.TryGetMobilePrototype(1005, out MobileData mobile));
        Assert.Equal(1005, mobile.Vnum);
        Assert.True(world.TryGetObjectPrototype(1005, out ObjectData prototype));
        Assert.Equal(1005, prototype.Vnum);
        Assert.Empty(world.Diagnostics);
    }

    [Fact]
    public void TryGet_ReturnsFalseForUnknownVnums()
    {
        MudWorld world = new();

        Assert.False(world.TryGetRoom(42, out _));
        Assert.False(world.TryGetMobilePrototype(42, out _));
        Assert.False(world.TryGetObjectPrototype(42, out _));
        Assert.Null(world.GetRoom(42));
        Assert.Null(world.GetMobilePrototype(42));
        Assert.Null(world.GetObjectPrototype(42));
    }

    [Fact]
    public void AddArea_RecordsDuplicateVnumsAndKeepsTheFirstDefinition()
    {
        MudWorld world = new();
        world.AddArea(MakeArea(1000, 1001));
        world.AddArea(MakeArea(1001, 1002));

        Assert.Equal(3, world.Diagnostics.Count);
        Assert.Equal(1001, world.GetRoom(1001)?.Vnum);
        Assert.Same(world.Areas[0].Rooms[1], world.GetRoom(1001)?.Prototype);
    }

    [Fact]
    public void GetAreaForVnum_FindsTheCoveringRange()
    {
        MudWorld world = new();
        world.AddArea(MakeArea(1000, 1009));
        world.AddArea(MakeArea(2000, 2009));

        Assert.Same(world.Areas[0], world.GetAreaForVnum(1005));
        Assert.Same(world.Areas[1], world.GetAreaForVnum(2009));
        Assert.Null(world.GetAreaForVnum(1500));
    }

    [Fact]
    public void FollowersOf_ScansTheCharacterList()
    {
        MudWorld world = new();
        Character leader = new(1, "leader");
        Character first = new(2, "first") { Leader = leader };
        Character second = new(3, "second");
        Character third = new(4, "third") { Leader = leader };
        world.AddCharacter(leader);
        world.AddCharacter(first);
        world.AddCharacter(second);
        world.AddCharacter(third);

        Assert.Equal(["first", "third"], world.FollowersOf(leader).Select(c => c.Name));
        Assert.Empty(world.FollowersOf(second));

        Assert.True(world.RemoveCharacter(second));
        Assert.False(world.RemoveCharacter(second));
    }

    [Fact]
    public void NewCharacterId_IsUniqueAndIncreasing()
    {
        MudWorld world = new();

        long first = world.NewCharacterId();
        long second = world.NewCharacterId();

        Assert.Equal(1, first);
        Assert.Equal(2, second);
    }

    private static Area MakeArea(int minVnum, int maxVnum)
    {
        AreaHeader header = new()
        {
            FileName = $"test{minVnum}.are",
            Name = $"Test {minVnum}",
            MinVnum = minVnum,
            MaxVnum = maxVnum,
        };

        Area area = new(header);

        for (int vnum = minVnum; vnum <= maxVnum; vnum++)
        {
            area.Rooms.Add(new RoomData { Vnum = vnum, Name = "A room", Description = "" });
            area.Mobiles.Add(new MobileData
            {
                Vnum = vnum,
                PlayerName = "mob",
                ShortDescription = "a mob",
                LongDescription = "A mob stands here.",
                Description = "",
            });
            area.Objects.Add(new ObjectData
            {
                Vnum = vnum,
                Name = "obj",
                ShortDescription = "an object",
                Description = "",
            });
        }

        return area;
    }
}
