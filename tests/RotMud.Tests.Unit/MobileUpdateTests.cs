using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Mobiles;
using RotMud.Core.Money;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobileUpdateTests
{
    /// <summary>A generator that answers from a script, so each rule can be aimed at.</summary>
    private sealed class ScriptedRandom : Random
    {
        private readonly Queue<int> _values;

        public ScriptedRandom(params int[] values) => _values = new Queue<int>(values);

        public override int Next(int maxValue) => _values.Count > 0 ? _values.Dequeue() % maxValue : 0;

        public override int Next(int minValue, int maxValue) =>
            _values.Count > 0 ? minValue + (_values.Dequeue() % (maxValue - minValue)) : minValue;
    }

    private static MobileData Prototype(ActFlags act = ActFlags.IsNpc) =>
        new()
        {
            Vnum = 3100,
            PlayerName = "guard",
            ShortDescription = "the guard",
            LongDescription = "A guard stands here.",
            Description = "",
            Level = 10,
            Act = act,
            StartPosition = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

    private static (MudWorld World, Room Room, Character Mobile) Setup(ActFlags act = ActFlags.IsNpc, int extraRoom = 3002)
    {
        MudWorld world = new();
        Area area = new(new AreaHeader
        {
            FileName = "test.are",
            Name = "Test",
            MinVnum = 3000,
            MaxVnum = 3999,
        })
        {
            Rooms =
            [
                CommandFixtures.CreateRoomData(3001),
                CommandFixtures.CreateRoomData(extraRoom == 3002 ? 3002 : extraRoom),
            ],
            Mobiles = [Prototype(act)],
        };

        world.AddArea(area);

        Room room = world.GetRoom(3001)!;
        Character mobile = Character.FromPrototype(world.GetMobilePrototype(3100)!, world.NewCharacterId(), new Random(2026));
        world.AddCharacter(mobile);
        room.AddCharacter(mobile);

        return (world, room, mobile);
    }

    [Fact]
    public void IsActive_SkipsPlayersSleepersAndCharmedMobiles()
    {
        (MudWorld world, Room room, Character mobile) = Setup();

        Assert.True(MobileUpdate.IsActive(mobile));

        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);
        Assert.False(MobileUpdate.IsActive(player));

        mobile.Position = Positions.Sleeping;
        Assert.False(MobileUpdate.IsActive(mobile));

        mobile.Position = Positions.Standing;
        mobile.AffectedBy |= AffectedBy.Charm;
        Assert.False(MobileUpdate.IsActive(mobile));

        mobile.AffectedBy = AffectedBy.None;
        room.Area!.IsEmpty = true;
        Assert.False(MobileUpdate.IsActive(mobile));

        mobile.Act |= ActFlags.UpdateAlways;
        Assert.True(MobileUpdate.IsActive(mobile));
    }

    [Fact]
    public void ChooseWanderDoor_ASentinelNeverMoves()
    {
        (MudWorld world, Room room, Character mobile) = Setup(ActFlags.IsNpc | ActFlags.Sentinel);
        CommandFixtures.Link(room, Directions.North, world.GetRoom(3002)!);

        // The scripted roll would move an ordinary mobile, so only the flag can be why it
        // stays put.
        Assert.Equal(-1, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(0, 0)));
    }

    [Fact]
    public void ChooseWanderDoor_MovesOnlyOneTimeInEight()
    {
        (MudWorld world, Room room, Character mobile) = Setup();
        CommandFixtures.Link(room, Directions.North, world.GetRoom(3002)!);

        // number_bits(3) must be zero: anything else keeps the mobile where it is.
        Assert.Equal(-1, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(1)));

        // Then number_bits(5) picks the door, and 6 and up are not standard directions.
        Assert.Equal(-1, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(0, 6)));
        Assert.Equal(Directions.North, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(0, 0)));
    }

    [Fact]
    public void ChooseWanderDoor_RefusesClosedDoorsAndNoMobRooms()
    {
        (MudWorld world, Room room, Character mobile) = Setup();
        Room destination = world.GetRoom(3002)!;
        CommandFixtures.Link(room, Directions.North, destination, "gate", ExitFlags.IsDoor | ExitFlags.Closed);

        Assert.Equal(-1, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(0, 0)));

        room.Exits[Directions.North]!.Flags = ExitFlags.None;
        destination.Flags |= RoomFlags.NoMob;

        Assert.Equal(-1, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(0, 0)));
    }

    [Fact]
    public void ChooseWanderDoor_HonoursStayAreaOutdoorsAndIndoors()
    {
        (MudWorld world, Room room, Character mobile) = Setup(ActFlags.IsNpc | ActFlags.StayArea);
        Room outside = world.GetRoom(3002)!;
        CommandFixtures.Link(room, Directions.North, outside);

        MudWorld neighbours = new();
        neighbours.AddArea(room.Area!);
        neighbours.AddArea(new Area(new AreaHeader
        {
            FileName = "other.are",
            Name = "Other",
            MinVnum = 8000,
            MaxVnum = 8999,
        })
        {
            Rooms = [CommandFixtures.CreateRoomData(8001)],
        });

        // The destination sits in another area, so a stay-area mobile refuses it.
        outside.Area = neighbours.GetRoom(8001)!.Area;
        Assert.Equal(-1, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(0, 0)));

        outside.Area = room.Area;
        mobile.Act = ActFlags.IsNpc | ActFlags.Outdoors;
        outside.Flags |= RoomFlags.Indoors;
        Assert.Equal(-1, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(0, 0)));

        mobile.Act = ActFlags.IsNpc | ActFlags.Indoors;
        outside.Flags &= ~RoomFlags.Indoors;
        Assert.Equal(-1, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(0, 0)));

        outside.Flags |= RoomFlags.Indoors;
        Assert.Equal(Directions.North, MobileUpdate.ChooseWanderDoor(mobile, new ScriptedRandom(0, 0)));
    }

    [Fact]
    public void ChooseScavengeTarget_TakesTheMostValuableObject()
    {
        (MudWorld world, Room room, Character mobile) = Setup(ActFlags.IsNpc | ActFlags.Scavenger);

        GameObject cheap = Spawn(world, room, 3200, cost: 5, takeable: true);
        GameObject rich = Spawn(world, room, 3201, cost: 500, takeable: true);
        Spawn(world, room, 3202, cost: 9000, takeable: false);

        GameObject? chosen = MobileUpdate.ChooseScavengeTarget(mobile, new ScriptedRandom(0));

        Assert.Same(rich, chosen);
        Assert.NotSame(cheap, chosen);
    }

    [Fact]
    public void ChooseScavengeTarget_WithoutTheFlagOrTheRoll_TakesNothing()
    {
        (MudWorld world, Room room, Character mobile) = Setup();
        Spawn(world, room, 3200, cost: 500, takeable: true);

        Assert.Null(MobileUpdate.ChooseScavengeTarget(mobile, new ScriptedRandom(0)));

        mobile.Act |= ActFlags.Scavenger;

        // number_bits(6) must be zero, so any other value means no scavenging.
        Assert.Null(MobileUpdate.ChooseScavengeTarget(mobile, new ScriptedRandom(1)));
        Assert.NotNull(MobileUpdate.ChooseScavengeTarget(mobile, new ScriptedRandom(0)));
    }

    [Fact]
    public void TopUpPurse_PaysAKeeperWhoIsUnderHisPrototypeWealth()
    {
        (MudWorld world, Room room, Character mobile) = Setup();
        Keep(world, mobile, wealth: 500_000);

        // Draws of ten and five: 500,000 * 10 / 5,000,000 platinum, and * 5 / 50,000 gold, so
        // the two figures stay below a hundred and survive as they were drawn.
        Assert.True(MobileUpdate.TopUpPurse(mobile, world, new ScriptedRandom(9, 4)));

        Assert.Equal(1, mobile.Currency.Platinum);
        Assert.Equal(50, mobile.Currency.Gold);
        Assert.Equal(0, mobile.Currency.Silver);
    }

    [Fact]
    public void TopUpPurse_KeepsTheSourcesTwoDivisors()
    {
        (MudWorld world, Room room, Character mobile) = Setup();
        Keep(world, mobile, wealth: 10_000_000);

        // Two draws of twenty: 200,000,000 split by 5,000,000 and by 50,000. The gold carries
        // into platinum on the way in, so the total is the figure that pins both divisors.
        Assert.True(MobileUpdate.TopUpPurse(mobile, world, new ScriptedRandom(19, 19)));
        Assert.Equal(800_000, mobile.Currency.TotalSilver);
    }

    [Fact]
    public void TopUpPurse_StopsAtThePrototypeWealth()
    {
        (MudWorld world, Room room, Character mobile) = Setup();
        Keep(world, mobile, wealth: 1_000_000);

        // The limit is platinum * 100 + gold, which is 1,000,000 in gold here.
        mobile.Currency = new Currency(10_000, 0, 0);

        Assert.False(MobileUpdate.TopUpPurse(mobile, world, new ScriptedRandom(19, 19)));
        Assert.Equal(new Currency(10_000, 0, 0), mobile.Currency);

        // One gold under the limit and the keeper is paid again: a draw of one buys twenty gold.
        mobile.Currency = new Currency(0, 999_999, 0);

        Assert.True(MobileUpdate.TopUpPurse(mobile, world, new ScriptedRandom(0, 0)));
        Assert.Equal(10_000, mobile.Currency.Platinum);
        Assert.Equal(19, mobile.Currency.Gold);
    }

    [Fact]
    public void TopUpPurse_CountsPlatinumAndGoldAndIgnoresSilver()
    {
        (MudWorld world, Room room, Character mobile) = Setup();
        Keep(world, mobile, wealth: 5_000_000);

        // Ten million silver is a hundred thousand gold, yet the source's test reads only the
        // platinum and gold fields, so a keeper holding it is still paid.
        mobile.Currency = new Currency(0, 0, 10_000_000);

        Assert.True(MobileUpdate.TopUpPurse(mobile, world, new ScriptedRandom(0, 0)));
        Assert.Equal(10_020_000, mobile.Currency.TotalSilver);
    }

    [Fact]
    public void TopUpPurse_SkipsAMobileWithNoShop()
    {
        (MudWorld world, Room room, Character mobile) = Setup();
        mobile.Prototype!.Wealth = 5_000_000;

        Assert.False(MobileUpdate.TopUpPurse(mobile, world, new ScriptedRandom(19, 19)));
        Assert.Equal(Currency.Zero, mobile.Currency);
    }

    [Fact]
    public void TopUpPurse_SkipsAPlayer()
    {
        (MudWorld world, Room room, Character mobile) = Setup();
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);

        Assert.False(MobileUpdate.TopUpPurse(player, world, new ScriptedRandom(19, 19)));
        Assert.Equal(Currency.Zero, player.Currency);
    }

    /// <summary>Turns the fixture's mobile into a shopkeeper whose prototype holds a wealth.</summary>
    private static void Keep(MudWorld world, Character mobile, long wealth)
    {
        mobile.Prototype!.Wealth = wealth;
        world.AddShop(world.Areas[0], new ShopData { Keeper = mobile.Prototype.Vnum });
    }

    private static GameObject Spawn(MudWorld world, Room room, int vnum, int cost, bool takeable)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = vnum,
            Name = "item",
            ShortDescription = "an item",
            Description = "",
            Cost = cost,
            WearFlags = takeable ? WearFlags.Take : WearFlags.None,
            Weight = 1,
        });

        world.AddGameObject(item);
        room.AddObject(item);
        return item;
    }
}
