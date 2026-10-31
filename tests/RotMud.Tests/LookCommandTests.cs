using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests;

public class LookCommandTests
{
    private static string RunLookDirect(MudWorld world, Character character)
    {
        RecordingSink sink = new();
        CommandContext context = new(character, world, sink);
        LookCommand.Execute(context, "");
        return sink.Text;
    }

    /// <summary>Runs one look and returns only what that line wrote.</summary>
    /// <param name="world">World to look in.</param>
    /// <param name="character">Character looking.</param>
    /// <param name="line">Command line.</param>
    /// <returns>Text written by the line.</returns>
    private static string RunLook(MudWorld world, Character character, string line)
    {
        RecordingSink sink = new();
        CommandContext context = new(character, world, sink);
        new Interpreter().Execute(context, line);
        return sink.Text;
    }

    private static (MudWorld World, Character Character, Room Room, Room North) Setup(
        RoomFlags flags = RoomFlags.None)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Square", "A wide square.\n\r", Sectors.City, flags),
            CommandFixtures.CreateRoomData(3002, "The Street", "A narrow street.\n\r"));

        Room room = world.GetRoom(3001)!;
        Room north = world.GetRoom(3002)!;
        Character character = CommandFixtures.CreatePlayer(world, "Tester", room);
        character.Act = (ActFlags)((ulong)character.Act | (ulong)PlayerFlags.AutoExit);

        return (world, character, room, north);
    }

    [Fact]
    public void BareLookShowsTheRoomNameDescriptionAndExits()
    {
        (MudWorld world, Character character, Room room, Room north) = Setup();
        CommandFixtures.Link(room, 0, north);

        string text = CommandFixtures.Run(world, character, "look");

        Assert.Contains("The Square", text, StringComparison.Ordinal);
        Assert.Contains("A wide square.", text, StringComparison.Ordinal);
        Assert.Contains("[Exits: north]", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ExitLineSkipsClosedDoors()
    {
        (MudWorld world, Character character, Room room, Room north) = Setup();
        CommandFixtures.Link(room, 0, north);
        CommandFixtures.Link(room, 1, north, "gate", ExitFlags.IsDoor | ExitFlags.Closed);

        string text = CommandFixtures.Run(world, character, "look");

        Assert.Contains("[Exits: north]", text, StringComparison.Ordinal);
        Assert.DoesNotContain("east", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookAutoOmitsTheDescriptionWhenBrief()
    {
        (MudWorld world, Character character, Room room, Room north) = Setup();
        CommandFixtures.Link(room, 0, north);
        character.Comm |= CommFlags.Brief;

        string text = CommandFixtures.Run(world, character, "look auto");

        Assert.Contains("The Square", text, StringComparison.Ordinal);
        Assert.DoesNotContain("A wide square.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookNorthShowsTheDoorDescriptionAndOpenNotice()
    {
        (MudWorld world, Character character, Room room, Room north) = Setup();
        room.Exits[0] = new Exit(new DoorData
        {
            Direction = 0,
            Keywords = "gate",
            Description = "A dark passage.",
            ExitInfo = ExitFlags.IsDoor,
        })
        {
            ToRoom = north,
        };

        string text = CommandFixtures.Run(world, character, "look n");

        Assert.Contains("A dark passage.", text, StringComparison.Ordinal);
        Assert.Contains("The gate is open.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookNorthReportsAClosedDoor()
    {
        (MudWorld world, Character character, Room room, Room north) = Setup();
        room.Exits[0] = new Exit(new DoorData
        {
            Direction = 0,
            Keywords = "gate",
            Description = "",
            ExitInfo = ExitFlags.IsDoor | ExitFlags.Closed,
        })
        {
            ToRoom = north,
        };

        string text = CommandFixtures.Run(world, character, "look n");

        Assert.Contains("Nothing special there.", text, StringComparison.Ordinal);
        Assert.Contains("The gate is closed.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookNorthWithoutAnExitSaysNothingSpecial()
    {
        (MudWorld world, Character character, _, _) = Setup();

        Assert.Contains(
            "Nothing special there.",
            CommandFixtures.Run(world, character, "look north"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void LookAtAMobileShowsItsDescriptionAndCondition()
    {
        (MudWorld world, Character character, Room room, _) = Setup();
        Character guard = CommandFixtures.CreateMobile(world, "guard city", "the city guard", room);
        guard.Description = "A tall guard.\n\r";

        string text = CommandFixtures.Run(world, character, "look guard");

        Assert.Contains("A tall guard.", text, StringComparison.Ordinal);
        Assert.Contains("is in excellent condition.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookAtSelfShowsTheRoom()
    {
        (MudWorld world, Character character, _, _) = Setup();

        Assert.Contains("The Square", CommandFixtures.Run(world, character, "look self"), StringComparison.Ordinal);
    }

    [Fact]
    public void LookAtSomethingAbsentSaysYouDoNotSeeThatHere()
    {
        (MudWorld world, Character character, _, _) = Setup();

        Assert.Equal(
            "You do not see that here.\n",
            CommandFixtures.Run(world, character, "look womble"));
    }

    [Fact]
    public void LookInAsksForATarget()
    {
        (MudWorld world, Character character, _, _) = Setup();

        Assert.Equal("Look in what?\n", CommandFixtures.Run(world, character, "look in"));
    }

    [Fact]
    public void DarkRoomIsPitchBlack()
    {
        (MudWorld world, Character character, _, _) = Setup(RoomFlags.Dark);

        Assert.Contains(
            "It is pitch black ... ",
            CommandFixtures.Run(world, character, "look"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void HolylightSeesThroughTheDark()
    {
        (MudWorld world, Character character, _, _) = Setup(RoomFlags.Dark);
        character.Act = (ActFlags)((ulong)character.Act | (ulong)PlayerFlags.HolyLight);

        Assert.Contains("The Square", CommandFixtures.Run(world, character, "look"), StringComparison.Ordinal);
    }

    [Fact]
    public void BlindPlayerCannotSee()
    {
        (MudWorld world, Character character, _, _) = Setup();
        character.AffectedBy |= AffectedBy.Blind;

        Assert.Equal("You can't see a thing!\n", CommandFixtures.Run(world, character, "look"));
    }

    [Fact]
    public void ImmortalWithHolylightSeesTheRoomVnum()
    {
        (MudWorld world, Character character, _, _) = Setup();
        character.Level = Levels.Immortal;
        character.Act = (ActFlags)((ulong)character.Act | (ulong)PlayerFlags.HolyLight);

        Assert.Contains("[Room 3001]", CommandFixtures.Run(world, character, "look"), StringComparison.Ordinal);
    }

    [Fact]
    public void RoomContentsAreListed()
    {
        (MudWorld world, Character character, Room room, _) = Setup();

        GameObject lamp = new(new ObjectData
        {
            Vnum = 3100,
            Name = "lamp brass",
            ShortDescription = "a brass lamp",
            Description = "A dented brass lamp.\n\r",
        });

        world.AddGameObject(lamp);
        room.AddObject(lamp);

        Assert.Contains("a brass lamp", CommandFixtures.Run(world, character, "look"), StringComparison.Ordinal);
    }

    [Fact]
    public void LookAtAnObjectShowsItsDescription()
    {
        (MudWorld world, Character character, Room room, _) = Setup();

        GameObject lamp = new(new ObjectData
        {
            Vnum = 3100,
            Name = "lamp brass",
            ShortDescription = "a brass lamp",
            Description = "A dented brass lamp.\n\r",
        });

        world.AddGameObject(lamp);
        room.AddObject(lamp);

        Assert.Contains(
            "A dented brass lamp.",
            CommandFixtures.Run(world, character, "look lamp"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void LookAtAnExtraDescriptionPrintsItsText()
    {
        (MudWorld world, Character character, Room room, _) = Setup();

        GameObject sign = new(new ObjectData
        {
            Vnum = 1118,
            Name = "sign quest",
            ShortDescription = "a floating sign",
            Description = "A sign is floating in the air.\n\r",
        });

        sign.ExtraDescriptions.Add(new ExtraDescription
        {
            Keywords = "sign",
            Description = "Mind the gap.\n\r",
        });

        world.AddGameObject(sign);
        room.AddObject(sign);

        Assert.Equal("Mind the gap.\n\r", RunLook(world, character, "look sign"));

        // The object's own description is still reachable by a keyword it alone matches.
        Assert.Contains(
            "A sign is floating in the air.",
            RunLook(world, character, "look quest"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void LookAtAPrototypeExtraDescriptionPrintsItsText()
    {
        (MudWorld world, Character character, Room room, _) = Setup();

        GameObject wall = new(new ObjectData
        {
            Vnum = 3110,
            Name = "wall stone",
            ShortDescription = "a stone wall",
            Description = "The wall is plain.\n\r",
            ExtraDescriptions =
            [
                new ExtraDescription { Keywords = "carving", Description = "Old runes.\n\r" },
            ],
        });

        world.AddGameObject(wall);
        room.AddObject(wall);

        Assert.Equal("Old runes.\n\r", RunLook(world, character, "look carving"));
    }

    [Fact]
    public void LookAtARoomExtraDescriptionPrintsItsText()
    {
        MudWorld world = CommandFixtures.CreateWorld(new RoomData
        {
            Vnum = 3001,
            Name = "The Test Room",
            Description = "A plain room.\n\r",
            ExtraDescriptions =
            [
                new ExtraDescription { Keywords = "mural", Description = "Faded paint.\n\r" },
            ],
        });

        Room room = world.GetRoom(3001)!;
        Character character = CommandFixtures.CreatePlayer(world, "Viewer", room);

        Assert.Equal("Faded paint.\n\r", RunLook(world, character, "look mural"));
    }

    [Fact]
    public void SleepingCharacterCannotLook()
    {
        (MudWorld world, Character character, _, _) = Setup();
        character.Position = Positions.Sleeping;

        // interpret refuses look below POS_RESTING before do_look is entered, so
        // the guard inside do_look is exercised directly here.
        Assert.Equal(
            "You can't see anything, you're sleeping!\n",
            RunLookDirect(world, character));
    }

    [Fact]
    public void StunnedCharacterSeesStars()
    {
        (MudWorld world, Character character, _, _) = Setup();
        character.Position = Positions.Stunned;

        Assert.Equal(
            "You can't see anything but stars!\n",
            RunLookDirect(world, character));
    }
}
