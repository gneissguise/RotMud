using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>pick</c>, the <c>do_pick</c> port.
/// </summary>
/// <remarks>
/// Two things make these cases deterministic. The lag is charged before any refusal, so a failing
/// pick can be told apart from no pick at all by <see cref="Character.Wait"/>. And the skill roll
/// is a plain percentage against the learned value, so a character who has learned nothing fails
/// on any roll while one at a hundred passes on the scripted roll of one.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PickCommandTests
{
    private static readonly int PickLock = SkillTable.Lookup("pick lock");

    [Fact]
    public void Pick_AClosedLockedSack_UnlocksIt()
    {
        Fixture f = Setup(learned: 100);
        GameObject sack = f.Place(
            Container(5401, "sack", ContainerFlags.Closeable | ContainerFlags.Closed | ContainerFlags.Locked));

        string text = f.Run("pick sack");

        Assert.Contains("You pick the lock on a sack.", text, StringComparison.Ordinal);
        Assert.Equal(ContainerFlags.Closeable | ContainerFlags.Closed, sack.Value[1]);
    }

    [Fact]
    public void Pick_WhenTheRollFails_SaysSo()
    {
        Fixture f = Setup(learned: 0);
        GameObject sack = f.Place(
            Container(5402, "sack", ContainerFlags.Closeable | ContainerFlags.Closed | ContainerFlags.Locked));

        Assert.Contains("You failed.", f.Run("pick sack"), StringComparison.Ordinal);
        Assert.Equal(
            ContainerFlags.Closeable | ContainerFlags.Closed | ContainerFlags.Locked,
            sack.Value[1]);
    }

    [Fact]
    public void Pick_ChargesTheLagBeforeItRefuses()
    {
        Fixture f = Setup(learned: 0);

        f.Run("pick nothing");

        Assert.True(f.Actor.Wait >= SkillTable.BeatsOf(PickLock));
    }

    [Fact]
    public void Pick_WithNoArgument_AsksWhat()
    {
        Fixture f = Setup(learned: 100);

        Assert.Contains("Pick what?", f.Run("pick"), StringComparison.Ordinal);
    }

    [Fact]
    public void Pick_AnUnlockedSack_SaysItIsAlreadyUnlocked()
    {
        Fixture f = Setup(learned: 100);
        f.Place(Container(5403, "sack", ContainerFlags.Closeable | ContainerFlags.Closed));

        Assert.Contains("It's already unlocked.", f.Run("pick sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Pick_AnOpenSack_SaysItIsNotClosed()
    {
        Fixture f = Setup(learned: 100);
        f.Place(Container(5404, "sack", ContainerFlags.Closeable));

        Assert.Contains("It's not closed.", f.Run("pick sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Pick_APickproofSack_Fails()
    {
        Fixture f = Setup(learned: 100);
        f.Place(Container(
            5405,
            "sack",
            ContainerFlags.Closeable | ContainerFlags.Closed | ContainerFlags.Locked | ContainerFlags.Pickproof));

        Assert.Contains("You failed.", f.Run("pick sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Pick_ALockedDoor_UnlocksBothSides()
    {
        Fixture f = Setup(learned: 100);

        f.CloseAndLockNorth();

        string text = f.Run("pick n");

        Assert.Contains("*Click*", text, StringComparison.Ordinal);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed, f.North.Flags);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed, f.Back.Flags);
        Assert.Contains("Actor picks the door.", f.Sink.TextFor(f.Bystander), StringComparison.Ordinal);
    }

    [Fact]
    public void Pick_APickproofDoor_Fails()
    {
        Fixture f = Setup(learned: 100);

        f.North.Flags = ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked | ExitFlags.PickProof;

        Assert.Contains("You failed.", f.Run("pick n"), StringComparison.Ordinal);
    }

    [Fact]
    public void Pick_AnImmortalIgnoresAPickproofDoor()
    {
        Fixture f = Setup(learned: 100, immortal: true);

        f.North.Flags = ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked | ExitFlags.PickProof;

        f.Run("pick n");

        // Only the lock comes off; the pickproof bit stays, because the source clears one bit.
        Assert.Equal(
            ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.PickProof,
            f.North.Flags);
    }

    [Fact]
    public void Pick_ADoorWithNoLock_Refuses()
    {
        Fixture f = Setup(learned: 100, key: -1);

        f.CloseAndLockNorth();

        Assert.Contains("It can't be picked.", f.Run("pick n"), StringComparison.Ordinal);
    }

    [Fact]
    public void Pick_WithAGuardWatching_Refuses()
    {
        Fixture f = Setup(learned: 100);
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Actor.InRoom!);

        guard.Level = f.Actor.Level + 10;

        f.CloseAndLockNorth();

        Assert.Contains(
            "The guard is standing too close to the lock.",
            f.Run("pick n"),
            StringComparison.Ordinal);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked, f.North.Flags);
    }

    [Fact]
    public void Pick_APortal_UnlocksIt()
    {
        Fixture f = Setup(learned: 100);
        GameObject portal = f.Place(new ObjectData
        {
            Vnum = 5406,
            Name = "gate",
            ShortDescription = "a gate",
            Description = "",
            ItemType = ItemTypes.Portal,
            WearFlags = WearFlags.Take,
            Value = [3, (int)(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked), 0, 3002, 7777],
        });

        f.Run("pick gate");

        Assert.Equal((int)(ExitFlags.IsDoor | ExitFlags.Closed), portal.Value[1]);
    }

    [Fact]
    public void Pick_SomethingThatIsNotAContainer_Refuses()
    {
        Fixture f = Setup(learned: 100);
        f.Place(new ObjectData
        {
            Vnum = 5407,
            Name = "sword",
            ShortDescription = "a sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take,
            Value = [0, 1, 6, 0, 0],
        });

        Assert.Contains("That's not a container.", f.Run("pick sword"), StringComparison.Ordinal);
    }

    private static Fixture Setup(int learned, bool immortal = false, int key = 7777)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));

        Room here = world.GetRoom(3001)!;
        Room there = world.GetRoom(3002)!;

        CommandFixtures.Link(here, Directions.North, there, "door", ExitFlags.IsDoor, key);
        CommandFixtures.Link(there, Directions.South, here, "door", ExitFlags.IsDoor, key);

        Character actor = CommandFixtures.CreatePlayer(
            world,
            "Actor",
            here,
            immortal ? Levels.Immortal : 20);

        // A thief, because pick lock is level ten for one and a hundred and two for a mage, and a
        // class that cannot learn a skill at its level reads as zero however much it has learned.
        actor.Class = 2;
        actor.SetLearned(PickLock, learned);

        Character bystander = CommandFixtures.CreatePlayer(world, "Bystander", here);

        return new Fixture(world, actor, bystander, here, there);
    }

    private static ObjectData Container(int vnum, string name, int bits) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.Container,
            WearFlags = WearFlags.Take,
            Value = [100, bits, 7777, 100, 100],
        };

    private sealed class Fixture(
        MudWorld world,
        Character actor,
        Character bystander,
        Room here,
        Room there)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Character Bystander { get; } = bystander;

        public Room Here { get; } = here;

        public Room There { get; } = there;

        public RecordingSink Sink { get; } = new();

        public Exit North => Here.Exits[Directions.North]!;

        public Exit Back => There.Exits[Directions.South]!;

        /// <summary>Shuts and locks the north door on both sides.</summary>
        public void CloseAndLockNorth()
        {
            North.Flags = ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked;
            Back.Flags = ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked;
        }

        public GameObject Place(ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            Here.AddObject(item);

            return item;
        }

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
