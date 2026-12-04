using System.Runtime.CompilerServices;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// The inline fixed-size arrays Phase 16.6 introduced: the five object values and the twelve
/// room exits. These pin the layout, the bounded copy, and the value equality that replaces
/// the old heap arrays.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FixedArraySetTests
{
    [Fact]
    public void ObjectValueSet_CopiesOnlyTheFiveSlotsAndLeavesThePrototypeAlone()
    {
        int[] prototype = [1, 2, 3, 4, 5, 6];

        ObjectValueSet set = new(prototype);

        Assert.Equal(5, set.Length);
        Assert.Equal(5 * sizeof(int), Unsafe.SizeOf<ObjectValueSet>());
        Assert.Equal([1, 2, 3, 4, 5], set.AsSpan().ToArray());
        Assert.Equal([1, 2, 3, 4, 5], (int[])set);

        set[0] = 99;
        prototype[1] = 88;

        Assert.Equal(99, set[0]);
        Assert.Equal(2, set[1]);
        Assert.Equal(88, prototype[1]);
    }

    [Fact]
    public void ObjectValueSet_EqualityComparesEverySlot()
    {
        ObjectValueSet first = new([1, 2, 3, 4, 5]);
        ObjectValueSet same = new([1, 2, 3, 4, 5]);
        ObjectValueSet different = new([1, 2, 3, 4, 6]);

        Assert.True(first == same);
        Assert.True(first.Equals((object)same));
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.True(first != different);
    }

    [Fact]
    public void ExitSet_HoldsTwelveDirectionsAndComparesBySlot()
    {
        Exit north = new(new DoorData
        {
            Direction = Directions.North,
            Keywords = "north",
            Description = "A north door.",
        });
        Exit down = new(new DoorData
        {
            Direction = Directions.Down,
            Keywords = "down",
            Description = "A down door.",
        });
        ExitSet exits = default;

        exits[Directions.North] = north;
        exits[Directions.Down] = down;

        Assert.Equal(12, exits.Length);
        Assert.Equal(12 * IntPtr.Size, Unsafe.SizeOf<ExitSet>());
        Assert.Same(north, exits[Directions.North]);
        Assert.Null(exits[Directions.South]);
        Assert.Same(down, exits[Directions.Down]);

        ExitSet copy = exits;

        Assert.True(exits == copy);
        Assert.True(exits.Equals((object)copy));
        Assert.Equal(exits.GetHashCode(), copy.GetHashCode());

        copy[Directions.North] = null;

        Assert.True(exits != copy);
        Assert.NotNull(exits[Directions.North]);
        Assert.Null(copy[Directions.North]);

        Exit?[] rows = exits;
        Assert.Same(north, rows[Directions.North]);
        Assert.Same(down, rows[Directions.Down]);
    }

    [Fact]
    public void GameObject_CopiesThePrototypeValuesAndRoomStartsWithNoExits()
    {
        ObjectData prototype = new()
        {
            Vnum = 4200,
            Name = "sword",
            ShortDescription = "a sword",
            Description = "A sword lies here.",
            Value = [1, 2, 3, 4, 5],
        };
        GameObject item = new(prototype);

        item.Value[0] = 9;

        Assert.Equal(9, item.Value[0]);
        Assert.Equal(1, prototype.Value[0]);
        Assert.Equal(5, item.Value.Length);

        Room room = new(new RoomData
        {
            Vnum = 4201,
            Name = "Room",
            Description = "",
        });

        Assert.Equal(12, room.Exits.Length);

        foreach (Exit? exit in room.Exits)
        {
            Assert.Null(exit);
        }
    }
}
