using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Resets;
using RotMud.IO.Area;

namespace RotMud.Tests.Unit;

/// <summary>
/// The tail of <c>move_char</c> (<c>act_move.c:290</c>) and of <c>enter_exit</c>: the charmed
/// companion that stands up and follows through the same door, the aggressive mobile held
/// outside a law room, and the guard that stops a circular move dragging anyone.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FollowerMovementTests
{
    [Fact]
    public void Move_DragsACharmedFollowerThroughTheDoor()
    {
        (MudWorld world, Character leader, Character pet, Room from, Room to) = Corridor();

        RecordingSink sink = Run(world, leader, "north");

        Assert.Same(to, pet.InRoom);
        Assert.Contains("You follow Hero.", sink.TextFor(pet));
        Assert.DoesNotContain("You follow", sink.TextFor(leader));
        _ = from;
    }

    [Fact]
    public void Move_StandsASleepingFollowerUpFirst()
    {
        (MudWorld world, Character leader, Character pet, _, Room to) = Corridor();

        pet.Position = Positions.Sleeping;
        pet.DefaultPosition = Positions.Sleeping;

        RecordingSink sink = Run(world, leader, "north");

        Assert.Same(to, pet.InRoom);
        Assert.Equal(Positions.Standing, pet.Position);
        Assert.Contains("You wake and stand up.", sink.TextFor(pet));
        Assert.Contains("You follow Hero.", sink.TextFor(pet));
    }

    [Fact]
    public void Move_LeavesAnUncharmedSleeperBehind()
    {
        (MudWorld world, Character leader, Character pet, Room from, Room to) = Corridor();

        // A follower that is neither charmed nor awake never stands, so it never follows.
        pet.AffectedBy &= ~AffectedBy.Charm;
        pet.Position = Positions.Sleeping;

        Run(world, leader, "north");

        Assert.Same(to, leader.InRoom);
        Assert.Same(from, pet.InRoom);
        Assert.Equal(Positions.Sleeping, pet.Position);
    }

    [Fact]
    public void Move_LeavesAnotherMastersFollowerBehind()
    {
        (MudWorld world, Character leader, Character pet, Room from, Room to) = Corridor();
        Character other = CommandFixtures.CreatePlayer(world, "Other", from);

        pet.Master = other;

        Run(world, leader, "north");

        Assert.Same(to, leader.InRoom);
        Assert.Same(from, pet.InRoom);
    }

    [Fact]
    public void Move_LeavesAFollowerThatCannotSeeTheDestination()
    {
        (MudWorld world, Character leader, Character pet, Room from, Room to) = Corridor(
            toFlags: RoomFlags.HeroesOnly);

        // The mover is a hero, the pet is not, so the pet cannot see where the exit leads.
        leader.Level = Levels.Hero;

        Run(world, leader, "north");

        Assert.Same(to, leader.InRoom);
        Assert.Same(from, pet.InRoom);
    }

    [Fact]
    public void Move_LeavesAnAggressiveFollowerOutsideALawRoom()
    {
        (MudWorld world, Character leader, Character pet, Room from, Room to) = Corridor(
            toFlags: RoomFlags.Law);

        pet.Act |= ActFlags.Aggressive;

        RecordingSink sink = Run(world, leader, "north");

        Assert.Same(to, leader.InRoom);
        Assert.Same(from, pet.InRoom);
        Assert.Contains("You can't bring a puppy into the city.", sink.TextFor(leader));
        Assert.Contains("You aren't allowed in the city.", sink.TextFor(pet));
        Assert.DoesNotContain("You follow", sink.TextFor(pet));
    }

    [Fact]
    public void Move_DragsAFollowersOwnFollower()
    {
        (MudWorld world, Character leader, Character pet, _, Room to) = Corridor();
        Character second = CommandFixtures.CreateMobile(world, "pup", "a pup", pet.InRoom!);

        second.Master = pet;
        second.AffectedBy |= AffectedBy.Charm;

        Run(world, leader, "north");

        Assert.Same(to, pet.InRoom);
        Assert.Same(to, second.InRoom);
    }

    [Fact]
    public void Move_IgnoresACircularMove()
    {
        (MudWorld world, Character leader, Character pet, Room from, _) = Corridor();

        // The source's "no circular follows" guard: an exit back into its own room.
        CommandFixtures.Link(from, 0, from);

        RecordingSink sink = Run(world, leader, "north");

        Assert.Same(from, leader.InRoom);
        Assert.Same(from, pet.InRoom);
        Assert.DoesNotContain("You follow", sink.TextFor(pet));
    }

    [Fact]
    public void Enter_DragsACharmedFollowerThroughTheGate()
    {
        (MudWorld world, Character leader, Character pet, Room from, Room to) = Corridor();

        Gate(world, from, to.Vnum, charges: 3);

        Run(world, leader, "enter gate");

        Assert.Same(to, leader.InRoom);
        Assert.Same(to, pet.InRoom);
    }

    [Fact]
    public void Enter_StandsASleepingFollowerUpFirst()
    {
        (MudWorld world, Character leader, Character pet, Room from, Room to) = Corridor();

        pet.Position = Positions.Sleeping;
        pet.DefaultPosition = Positions.Sleeping;
        Gate(world, from, to.Vnum, charges: 3);

        Run(world, leader, "enter gate");

        Assert.Same(to, pet.InRoom);
        Assert.Equal(Positions.Standing, pet.Position);
    }

    [Fact]
    public void Enter_LeavesAnAggressiveFollowerOutsideALawRoom()
    {
        (MudWorld world, Character leader, Character pet, Room from, Room to) = Corridor(
            toFlags: RoomFlags.Law);

        pet.Act |= ActFlags.Aggressive;
        Gate(world, from, to.Vnum, charges: 3);

        Run(world, leader, "enter gate");

        Assert.Same(to, leader.InRoom);
        Assert.Same(from, pet.InRoom);
    }

    [Fact]
    public void Corpus_ACharmedMobileFollowsThroughARealExit()
    {
        MudWorld world = CorpusWorld();

        foreach (Room room in world.Rooms)
        {
            for (int door = 0; door < 6; door++)
            {
                if (room.Exits[door] is not Exit exit
                    || exit.ToRoom is not Room destination
                    || (exit.Flags & ExitFlags.Closed) != 0
                    || ReferenceEquals(room, destination))
                {
                    continue;
                }

                Character leader = CommandFixtures.CreatePlayer(world, "Hero", room, level: 30);
                Character pet = CommandFixtures.CreateMobile(world, "puppy", "a puppy", room);
                ScriptedRandom random = new(1);

                leader.Vitals.Move = 100;
                pet.Master = leader;
                pet.AffectedBy |= AffectedBy.Charm;

                MovementCommands.Move(new CommandContext(leader, world, new RecordingSink(), random), door, quiet: false);

                Assert.Same(destination, leader.InRoom);
                Assert.Same(destination, pet.InRoom);
                return;
            }
        }

        throw new InvalidOperationException("No room in the corpus has an open exit.");
    }

    private static (MudWorld World, Character Leader, Character Pet, Room From, Room To) Corridor(
        RoomFlags toFlags = RoomFlags.None)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "Here", "Here.\n\r", Sectors.City),
            CommandFixtures.CreateRoomData(3002, "There", "There.\n\r", Sectors.City, toFlags));

        Room from = world.GetRoom(3001)!;
        Room to = world.GetRoom(3002)!;
        CommandFixtures.Link(from, 0, to, "gate");

        Character leader = CommandFixtures.CreatePlayer(world, "Hero", from, level: 30);
        Character pet = CommandFixtures.CreateMobile(world, "puppy", "a puppy", from);

        leader.Vitals.Move = 100;
        pet.Master = leader;
        pet.AffectedBy |= AffectedBy.Charm;

        return (world, leader, pet, from, to);
    }

    private static RecordingSink Run(MudWorld world, Character ch, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink, new ScriptedRandom(1)), line);

        return sink;
    }

    private static GameObject Gate(MudWorld world, Room room, int destination, int charges)
    {
        GameObject portal = new(new ObjectData
        {
            Vnum = ObjectVnums.Portal,
            Name = "gate portal",
            ShortDescription = "a shimmering gate",
            Description = "",
            ItemType = ItemTypes.Portal,
            WearFlags = WearFlags.Take,
            Level = 1,
            Value = [charges, 0, 0, destination],
        })
        {
            Level = 1,
        };

        world.AddGameObject(portal);
        portal.MoveToRoom(room);

        return portal;
    }

    private static MudWorld CorpusWorld()
    {
        MudWorld world = WorldAssembler.Assemble(AreaCorpusLoader.LoadDirectory(CorpusAreaDirectory()));
        Random random = new(1);

        foreach (Area area in world.Areas)
        {
            AreaReset.ResetArea(world, area, random);
        }

        return world;
    }

    private static string CorpusAreaDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "ROT1_4Src", "area");

            if (File.Exists(Path.Combine(candidate, "area.lst")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("ROT1_4Src/area/area.lst was not found.");
    }
}
