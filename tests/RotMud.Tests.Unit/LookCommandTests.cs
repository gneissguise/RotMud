using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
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
    public void LookAtSelfShowsTheCharacterSheet()
    {
        (MudWorld world, Character character, _, _) = Setup();
        character.Description = "A weathered adventurer.\n\r";

        string text = CommandFixtures.Run(world, character, "look self");

        Assert.Contains("A weathered adventurer.", text, StringComparison.Ordinal);
        Assert.Contains("is in excellent condition.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("The Square", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookAtOwnNameShowsTheCharacterSheet()
    {
        (MudWorld world, Character character, _, _) = Setup();
        character.Description = "A weathered adventurer.\n\r";

        Assert.Contains(
            "A weathered adventurer.",
            CommandFixtures.Run(world, character, "look Tester"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void LookAtSelf_AnnouncesTheLookToTheRoom()
    {
        (MudWorld world, Character character, Room room, _) = Setup();
        character.Sex = 1;
        CommandFixtures.CreatePlayer(world, "Watcher", room);

        Assert.Contains(
            "Tester looks at himself.",
            CommandFixtures.Run(world, character, "look self"),
            StringComparison.Ordinal);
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

        Assert.Contains("A dented brass lamp.", CommandFixtures.Run(world, character, "look"), StringComparison.Ordinal);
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
    public void LookAtTheSecondCarriedMapShowsThatMapsDescription()
    {
        // Three maps share the keyword and each carries its art in a prototype extra
        // description. A count must select the map, not the extra and then the keyword again.
        (MudWorld world, Character character, _, _) = Setup();

        CarriedMap(world, character, 3172, "a map of the city of Midgaard", "The city map.\n\r");
        CarriedMap(world, character, 3171, "a map of Western Thera", "The western map.\n\r");
        CarriedMap(world, character, 3169, "a map of Eastern Thera", "The eastern map.\n\r");

        // obj_to_char links at the head, so the maps read in the order they were added last.
        Assert.Equal("The eastern map.\n\r", RunLook(world, character, "look map"));
        Assert.Equal("The western map.\n\r", RunLook(world, character, "look 2.map"));
        Assert.Equal("The city map.\n\r", RunLook(world, character, "look 3.map"));
    }

    [Fact]
    public void LookAtTheSecondOfTwoGuardsShowsTheSecondOne()
    {
        (MudWorld world, Character character, Room room, _) = Setup();

        Character second = CommandFixtures.CreateMobile(world, "guard", "the second guard", room);
        Character first = CommandFixtures.CreateMobile(world, "guard", "the first guard", room);

        first.Description = "The first guard watches the gate.\n\r";
        second.Description = "The second guard watches the road.\n\r";

        string text = RunLook(world, character, "look 2.guard");

        Assert.Contains("The second guard watches the road.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("The first guard watches the gate.", text, StringComparison.Ordinal);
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

    [Fact]
    public void DarkRoomShowsTheEyesOfAnInfraredOccupant()
    {
        (MudWorld world, Character character, Room room, _) = Setup(RoomFlags.Dark);
        Character watcher = CommandFixtures.CreateMobile(world, "thing", "something unseen", room);
        watcher.AffectedBy |= AffectedBy.Infrared;

        string text = CommandFixtures.Run(world, character, "look");

        // The pitch-black branch is the only place an unseen watcher gives itself away.
        Assert.Contains("It is pitch black ... ", text, StringComparison.Ordinal);
        Assert.Contains("You see {Rglowing red{x eyes watching YOU!", text, StringComparison.Ordinal);
        Assert.DoesNotContain("something unseen", text, StringComparison.Ordinal);
    }

    [Fact]
    public void InfraredViewerSeesTheOccupantInsteadOfEyes()
    {
        (MudWorld world, Character character, Room room, _) = Setup(RoomFlags.Dark);
        Character watcher = CommandFixtures.CreateMobile(world, "thing", "something unseen", room);
        watcher.AffectedBy |= AffectedBy.Infrared;
        character.AffectedBy |= AffectedBy.Infrared;

        string text = CommandFixtures.Run(world, character, "look");

        // The source spares a viewer who can see in the dark inside can_see, not in the guard,
        // so the room is still described as pitch black and only the occupant is named.
        Assert.Contains("It is pitch black ... ", text, StringComparison.Ordinal);
        Assert.Contains("Something unseen", text, StringComparison.Ordinal);
        Assert.DoesNotContain("glowing red", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LitRoomSaysNothingForAnUnseenInfraredOccupant()
    {
        (MudWorld world, Character character, Room room, _) = Setup();
        Character watcher = CommandFixtures.CreateMobile(world, "thing", "something unseen", room);
        watcher.AffectedBy |= AffectedBy.Infrared;
        watcher.ShieldedBy |= ShieldFlags.Invisible;

        Assert.DoesNotContain(
            "glowing red",
            CommandFixtures.Run(world, character, "look"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void LookInADrinkContainerReportsHowFullItIs()
    {
        (MudWorld world, Character character, Room room, _) = Setup();
        Drink(world, room, capacity: 100, held: 20, liquid: 0);

        Assert.Equal(
            "It's less than half-filled with  a clear liquid.\n",
            CommandFixtures.Run(world, character, "look in flask"));
    }

    [Fact]
    public void HalfFullAndMostlyFullEachSayTheirOwnLine()
    {
        (MudWorld world, Character character, Room room, _) = Setup();
        GameObject flask = Drink(world, room, capacity: 100, held: 60, liquid: 1);

        Assert.Equal(
            "It's about half-filled with  a amber liquid.\n",
            CommandFixtures.Run(world, character, "look in flask"));

        flask.Value[1] = 90;

        Assert.Equal(
            "It's more than half-filled with  a amber liquid.\n",
            CommandFixtures.Run(world, character, "look in flask"));
    }

    [Fact]
    public void EmptyDrinkContainerSaysSo()
    {
        (MudWorld world, Character character, Room room, _) = Setup();
        Drink(world, room, capacity: 100, held: 0, liquid: 0);

        Assert.Equal("It is empty.\n", CommandFixtures.Run(world, character, "look in flask"));
    }

    [Fact]
    public void LookInAContainerAnnouncesWhatItHolds()
    {
        (MudWorld world, Character character, Room room, _) = Setup();
        GameObject chest = Container(world, room);
        chest.AddContent(Spawn(world, 3103, "a loaf of bread"));

        string text = CommandFixtures.Run(world, character, "look in chest");

        Assert.Contains("A chest holds:", text, StringComparison.Ordinal);
        Assert.Contains("a loaf of bread", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookIAcceptsTheContainerShortcuts()
    {
        (MudWorld world, Character character, Room room, _) = Setup();
        GameObject chest = Container(world, room);
        chest.AddContent(Spawn(world, 3103, "a loaf of bread"));

        // do_look reads "i", "in", and "on" as the same branch.
        Assert.Contains(
            "a loaf of bread",
            CommandFixtures.Run(world, character, "look i chest"),
            StringComparison.Ordinal);
        Assert.Contains(
            "a loaf of bread",
            CommandFixtures.Run(world, character, "look on chest"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ExamineADrinkContainerReachesTheSameLine()
    {
        (MudWorld world, Character character, Room room, _) = Setup();
        Drink(world, room, capacity: 100, held: 20, liquid: 0);

        // do_examine builds "in <name>" and runs the look again, so the branch is shared.
        Assert.Contains(
            "It's less than half-filled with  a clear liquid.",
            CommandFixtures.Run(world, character, "examine flask"),
            StringComparison.Ordinal);
    }

    /// <summary>Places a drink container on the floor.</summary>
    private static GameObject Drink(MudWorld world, Room room, int capacity, int held, int liquid)
    {
        GameObject flask = new(new ObjectData
        {
            Vnum = 3400,
            Name = "flask",
            ShortDescription = "a flask",
            Description = "A dented flask.\n\r",
            ItemType = ItemTypes.DrinkContainer,
            Value = [capacity, held, liquid, 0, 0],
            WearFlags = WearFlags.Take,
            Weight = 1,
        });

        world.AddGameObject(flask);
        room.AddObject(flask);
        return flask;
    }

    /// <summary>Places an open chest on the floor.</summary>
    private static GameObject Container(MudWorld world, Room room)
    {
        GameObject chest = new(new ObjectData
        {
            Vnum = 3401,
            Name = "chest",
            ShortDescription = "a chest",
            Description = "A banded chest.\n\r",
            ItemType = ItemTypes.Container,
            Value = [100, 0, 0, 0, 0],
            Weight = 10,
        });

        world.AddGameObject(chest);
        room.AddObject(chest);
        return chest;
    }

    /// <summary>Places a plain object on the floor.</summary>
    private static GameObject Spawn(MudWorld world, int vnum, string shortDescription)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = vnum,
            Name = "bread",
            ShortDescription = shortDescription,
            Description = "A loaf.\n\r",
            Weight = 1,
        });

        world.AddGameObject(item);
        return item;
    }

    /// <summary>Gives a character a map whose art lives on the prototype extra description.</summary>
    private static void CarriedMap(
        MudWorld world,
        Character character,
        int vnum,
        string shortDescription,
        string art)
    {
        GameObject map = new(new ObjectData
        {
            Vnum = vnum,
            Name = "map",
            ShortDescription = shortDescription,
            Description = "A rolled up map is here.\n\r",
            ExtraDescriptions =
            [
                new ExtraDescription { Keywords = "map", Description = art },
            ],
        });

        world.AddGameObject(map);
        character.AddCarried(map);
    }
}
