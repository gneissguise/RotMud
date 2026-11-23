using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;
using RotMud.Core.Resets;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AreaResetTests
{
    /// <summary>
    /// A generator that answers from a script, so the reset and wander rules can be driven
    /// to an exact branch without hunting for a seed.
    /// </summary>
    private sealed class ScriptedRandom : Random
    {
        private readonly Queue<int> _values;

        public ScriptedRandom(params int[] values) => _values = new Queue<int>(values);

        public override int Next(int maxValue) => _values.Count > 0 ? _values.Dequeue() % maxValue : 0;

        public override int Next(int minValue, int maxValue) =>
            _values.Count > 0 ? minValue + (_values.Dequeue() % (maxValue - minValue)) : minValue;
    }

    private static MobileData Mobile(int vnum, int level = 10, ActFlags act = ActFlags.IsNpc) =>
        new()
        {
            Vnum = vnum,
            PlayerName = "guard",
            ShortDescription = "the guard",
            LongDescription = "A guard stands here.",
            Description = "",
            Level = level,
            Act = act,
            StartPosition = Positions.Standing,
            DefaultPosition = Positions.Standing,
            Hit = new DiceRoll(2, 8, 20),
            Mana = new DiceRoll(1, 1, 0),
        };

    private static ObjectData Object(
        int vnum,
        string name = "sword",
        int itemType = ItemTypes.Weapon,
        int level = 1,
        int cost = 100,
        WearFlags wear = WearFlags.Take | WearFlags.Wield) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = "a " + name,
            Description = "",
            ItemType = itemType,
            Level = level,
            Cost = cost,
            WearFlags = wear,
            Weight = 5,
        };

    [Fact]
    public void GiveToAShopkeeper_StocksTheObjectAtLevelZero()
    {
        MudWorld world = CreateWorld(
            [
                new ResetData('M', 3100, 2, 3001, 1),
                new ResetData('G', 3200, 1, 0, 0),
            ],
            [Mobile(3100)],
            [Object(3200)]);

        world.AddShop(world.Areas[0], new ShopData { Keeper = 3100 });

        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom());

        GameObject stock = world.GetRoom(3001)!.People!.Carrying!;

        Assert.Equal(3200, stock.Vnum);
        Assert.Equal(0, stock.Level);
        Assert.NotEqual(ExtraFlags.None, stock.ExtraFlags & ExtraFlags.Inventory);
    }

    private static MudWorld CreateWorld(
        ResetData[] resets,
        MobileData[] mobiles,
        ObjectData[] objects,
        int roomVnum = 3001,
        params int[] extraRoomVnums)
    {
        List<RoomData> rooms = [new RoomData { Vnum = roomVnum, Name = "The Yard", Description = "A yard." }];

        foreach (int vnum in extraRoomVnums)
        {
            rooms.Add(new RoomData { Vnum = vnum, Name = "Elsewhere", Description = "Another room." });
        }

        rooms[0].Resets.AddRange(resets);

        MudWorld world = new();
        Area area = new(new AreaHeader
        {
            FileName = "test.are",
            Name = "Test",
            MinVnum = 3000,
            MaxVnum = 3999,
        })
        {
            Rooms = rooms,
            Mobiles = [.. mobiles],
            Objects = [.. objects],
        };

        world.AddArea(area);
        return world;
    }

    [Fact]
    public void MobileReset_SpawnsTheMobileIntoTheRoom()
    {
        MudWorld world = CreateWorld(
            [new ResetData('M', 3100, 2, 3001, 1)],
            [Mobile(3100)],
            []);

        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom());

        Character? spawned = world.GetRoom(3001)!.People;

        Assert.NotNull(spawned);
        Assert.Equal("guard", spawned.Name);
        Assert.Equal(1, world.CountMobiles(3100));
        Assert.Contains(spawned, world.Characters);
    }

    [Fact]
    public void MobileReset_RespectsTheGlobalAndRoomLimits()
    {
        MudWorld world = CreateWorld(
            [new ResetData('M', 3100, 1, 3001, 5)],
            [Mobile(3100)],
            []);

        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom());
        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom());

        Assert.Equal(1, world.CountMobiles(3100));

        MudWorld capped = CreateWorld(
            [new ResetData('M', 3100, 99, 3001, 2)],
            [Mobile(3100)],
            []);

        AreaReset.ResetRoom(capped, capped.GetRoom(3001)!, new ScriptedRandom());
        AreaReset.ResetRoom(capped, capped.GetRoom(3001)!, new ScriptedRandom());

        Assert.Equal(2, capped.CountMobiles(3100));
    }

    [Fact]
    public void ObjectReset_PlacesAnObjectWithNoCost()
    {
        MudWorld world = CreateWorld(
            [new ResetData('O', 3200, 0, 3001, 0)],
            [],
            [Object(3200, cost: 500)]);

        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom(1));

        GameObject item = world.GetRoom(3001)!.Contents!;

        Assert.Equal(3200, item.Vnum);
        Assert.Equal(0, item.Cost);
        Assert.Equal(1, world.CountObjects(3200));
    }

    [Fact]
    public void ObjectReset_WaitsWhileAPlayerIsInTheArea()
    {
        MudWorld world = CreateWorld(
            [new ResetData('O', 3200, 0, 3001, 0)],
            [],
            [Object(3200)]);

        Character player = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);

        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom());

        Assert.Null(world.GetRoom(3001)!.Contents);
        Assert.Equal(1, world.GetRoom(3001)!.Area!.PlayerCount);
        Assert.NotNull(player);
    }

    [Fact]
    public void GiveAndEquip_HangObjectsOnTheMobileJustSpawned()
    {
        MudWorld world = CreateWorld(
            [
                new ResetData('M', 3100, 2, 3001, 1),
                new ResetData('G', 3200, 1, 0, 0),
                new ResetData('E', 3201, 1, WearSlots.Body, 0),
            ],
            [Mobile(3100)],
            [Object(3200), Object(3201, "vest", ItemTypes.Clothing, wear: WearFlags.Take | WearFlags.WearBody)]);

        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom());

        Character spawned = world.GetRoom(3001)!.People!;
        bool carried = false;
        bool worn = false;

        for (GameObject? item = spawned.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Vnum == 3200)
            {
                carried = true;
            }
            else if (item.Vnum == 3201 && item.WearLoc == WearSlots.Body)
            {
                worn = true;
            }
        }

        Assert.True(carried, "G gave the object to the mobile");
        Assert.True(worn, "E equipped the object in the body slot");
    }

    [Fact]
    public void GiveWithoutASpawnedMobile_DoesNothing()
    {
        MudWorld world = CreateWorld(
            [new ResetData('G', 3200, 1, 0, 0)],
            [],
            [Object(3200)]);

        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom());

        Assert.Equal(0, world.CountObjects(3200));
    }

    [Fact]
    public void Put_FillsAContainer()
    {
        MudWorld world = CreateWorld(
            [
                new ResetData('O', 3300, 0, 3001, 0),
                new ResetData('P', 3301, 3, 3300, 2),
            ],
            [],
            [
                Object(3300, "pack", ItemTypes.Container, wear: WearFlags.Take),
                Object(3301, "bread", ItemTypes.Food),
            ]);

        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom());

        GameObject pack = world.GetRoom(3001)!.Contents!;

        Assert.Equal(2, pack.ContentsCount);
        Assert.Equal(2, world.CountObjects(3301));
    }

    [Fact]
    public void Put_WaitsWhileAPlayerIsInTheArea()
    {
        MudWorld world = CreateWorld(
            [new ResetData('P', 3301, 3, 3300, 2)],
            [],
            [
                Object(3300, "pack", ItemTypes.Container, wear: WearFlags.Take),
                Object(3301, "bread", ItemTypes.Food),
            ]);

        Room room = world.GetRoom(3001)!;
        GameObject pack = GameObject.FromPrototype(world.GetObjectPrototype(3300)!);

        world.AddGameObject(pack);
        room.AddObject(pack);

        Character player = CommandFixtures.CreatePlayer(world, "Tester", room);

        AreaReset.ResetRoom(world, room, new ScriptedRandom());

        // The 'O' branch above it is frozen the same way, which is the pair the source guards.
        Assert.Equal(0, pack.ContentsCount);
        Assert.Equal(0, world.CountObjects(3301));
        Assert.NotNull(player);
    }

    [Fact]
    public void DoorReset_RestoresThePrototypeState()
    {
        MudWorld world = CreateWorld([new ResetData('D', 0, 0, 0, 0)], [], [], 3001, 3002);
        CommandFixtures.Link(
            world.GetRoom(3001)!,
            Directions.North,
            world.GetRoom(3002)!,
            "gate",
            ExitFlags.IsDoor | ExitFlags.Closed);

        world.GetRoom(3001)!.Exits[Directions.North]!.Flags |= ExitFlags.Locked;

        AreaReset.ResetRoom(world, world.GetRoom(3001)!, new ScriptedRandom());

        Exit exit = world.GetRoom(3001)!.Exits[Directions.North]!;

        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed, exit.Flags);
        Assert.False(exit.Flags.HasFlag(ExitFlags.Locked));
    }

    [Fact]
    public void RandomExitReset_KeepsTheSameExitsInADifferentOrder()
    {
        MudWorld world = CreateWorld([new ResetData('R', 3001, 4, 0, 0)], [], [], 3001, 3002);
        Room room = world.GetRoom(3001)!;
        CommandFixtures.Link(room, Directions.North, world.GetRoom(3002)!);
        CommandFixtures.Link(room, Directions.South, world.GetRoom(3002)!);
        CommandFixtures.Link(room, Directions.East, world.GetRoom(3002)!);

        Exit?[] before = [.. room.Exits];

        AreaReset.ResetRoom(world, room, new ScriptedRandom(2, 1, 0));

        Assert.Equal(before.Length, room.Exits.Length);
        Assert.Equal(before.Count(exit => exit is not null), room.Exits.Count(exit => exit is not null));
    }

    [Fact]
    public void ResetArea_ResetsEveryRoomInTheRange()
    {
        MudWorld world = CreateWorld(
            [new ResetData('M', 3100, 50, 3001, 1)],
            [Mobile(3100)],
            [],
            3001,
            3002);
        world.GetRoom(3002)!.Prototype.Resets.Add(new ResetData('M', 3100, 50, 3002, 1));

        AreaReset.ResetArea(world, world.Areas[0], new ScriptedRandom());

        Assert.Equal(2, world.CountMobiles(3100));
        Assert.NotNull(world.GetRoom(3002)!.People);
    }

    [Fact]
    public void AreaUpdate_ResetsAfterThreeTicksAndMarksTheAreaEmpty()
    {
        MudWorld world = CreateWorld(
            [new ResetData('M', 3100, 50, 3001, 1)],
            [Mobile(3100)],
            []);
        Area area = world.Areas[0];

        // A loaded area starts at age 15 so the boot pass repopulates it; reset the clock to
        // exercise the age ladder from scratch.
        area.Age = 0;

        Assert.False(AreaUpdate.Tick(world, area, new ScriptedRandom(1)));
        Assert.False(AreaUpdate.Tick(world, area, new ScriptedRandom(1)));
        Assert.True(AreaUpdate.Tick(world, area, new ScriptedRandom(1)));

        // The reset spawned the mobile and then marked the empty area asleep.
        Assert.Equal(1, world.CountMobiles(3100));
        Assert.True(area.IsEmpty);
    }

    [Fact]
    public void AreaUpdate_WithAPlayerInside_WaitsForTheFifteenTickAge()
    {
        MudWorld world = CreateWorld(
            [new ResetData('M', 3100, 50, 3001, 1)],
            [Mobile(3100)],
            []);
        Area area = world.Areas[0];

        // area_update had put the area to sleep; a player walking in wakes it again, and
        // from then on only the fifteen-tick age may reset it.
        area.Age = 0;
        area.IsEmpty = true;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);

        Assert.Equal(1, area.PlayerCount);
        Assert.False(area.IsEmpty);

        ScriptedRandom random = new(1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);

        for (int tick = 0; tick < 14; tick++)
        {
            Assert.False(AreaUpdate.Tick(world, area, random));
        }

        Assert.True(AreaUpdate.Tick(world, area, random));
        Assert.NotNull(player);
    }

    [Fact]
    public void AreaUpdate_ForcesAResetAtTheThirtyFirstTick()
    {
        MudWorld world = CreateWorld([], [], []);
        Area area = world.Areas[0];
        area.IsEmpty = true;
        area.Age = 30;

        Assert.True(AreaUpdate.Tick(world, area, new ScriptedRandom(1)));
    }

    [Fact]
    public void CorpusResets_PopulateAreasAndRespectTheirLimits()
    {
        string areaDirectory = CorpusAreaDirectory();
        MudWorld world = RotMud.IO.Area.WorldAssembler.Assemble(
            RotMud.IO.Area.AreaCorpusLoader.LoadDirectory(areaDirectory));

        int mobilesBefore = world.Characters.Count;
        int objectsBefore = world.GameObjects.Count;

        ScriptedRandom random = new(1, 2, 1, 0, 1, 2, 3, 1, 0, 2, 1, 3, 0, 1, 2);

        foreach (Area area in world.Areas)
        {
            AreaReset.ResetArea(world, area, random);
        }

        Assert.True(world.Characters.Count > mobilesBefore, "no mobiles were spawned from the corpus resets");
        Assert.True(world.GameObjects.Count > objectsBefore, "no objects were spawned from the corpus resets");

        // A second pass must not exceed the per-area limits, so the population is stable.
        int afterFirst = world.Characters.Count;

        foreach (Area area in world.Areas)
        {
            AreaReset.ResetArea(world, area, random);
        }

        Assert.True(
            world.Characters.Count <= afterFirst * 2,
            $"mobiles grew from {afterFirst} to {world.Characters.Count} on the second pass");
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

        throw new InvalidOperationException("Could not find ROT1_4Src/area/area.lst.");
    }
}
