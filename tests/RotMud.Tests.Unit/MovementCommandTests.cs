using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MovementCommandTests
{
    private static (MudWorld World, Character Character, Room From, Room To) Setup(
        int fromSector = Sectors.City,
        int toSector = Sectors.City,
        ExitFlags flags = ExitFlags.None,
        string keywords = "gate",
        RoomFlags toFlags = RoomFlags.None)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "Here", "Here.\n\r", fromSector),
            CommandFixtures.CreateRoomData(3002, "There", "There.\n\r", toSector, toFlags));

        Room from = world.GetRoom(3001)!;
        Room to = world.GetRoom(3002)!;
        CommandFixtures.Link(from, 0, to, keywords, flags);

        Character character = CommandFixtures.CreatePlayer(world, "Tester", from);
        character.Vitals.Move = 100;
        return (world, character, from, to);
    }

    [Fact]
    public void MovingNorthArrivesAndLooks()
    {
        (MudWorld world, Character character, _, Room to) = Setup();

        string text = CommandFixtures.Run(world, character, "north");

        Assert.Same(to, character.InRoom);
        Assert.Contains("There", text, StringComparison.Ordinal);
    }

    [Fact]
    public void DepartureAndArrivalAreAnnouncedToTheRoom()
    {
        (MudWorld world, Character character, Room from, Room to) = Setup();
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", from);
        Character greeter = CommandFixtures.CreatePlayer(world, "Greeter", to);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(character, world, sink), "north");

        Assert.Contains("Tester leaves north.", sink.TextFor(watcher), StringComparison.Ordinal);
        Assert.Contains("Tester has arrived.", sink.TextFor(greeter), StringComparison.Ordinal);

        // The mover sees their own room, never the announcement about themselves.
        Assert.DoesNotContain("leaves north.", sink.TextFor(character), StringComparison.Ordinal);
        Assert.DoesNotContain("has arrived.", sink.TextFor(character), StringComparison.Ordinal);
    }

    [Fact]
    public void SneakingCharacterArrivesAndLeavesSilently()
    {
        (MudWorld world, Character character, Room from, Room to) = Setup();
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", from);
        Character greeter = CommandFixtures.CreatePlayer(world, "Greeter", to);
        character.AffectedBy |= AffectedBy.Sneak;

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(character, world, sink), "north");

        // Both lines carry the same three-part silence test in the source, so a sneaking
        // character neither leaves nor arrives aloud.
        Assert.Equal("", sink.TextFor(watcher));
        Assert.Equal("", sink.TextFor(greeter));
    }

    [Fact]
    public void AnInvisibilityLevelAboveHeroSilencesTheMove()
    {
        (MudWorld world, Character character, Room from, Room to) = Setup();
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", from);
        Character greeter = CommandFixtures.CreatePlayer(world, "Greeter", to);

        character.InvisLevel = Levels.Immortal;

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(character, world, sink), "north");

        Assert.Equal("", sink.TextFor(watcher));
        Assert.Equal("", sink.TextFor(greeter));
    }

    [Fact]
    public void AMobileWithASayDescriptionGreetsTheRoomItArrivesIn()
    {
        (MudWorld world, _, Room from, Room to) = Setup();
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", to);

        MobileData prototype = new()
        {
            Vnum = 3100,
            PlayerName = "merchant",
            ShortDescription = "the merchant",
            LongDescription = "A merchant stands here.",
            Description = "",
            SayDescription = "Welcome, traveller.",
            Act = ActFlags.IsNpc,
            StartPosition = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        Character merchant = Character.FromPrototype(prototype, world.NewCharacterId(), new Random(2026));

        world.AddCharacter(merchant);
        from.AddCharacter(merchant);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(merchant, world, sink), "north");

        Assert.Contains("Welcome, traveller.", sink.TextFor(watcher), StringComparison.Ordinal);
    }

    [Fact]
    public void MissingExitIsRefused()
    {
        (MudWorld world, Character character, Room from, _) = Setup();
        from.Exits[0] = null;

        Assert.Equal(
            "Alas, you cannot go that way.\n",
            CommandFixtures.Run(world, character, "north"));
        Assert.Same(from, character.InRoom);
    }

    [Fact]
    public void ClosedDoorIsRefused()
    {
        (MudWorld world, Character character, Room from, _) = Setup(flags: ExitFlags.IsDoor | ExitFlags.Closed);

        Assert.Equal("The gate is closed.\n", CommandFixtures.Run(world, character, "north"));
        Assert.Same(from, character.InRoom);
    }

    [Fact]
    public void PassDoorWalksThroughAClosedDoor()
    {
        (MudWorld world, Character character, _, Room to) = Setup(flags: ExitFlags.IsDoor | ExitFlags.Closed);
        character.AffectedBy |= AffectedBy.PassDoor;

        CommandFixtures.Run(world, character, "north");

        Assert.Same(to, character.InRoom);
    }

    [Fact]
    public void NoPassDefeatsPassDoor()
    {
        (MudWorld world, Character character, Room from, _) =
            Setup(flags: ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.NoPass);
        character.AffectedBy |= AffectedBy.PassDoor;

        CommandFixtures.Run(world, character, "north");

        Assert.Same(from, character.InRoom);
    }

    [Fact]
    public void ExhaustedCharacterIsRefused()
    {
        (MudWorld world, Character character, Room from, _) = Setup();
        character.Vitals.Move = 0;

        Assert.Equal("You are too exhausted.\n", CommandFixtures.Run(world, character, "north"));
        Assert.Same(from, character.InRoom);
    }

    [Fact]
    public void PrivateRoomIsRefused()
    {
        (MudWorld world, Character character, Room from, Room to) = Setup(toFlags: RoomFlags.Private);
        CommandFixtures.CreatePlayer(world, "First", to);
        CommandFixtures.CreatePlayer(world, "Second", to);

        Assert.Equal(
            "That room is private right now.\n",
            CommandFixtures.Run(world, character, "north"));
        Assert.Same(from, character.InRoom);
    }

    [Fact]
    public void ForeignGuildRoomIsRefused()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "Here", "Here.\n\r"),
            CommandFixtures.CreateRoomData(3018, "The Mage Guild", "The guild.\n\r"));

        Room from = world.GetRoom(3001)!;
        CommandFixtures.Link(from, 0, world.GetRoom(3018)!);

        Character character = CommandFixtures.CreatePlayer(world, "Tester", from);
        character.Class = 1; // cleric, not mage
        character.Vitals.Move = 100;

        Assert.Equal(
            "You aren't allowed in there.\n",
            CommandFixtures.Run(world, character, "north"));
    }

    [Fact]
    public void OwnGuildRoomIsAllowed()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "Here", "Here.\n\r"),
            CommandFixtures.CreateRoomData(3018, "The Mage Guild", "The guild.\n\r"));

        Room from = world.GetRoom(3001)!;
        Room guild = world.GetRoom(3018)!;
        CommandFixtures.Link(from, 0, guild);

        Character character = CommandFixtures.CreatePlayer(world, "Tester", from);
        character.Class = 0; // mage
        character.Vitals.Move = 100;

        CommandFixtures.Run(world, character, "north");

        Assert.Same(guild, character.InRoom);
    }

    [Fact]
    public void AirNeedsFlight()
    {
        (MudWorld world, Character character, Room from, _) = Setup(toSector: Sectors.Air);

        Assert.Equal("You can't fly.\n", CommandFixtures.Run(world, character, "north"));
        Assert.Same(from, character.InRoom);
    }

    [Fact]
    public void FlyingCrossesAir()
    {
        (MudWorld world, Character character, _, Room to) = Setup(toSector: Sectors.Air);
        character.AffectedBy |= AffectedBy.Flying;

        CommandFixtures.Run(world, character, "north");

        Assert.Same(to, character.InRoom);
    }

    [Fact]
    public void WaterNeedsABoat()
    {
        (MudWorld world, Character character, Room from, _) = Setup(toSector: Sectors.WaterNoSwim);

        Assert.Equal("You need a boat to go there.\n", CommandFixtures.Run(world, character, "north"));
        Assert.Same(from, character.InRoom);
    }

    [Fact]
    public void CarriedBoatCrossesWater()
    {
        (MudWorld world, Character character, _, Room to) = Setup(toSector: Sectors.WaterNoSwim);

        GameObject boat = new(new ObjectData
        {
            Vnum = 3100,
            Name = "boat",
            ShortDescription = "a small boat",
            Description = "A small boat.\n\r",
            ItemType = 22,
        });

        world.AddGameObject(boat);
        character.AddCarried(boat);

        CommandFixtures.Run(world, character, "north");

        Assert.Same(to, character.InRoom);
    }

    [Fact]
    public void MovementCostIsTheAverageOfBothSectors()
    {
        (MudWorld world, Character character, _, _) = Setup();

        CommandFixtures.Run(world, character, "north");

        // City is 2 movement points on each side, so the average is 2.
        Assert.Equal(98, character.Vitals.Move);
    }

    [Fact]
    public void HasteHalvesTheMovementCost()
    {
        (MudWorld world, Character character, _, _) = Setup();
        character.AffectedBy |= AffectedBy.Haste;

        CommandFixtures.Run(world, character, "north");

        Assert.Equal(99, character.Vitals.Move);
    }

    [Fact]
    public void SlowDoublesTheMovementCost()
    {
        (MudWorld world, Character character, _, _) = Setup();
        character.AffectedBy |= AffectedBy.Slow;

        CommandFixtures.Run(world, character, "north");

        Assert.Equal(96, character.Vitals.Move);
    }
}
