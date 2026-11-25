using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// <see cref="MudWorld"/>'s vnum lookups: the <c>WorldIndexes</c> partial that replaces the source's
/// hash tables, including what it does with a corpus that defines a vnum twice.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class IndexTests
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
        world.AddArea(TestAreaBuilder.CreateRange(1000, 1001));
        world.AddArea(TestAreaBuilder.CreateRange(1001, 1002));

        Assert.Equal(3, world.Diagnostics.Count);
        Assert.Equal(1001, world.GetRoom(1001)?.Vnum);
        Assert.Same(world.Areas[0].Rooms[1], world.GetRoom(1001)?.Prototype);
    }

    [Fact]
    public void GetAreaForVnum_FindsTheCoveringRange()
    {
        MudWorld world = new();
        world.AddArea(TestAreaBuilder.CreateRange(1000, 1009));
        world.AddArea(TestAreaBuilder.CreateRange(2000, 2009));

        Assert.Same(world.Areas[0], world.GetAreaForVnum(1005));
        Assert.Same(world.Areas[1], world.GetAreaForVnum(2009));
        Assert.Null(world.GetAreaForVnum(1500));
    }
}
