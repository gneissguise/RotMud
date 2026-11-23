using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobileUpdateHandlerTests
{
    private static MobileData Prototype(ActFlags act) =>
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

    private static (MudWorld World, Character Mobile, RecordingSink Sink) Setup(ActFlags act)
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
            Rooms = [CommandFixtures.CreateRoomData(3001), CommandFixtures.CreateRoomData(3002)],
            Mobiles = [Prototype(act)],
        };

        world.AddArea(area);
        CommandFixtures.Link(world.GetRoom(3001)!, Directions.North, world.GetRoom(3002)!);

        Character mobile = Character.FromPrototype(world.GetMobilePrototype(3100)!, world.NewCharacterId(), new Random(2026));
        world.AddCharacter(mobile);
        world.GetRoom(3001)!.AddCharacter(mobile);

        return (world, mobile, new RecordingSink());
    }

    [Fact]
    public void Execute_WalksAMobileThroughAnOpenExit()
    {
        (MudWorld world, Character mobile, RecordingSink sink) = Setup(ActFlags.IsNpc);
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", world.GetRoom(3001)!);

        // Zero on both rolls passes the one-in-eight wander check and picks door north.
        MobileUpdateHandler handler = new(world, sink, new ScriptedRandom(0));

        handler.Execute();

        // It ended up in one of the two rooms, and the room it left saw it go.
        bool inCorridor = ReferenceEquals(mobile.InRoom, world.GetRoom(3001))
            || ReferenceEquals(mobile.InRoom, world.GetRoom(3002));

        Assert.True(inCorridor);

        // The departure line only reaches the room, so a bystander is what proves it was said.
        Assert.Contains("guard leaves north", sink.TextFor(bystander), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_LeavesASentinelWhereItStands()
    {
        (MudWorld world, Character mobile, RecordingSink sink) = Setup(ActFlags.IsNpc | ActFlags.Sentinel);

        // The same scripted roll that moves an ordinary mobile.
        MobileUpdateHandler handler = new(world, sink, new ScriptedRandom(0));

        for (int pulse = 0; pulse < 8; pulse++)
        {
            handler.Execute();
        }

        Assert.Same(mobile, world.GetRoom(3001)!.People);
        Assert.Equal("", sink.Text);
    }

    [Fact]
    public void Execute_PaysASittingKeeperBeforeTheStandingGate()
    {
        (MudWorld world, Character mobile, RecordingSink sink) = Setup(ActFlags.IsNpc);

        mobile.Prototype!.Wealth = 5_000_000;
        world.AddShop(world.Areas[0], new ShopData { Keeper = mobile.Prototype.Vnum });
        mobile.Position = Positions.Sitting;

        // Zero on both draws, so one platinum and a hundred gold, which carries up to two
        // platinum on the way into the purse.
        new MobileUpdateHandler(world, sink, new ScriptedRandom(0)).Execute();

        Assert.Equal(20_000, mobile.Currency.TotalSilver);

        // The same keeper is never standing, so it earns its money and never wanders.
        Assert.Same(mobile, world.GetRoom(3001)!.People);
    }

    [Fact]
    public void Execute_IgnoresPlayers()
    {
        (MudWorld world, Character _, RecordingSink sink) = Setup(ActFlags.IsNpc);
        Character player = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3002)!);
        MobileUpdateHandler handler = new(world, sink, new ScriptedRandom(0));

        for (int pulse = 0; pulse < 8; pulse++)
        {
            handler.Execute();
        }

        Assert.Equal(3002, player.InRoom?.Vnum);

        bool present = false;

        for (Character? occupant = player.InRoom!.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            present |= ReferenceEquals(occupant, player);
        }

        Assert.True(present, "the player is still standing where they were");
    }
}
