using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The four door verbs: <c>open</c>, <c>close</c>, <c>lock</c>, and <c>unlock</c>.
/// </summary>
/// <remarks>
/// <para>
/// Every verb has an object half and a room half, and the room half has two sides, so most
/// cases assert on <see cref="Exit.Flags"/> in both rooms as well as on the line the actor read.
/// </para>
/// <para>
/// The key vnum convention matters here: a ROT area writes <c>-1</c> for a door with no lock, and
/// the verbs answer <c>It can't be locked.</c> for one. A container instead carries its key in
/// <c>value[2]</c> and a portal in <c>value[4]</c>.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class DoorCommandTests
{
    private const int KeyVnum = 7777;

    [Fact]
    public void Open_AClosedDoor_OpensBothSidesAndTellsTheRoom()
    {
        Fixture f = Setup(ExitFlags.IsDoor | ExitFlags.Closed, ExitFlags.IsDoor | ExitFlags.Closed);

        string text = f.Run("open n");

        Assert.Contains("Ok.", text, StringComparison.Ordinal);
        Assert.Contains("Actor opens the door.", f.Sink.TextFor(f.Bystander), StringComparison.Ordinal);
        Assert.Equal(ExitFlags.IsDoor, f.North.Flags);
        Assert.Equal(ExitFlags.IsDoor, f.Back.Flags);
    }

    [Fact]
    public void Open_TellsTheFarSide()
    {
        Fixture f = Setup(ExitFlags.IsDoor | ExitFlags.Closed, ExitFlags.IsDoor | ExitFlags.Closed);

        f.Run("open n");

        Assert.Contains("The door opens.", f.Sink.TextFor(f.Innocent), StringComparison.Ordinal);
    }

    [Fact]
    public void Open_ByKeyword_Works()
    {
        Fixture f = Setup(ExitFlags.IsDoor | ExitFlags.Closed, ExitFlags.IsDoor | ExitFlags.Closed, keywords: "gate");

        f.Run("open gate");

        Assert.Equal(ExitFlags.IsDoor, f.North.Flags);
    }

    [Fact]
    public void Open_AMatchingDoorWithNoClosedBit_SaysItIsAlreadyOpen()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor);

        Assert.Contains(
            "It's already open.",
            f.Run("open n"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Open_ALockedDoor_SaysItIsLocked()
    {
        Fixture f = Setup(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked, ExitFlags.IsDoor);

        Assert.Contains("It's locked.", f.Run("open n"), StringComparison.Ordinal);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked, f.North.Flags);
    }

    [Fact]
    public void Open_ADirectionWithNoExit_SaysThereIsNoDoor()
    {
        Fixture f = Setup(ExitFlags.IsDoor | ExitFlags.Closed, ExitFlags.IsDoor | ExitFlags.Closed);

        Assert.Contains(
            "I see no door east here.",
            f.Run("open east"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Open_AWordThatIsNotHere_SaysSo()
    {
        Fixture f = Setup(ExitFlags.IsDoor | ExitFlags.Closed, ExitFlags.IsDoor | ExitFlags.Closed);

        Assert.Contains("I see no frog here.", f.Run("open frog"), StringComparison.Ordinal);
    }

    [Fact]
    public void Open_APlainPassage_Refuses()
    {
        Fixture f = Setup(ExitFlags.None, ExitFlags.None);

        Assert.Contains("You can't do that.", f.Run("open n"), StringComparison.Ordinal);
    }

    [Fact]
    public void Open_WithNoArgument_AsksWhat()
    {
        Fixture f = Setup(ExitFlags.IsDoor | ExitFlags.Closed, ExitFlags.IsDoor | ExitFlags.Closed);

        Assert.Contains("Open what?", f.Run("open"), StringComparison.Ordinal);
    }

    [Fact]
    public void Close_AnOpenDoor_ClosesBothSides()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor);

        string text = f.Run("close n");

        Assert.Contains("Ok.", text, StringComparison.Ordinal);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed, f.North.Flags);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed, f.Back.Flags);
        Assert.Contains("The door closes.", f.Sink.TextFor(f.Innocent), StringComparison.Ordinal);
    }

    [Fact]
    public void Close_AClosedDoor_SaysItIsAlreadyClosed()
    {
        Fixture f = Setup(ExitFlags.IsDoor | ExitFlags.Closed, ExitFlags.IsDoor | ExitFlags.Closed);

        Assert.Contains(
            "It's already closed.",
            f.Run("close n"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Lock_WithTheKey_LocksBothSides()
    {
        Fixture f = Setup(
            ExitFlags.IsDoor | ExitFlags.Closed,
            ExitFlags.IsDoor | ExitFlags.Closed,
            key: KeyVnum);

        f.CarryKey();

        string text = f.Run("lock n");

        Assert.Contains("*Click*", text, StringComparison.Ordinal);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked, f.North.Flags);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked, f.Back.Flags);
        Assert.Contains("Actor locks the door.", f.Sink.TextFor(f.Bystander), StringComparison.Ordinal);
    }

    [Fact]
    public void Lock_WithoutTheKey_LacksIt()
    {
        Fixture f = Setup(
            ExitFlags.IsDoor | ExitFlags.Closed,
            ExitFlags.IsDoor | ExitFlags.Closed,
            key: KeyVnum);

        Assert.Contains("You lack the key.", f.Run("lock n"), StringComparison.Ordinal);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed, f.North.Flags);
    }

    [Fact]
    public void Lock_ADoorWithNoLock_CannotBeLocked()
    {
        Fixture f = Setup(
            ExitFlags.IsDoor | ExitFlags.Closed,
            ExitFlags.IsDoor | ExitFlags.Closed,
            key: -1);

        f.CarryKey();

        Assert.Contains("It can't be locked.", f.Run("lock n"), StringComparison.Ordinal);
    }

    [Fact]
    public void Lock_AnOpenDoor_SaysItIsNotClosed()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor, key: KeyVnum);

        f.CarryKey();

        Assert.Contains("It's not closed.", f.Run("lock n"), StringComparison.Ordinal);
    }

    [Fact]
    public void Lock_ALockedDoor_SaysItIsAlreadyLocked()
    {
        Fixture f = Setup(
            ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked,
            ExitFlags.IsDoor | ExitFlags.Closed,
            key: KeyVnum);

        f.CarryKey();

        Assert.Contains("It's already locked.", f.Run("lock n"), StringComparison.Ordinal);
    }

    [Fact]
    public void Unlock_WithTheKey_UnlocksBothSides()
    {
        Fixture f = Setup(
            ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked,
            ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked,
            key: KeyVnum);

        f.CarryKey();

        Assert.Contains("*Click*", f.Run("unlock n"), StringComparison.Ordinal);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed, f.North.Flags);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed, f.Back.Flags);
    }

    [Fact]
    public void Unlock_AnUnlockedDoor_SaysItIsAlreadyUnlocked()
    {
        Fixture f = Setup(
            ExitFlags.IsDoor | ExitFlags.Closed,
            ExitFlags.IsDoor | ExitFlags.Closed,
            key: KeyVnum);

        f.CarryKey();

        Assert.Contains("It's already unlocked.", f.Run("unlock n"), StringComparison.Ordinal);
    }

    [Fact]
    public void Unlock_WithoutTheKey_LacksIt()
    {
        Fixture f = Setup(
            ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked,
            ExitFlags.IsDoor | ExitFlags.Closed,
            key: KeyVnum);

        Assert.Contains("You lack the key.", f.Run("unlock n"), StringComparison.Ordinal);
    }

    [Fact]
    public void Open_AClosedSack_OpensIt()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor);
        GameObject sack = f.Place(Container(4601, "sack", ContainerFlags.Closeable | ContainerFlags.Closed));

        string text = f.Run("open sack");

        Assert.Contains("You open a sack.", text, StringComparison.Ordinal);
        Assert.Contains("Actor opens a sack.", f.Sink.TextFor(f.Bystander), StringComparison.Ordinal);
        Assert.Equal(ContainerFlags.Closeable, sack.Value[1]);
    }

    [Fact]
    public void Open_ASackThatIsOpen_SaysItIsAlreadyOpen()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor);

        f.Place(Container(4602, "sack", ContainerFlags.Closeable));

        Assert.Contains("It's already open.", f.Run("open sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Open_ASackWithoutALid_Refuses()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor);

        f.Place(Container(4603, "sack", ContainerFlags.Closed));

        Assert.Contains("You can't do that.", f.Run("open sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Open_SomethingThatIsNotAContainer_Refuses()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor);

        f.Place(new ObjectData
        {
            Vnum = 4604,
            Name = "sword",
            ShortDescription = "a sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take,
            Value = [0, 1, 6, 0, 0],
        });

        Assert.Contains("That's not a container.", f.Run("open sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Close_AnOpenSack_ClosesIt()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor);
        GameObject sack = f.Place(Container(4605, "sack", ContainerFlags.Closeable));

        f.Run("close sack");

        Assert.Equal(ContainerFlags.Closeable | ContainerFlags.Closed, sack.Value[1]);
    }

    [Fact]
    public void Lock_AClosedSackWithTheKey_LocksIt()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor, key: KeyVnum);

        f.CarryKey();
        GameObject sack = f.Place(
            Container(4606, "sack", ContainerFlags.Closeable | ContainerFlags.Closed, key: KeyVnum));

        Assert.Contains("You lock a sack.", f.Run("lock sack"), StringComparison.Ordinal);
        Assert.Equal(
            ContainerFlags.Closeable | ContainerFlags.Closed | ContainerFlags.Locked,
            sack.Value[1]);
    }

    [Fact]
    public void Lock_AClosedSackWithoutTheKey_LacksIt()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor, key: KeyVnum);

        f.Place(Container(4607, "sack", ContainerFlags.Closeable | ContainerFlags.Closed, key: KeyVnum));

        Assert.Contains("You lack the key.", f.Run("lock sack"), StringComparison.Ordinal);
    }

    [Fact]
    public void Unlock_ALockedSackWithTheKey_OpensTheLock()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor, key: KeyVnum);

        f.CarryKey();
        GameObject sack = f.Place(
            Container(
                4608,
                "sack",
                ContainerFlags.Closeable | ContainerFlags.Closed | ContainerFlags.Locked,
                key: KeyVnum));

        f.Run("unlock sack");

        Assert.Equal(ContainerFlags.Closeable | ContainerFlags.Closed, sack.Value[1]);
    }

    [Fact]
    public void Close_APortalThatMayNotClose_Refuses()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor);
        GameObject portal = f.Place(Portal(4701, "gate", ExitFlags.IsDoor | ExitFlags.NoClose));

        Assert.Contains("You can't do that.", f.Run("close gate"), StringComparison.Ordinal);
        Assert.Equal((int)(ExitFlags.IsDoor | ExitFlags.NoClose), portal.Value[1]);
    }

    [Fact]
    public void Open_AClosedPortal_OpensIt()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor);
        GameObject portal = f.Place(Portal(4702, "gate", ExitFlags.IsDoor | ExitFlags.Closed));

        f.Run("open gate");

        Assert.Equal((int)ExitFlags.IsDoor, portal.Value[1]);
    }

    [Fact]
    public void Lock_AClosedPortalWithTheKey_LocksIt()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor, key: KeyVnum);

        f.CarryKey();
        GameObject portal = f.Place(
            Portal(4703, "gate", ExitFlags.IsDoor | ExitFlags.Closed, key: KeyVnum));

        f.Run("lock gate");

        Assert.Equal((int)(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked), portal.Value[1]);
    }

    [Fact]
    public void Lock_APortalThatMayNotClose_Refuses()
    {
        Fixture f = Setup(ExitFlags.IsDoor, ExitFlags.IsDoor, key: KeyVnum);

        f.CarryKey();
        f.Place(Portal(4704, "gate", ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.NoClose, KeyVnum));

        Assert.Contains("You can't do that.", f.Run("lock gate"), StringComparison.Ordinal);
    }

    private static Fixture Setup(
        ExitFlags north,
        ExitFlags back,
        int key = 0,
        string keywords = "door")
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Gate Room"),
            CommandFixtures.CreateRoomData(3002, "The Far Room"));

        Room here = world.GetRoom(3001)!;
        Room there = world.GetRoom(3002)!;

        CommandFixtures.Link(here, Directions.North, there, keywords, north, key);
        CommandFixtures.Link(there, Directions.South, here, keywords, back, key);

        Character actor = CommandFixtures.CreatePlayer(world, "Actor", here);
        Character bystander = CommandFixtures.CreatePlayer(world, "Bystander", here);
        Character innocent = CommandFixtures.CreatePlayer(world, "Innocent", there);

        return new Fixture(world, actor, bystander, innocent, here, there);
    }

    private static ObjectData Container(int vnum, string name, int bits, int key = 0) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.Container,
            WearFlags = WearFlags.Take,
            Value = [100, bits, key, 100, 100],
        };

    private static ObjectData Portal(int vnum, string name, ExitFlags bits, int key = 0) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.Portal,
            WearFlags = WearFlags.Take,
            Value = [3, (int)bits, 0, 3002, key],
        };

    private sealed class Fixture(
        MudWorld world,
        Character actor,
        Character bystander,
        Character innocent,
        Room here,
        Room there)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Character Bystander { get; } = bystander;

        public Character Innocent { get; } = innocent;

        public RecordingSink Sink { get; } = new();

        public Exit North => Here.Exits[Directions.North]!;

        public Exit Back => There.Exits[Directions.South]!;

        public Room Here { get; } = here;

        public Room There { get; } = there;

        public GameObject Place(ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            Here.AddObject(item);

            return item;
        }

        /// <summary>Puts the matching key in the actor's pack.</summary>
        /// <returns>The key object.</returns>
        public GameObject CarryKey()
        {
            GameObject key = new(new ObjectData
            {
                Vnum = KeyVnum,
                Name = "key",
                ShortDescription = "a brass key",
                Description = "",
                ItemType = ItemTypes.Key,
                WearFlags = WearFlags.Take,
                Value = [0, 0, 0, 0, 0],
            });

            World.AddGameObject(key);
            Actor.AddCarried(key);

            return key;
        }

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink);
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
