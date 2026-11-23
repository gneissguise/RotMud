using RotMud.Commands.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The body part <c>death_cry</c> leaves on the floor, and what it is worth to a character who
/// later tries to eat it.
/// </summary>
/// <remarks>
/// The roll is scripted to two of sixteen, which picks the guts from the body cry table, so the
/// part is always the same object. A body carrying the poison form poisons the part, and a body
/// that is not edible at all turns it into trash, the only place in the port that reclassifies
/// an object's item type on its instance.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class DeathCryTests
{
    [Fact]
    public void ADeathCryFromAPoisonousBodyPoisonsThePart()
    {
        MudWorld world = World(out Room room);
        Character snake = Mobile(world, room, "snake", FormFlags.Poison | FormFlags.Edible);

        new Fight(world, new RecordingSink(), new ScriptedRandom(2)).DeathCry(snake);

        GameObject guts = Part(room);

        Assert.Equal(ItemTypes.Food, guts.ItemType);
        Assert.Equal(1, guts.Value[3]);
    }

    [Fact]
    public void ADeathCryFromAnInedibleBodyLeavesTrash()
    {
        MudWorld world = World(out Room room);
        Character golem = Mobile(world, room, "golem", FormFlags.Sentient | FormFlags.Biped);

        new Fight(world, new RecordingSink(), new ScriptedRandom(2)).DeathCry(golem);

        GameObject guts = Part(room);

        Assert.Equal(ItemTypes.Trash, guts.ItemType);
        Assert.Equal(0, guts.Value[3]);
        Assert.Contains("golem", guts.ShortDescription, StringComparison.Ordinal);
    }

    private static Character Mobile(MudWorld world, Room room, string name, FormFlags form)
    {
        Character mobile = CommandFixtures.CreateMobile(world, name, "the " + name, room);

        mobile.Form = form;
        mobile.Parts = PartFlags.Guts;

        return mobile;
    }

    private static GameObject Part(Room room)
    {
        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            if (item.Vnum == ObjectVnums.Guts)
            {
                return item;
            }
        }

        Assert.Fail("the death cry dropped no body part");
        throw new InvalidOperationException();
    }

    private static MudWorld World(out Room room)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        room = world.GetRoom(3001)!;

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = ObjectVnums.Guts,
            Name = "guts entrails",
            ShortDescription = "%s's guts",
            Description = "A pile of guts lies here.",
            ItemType = ItemTypes.Food,
            WearFlags = WearFlags.Take,
            Weight = 1,
            Value = [0, 0, 0, 0, 0],
        });

        return world;
    }
}
