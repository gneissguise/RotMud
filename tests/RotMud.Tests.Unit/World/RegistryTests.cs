using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// <see cref="MudWorld"/>'s content registries: the lists a boot fills and the character ids it hands
/// out, which the <c>WorldRegistry</c> partial owns.
/// </summary>
/// <remarks>
/// Insertion order is the order a case reads, so a list never depends on a hash. The follower scan
/// and the id counter live here rather than with the vnum indexes because both are about the
/// character list rather than about a lookup.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class RegistryTests
{
    [Fact]
    public void AddArea_RegistersEveryPrototypeKind()
    {
        MudWorld world = new();
        world.AddArea(TestAreaBuilder.CreateRange(1000, 1009));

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
}
