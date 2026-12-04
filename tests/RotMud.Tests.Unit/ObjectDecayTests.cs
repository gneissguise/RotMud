using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Commands.World;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Object decay, the <c>obj_update</c> port: the affect countdown, the first line of the
/// message switch for each item type, the shopkeeper's cut, and the contents spill that a
/// player corpse and a floating container leave behind.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ObjectDecayTests
{
    [Fact]
    public void Tick_LeavesAnObjectWithoutATimerInPlace()
    {
        (MudWorld world, Character ch, Room room) = Setup();
        GameObject item = Make(world, 3201, ItemTypes.Treasure, timer: 0);
        item.MoveToRoom(room);

        Tick(world);

        Assert.Contains(item, world.GameObjects);
        _ = ch;
    }

    [Fact]
    public void Tick_CountsTheTimerDownOnePerTick()
    {
        (MudWorld world, _, Room room) = Setup();
        GameObject item = Make(world, 3201, ItemTypes.Treasure, timer: 3);
        item.MoveToRoom(room);

        Tick(world);

        Assert.Equal(2, item.Timer);
        Assert.Contains(item, world.GameObjects);
    }

    [Fact]
    public void Tick_RemovesTheObjectWhenTheTimerRunsOut()
    {
        (MudWorld world, _, Room room) = Setup();
        GameObject item = Make(world, 3201, ItemTypes.Treasure, timer: 1);
        item.MoveToRoom(room);

        Tick(world);

        Assert.DoesNotContain(item, world.GameObjects);
        Assert.Null(item.InRoom);
        Assert.Equal(0, world.CountObjects(3201));
    }

    [Fact]
    public void Tick_TellsTheRoomTheDefaultLine()
    {
        (MudWorld world, Character ch, Room room) = Setup();
        GameObject item = Make(world, 3201, ItemTypes.Treasure, timer: 1);
        item.MoveToRoom(room);

        RecordingSink sink = Tick(world);

        Assert.Contains("A trinket crumbles into dust.", sink.TextFor(ch));
    }

    [Theory]
    [InlineData(ItemTypes.Fountain, "dries up")]
    [InlineData(ItemTypes.CorpseNpc, "decays into dust")]
    [InlineData(ItemTypes.CorpsePlayer, "decays into dust")]
    [InlineData(ItemTypes.Food, "decomposes")]
    [InlineData(ItemTypes.Potion, "has evaporated from disuse")]
    [InlineData(ItemTypes.Portal, "fades out of existence")]
    public void DecayMessage_UsesTheLineForTheItemType(int itemType, string expected)
    {
        (MudWorld world, _, _) = Setup();
        GameObject item = Make(world, 3201, itemType, timer: 1);

        Assert.Contains(expected, ObjUpdate.DecayMessage(item), StringComparison.Ordinal);
    }

    [Fact]
    public void DecayMessage_AFloatingContainerThatHoldsSomethingSaysItSpills()
    {
        (MudWorld world, _, _) = Setup();
        GameObject container = Make(world, 3201, ItemTypes.Container, timer: 1, WearFlags.WearFloat);
        GameObject held = Make(world, 3202, ItemTypes.Treasure, timer: 0);
        held.MoveInto(container);

        Assert.Equal(
            "$p flickers and vanishes, spilling its contents on the floor.",
            ObjUpdate.DecayMessage(container));
    }

    [Fact]
    public void DecayMessage_AnEmptyFloatingContainerJustVanishes()
    {
        (MudWorld world, _, _) = Setup();
        GameObject container = Make(world, 3201, ItemTypes.Container, timer: 1, WearFlags.WearFloat);

        Assert.Equal("$p flickers and vanishes.", ObjUpdate.DecayMessage(container));
    }

    [Fact]
    public void DecayMessage_AContainerThatCannotFloatCrumbles()
    {
        (MudWorld world, _, _) = Setup();
        GameObject container = Make(world, 3201, ItemTypes.Container, timer: 1);

        Assert.Equal("$p crumbles into dust.", ObjUpdate.DecayMessage(container));
    }

    [Fact]
    public void Tick_APlayerCorpseSpillsItsContentsIntoTheRoom()
    {
        (MudWorld world, Character ch, Room room) = Setup();
        GameObject corpse = Make(world, 3201, ItemTypes.CorpsePlayer, timer: 1);
        GameObject loot = Make(world, 3202, ItemTypes.Treasure, timer: 0);
        corpse.MoveToRoom(room);
        loot.MoveInto(corpse);

        RecordingSink sink = Tick(world);

        Assert.DoesNotContain(corpse, world.GameObjects);
        Assert.Same(room, loot.InRoom);
        Assert.Contains(loot, world.GameObjects);
        Assert.Contains("A trinket decays into dust.", sink.TextFor(ch));
    }

    [Fact]
    public void Tick_AFloatingContainerSpillsItsContentsIntoTheCarriersRoom()
    {
        (MudWorld world, Character ch, Room room) = Setup();
        GameObject container = Make(world, 3201, ItemTypes.Container, timer: 1, WearFlags.WearFloat);
        GameObject held = Make(world, 3202, ItemTypes.Treasure, timer: 0);
        held.MoveInto(container);
        container.MoveToCharacter(ch);
        ch.SetWearLoc(container, WearSlots.Float);

        Tick(world);

        Assert.DoesNotContain(container, world.GameObjects);
        Assert.Same(room, held.InRoom);
        Assert.Null(held.CarriedBy);
    }

    [Fact]
    public void Tick_AnOrdinaryContainerTakesItsContentsWithIt()
    {
        (MudWorld world, _, Room room) = Setup();
        GameObject container = Make(world, 3201, ItemTypes.Container, timer: 1);
        GameObject held = Make(world, 3202, ItemTypes.Treasure, timer: 0);
        container.MoveToRoom(room);
        held.MoveInto(container);

        Tick(world);

        Assert.DoesNotContain(container, world.GameObjects);
        Assert.DoesNotContain(held, world.GameObjects);
        Assert.Null(held.InObject);
        Assert.Equal(0, world.CountObjects(3202));
    }

    [Fact]
    public void Tick_AShopkeepersStockBanksAShareOfItsCostAndSaysNothing()
    {
        (MudWorld world, Character keeper) = Shop();
        GameObject stock = Make(world, 3201, ItemTypes.Treasure, timer: 1, cost: 500);
        stock.MoveToCharacter(keeper);

        RecordingSink sink = Tick(world);

        Assert.DoesNotContain(stock, world.GameObjects);
        Assert.Equal(100, keeper.Currency.TotalSilver);
        Assert.Equal("", sink.TextFor(keeper));
    }

    [Fact]
    public void Tick_TheHolderSeesTheLineAndTheRoomDoesNot()
    {
        (MudWorld world, Character ch, Room room) = Setup();
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room, level: 10);
        GameObject item = Make(world, 3201, ItemTypes.Treasure, timer: 1);
        item.MoveToCharacter(ch);

        RecordingSink sink = Tick(world);

        Assert.Contains("A trinket crumbles into dust.", sink.TextFor(ch));
        Assert.Equal("", sink.TextFor(bystander));
    }

    [Fact]
    public void Tick_AFloatingItemIsAnnouncedToTheRoom()
    {
        (MudWorld world, Character ch, Room room) = Setup();
        Character bystander = CommandFixtures.CreatePlayer(world, "Watcher", room, level: 10);
        GameObject item = Make(world, 3201, ItemTypes.Treasure, timer: 1, WearFlags.WearFloat);
        item.MoveToCharacter(ch);
        ch.SetWearLoc(item, WearSlots.Float);

        RecordingSink sink = Tick(world);

        Assert.Contains("A trinket crumbles into dust.", sink.TextFor(ch));
        Assert.Contains("A trinket crumbles into dust.", sink.TextFor(bystander));
    }

    [Fact]
    public void Tick_AnObjectInsideAContainerDecaysSilently()
    {
        (MudWorld world, Character ch, Room room) = Setup();
        GameObject chest = Make(world, 3201, ItemTypes.Container, timer: 0);
        GameObject item = Make(world, 3202, ItemTypes.Treasure, timer: 1);
        chest.MoveToRoom(room);
        item.MoveInto(chest);

        RecordingSink sink = Tick(world);

        Assert.DoesNotContain(item, world.GameObjects);
        Assert.Equal("", sink.TextFor(ch));
    }

    [Fact]
    public void Tick_AnAffectCountsDownAndFadesOneLevelInFive()
    {
        (MudWorld world, Character ch, _) = Setup();
        GameObject item = Make(world, 3201, ItemTypes.Weapon, timer: 0);
        item.MoveToCharacter(ch);

        AffectEngine.AddToObject(item, new Affect
        {
            Where = AffectWhere.Object,
            Type = SpellSlots.Bless,
            Level = 10,
            Duration = 3,
            Location = ApplyLocations.None,
        });

        Tick(world, roll: 0);

        Assert.Equal(2, item.Affects[0].Duration);
        Assert.Equal(9, item.Affects[0].Level);
    }

    [Fact]
    public void Tick_AnAffectThatAgesButDoesNotFadeThisTick()
    {
        (MudWorld world, Character ch, _) = Setup();
        GameObject item = Make(world, 3201, ItemTypes.Weapon, timer: 0);
        item.MoveToCharacter(ch);

        AffectEngine.AddToObject(item, new Affect
        {
            Where = AffectWhere.Object,
            Type = SpellSlots.Bless,
            Level = 10,
            Duration = 3,
            Location = ApplyLocations.None,
        });

        Tick(world, roll: 1);

        Assert.Equal(2, item.Affects[0].Duration);
        Assert.Equal(10, item.Affects[0].Level);
    }

    [Fact]
    public void Tick_AnExpiredAffectIsRemovedAndAnnounced()
    {
        (MudWorld world, Character ch, _) = Setup();
        GameObject item = Make(world, 3201, ItemTypes.Weapon, timer: 0);
        item.MoveToCharacter(ch);

        AffectEngine.AddToObject(item, new Affect
        {
            Where = AffectWhere.Object,
            Type = SpellSlots.Bless,
            Level = 10,
            Duration = 0,
            Location = ApplyLocations.None,
        });

        RecordingSink sink = Tick(world);

        Assert.Empty(item.Affects);
        Assert.Contains("holy aura fades.", sink.TextFor(ch));
    }

    [Fact]
    public void Tick_AnExpiredAffectWithNoMessageStillComesOff()
    {
        (MudWorld world, Character ch, _) = Setup();
        GameObject item = Make(world, 3201, ItemTypes.Weapon, timer: 0);
        item.MoveToCharacter(ch);

        AffectEngine.AddToObject(item, new Affect
        {
            Where = AffectWhere.Object,
            Type = SpellSlots.Armor,
            Level = 10,
            Duration = 0,
            Location = ApplyLocations.None,
        });

        RecordingSink sink = Tick(world);

        Assert.Empty(item.Affects);
        Assert.Equal("", sink.TextFor(ch));
    }

    [Fact]
    public void AgeAffects_RunsEvenWhenTheObjectHasNoDecayTimer()
    {
        (MudWorld world, Character ch, _) = Setup();
        GameObject item = Make(world, 3201, ItemTypes.Weapon, timer: 0);
        item.MoveToCharacter(ch);

        AffectEngine.AddToObject(item, new Affect
        {
            Where = AffectWhere.Object,
            Type = SpellSlots.Bless,
            Level = 10,
            Duration = 0,
            Location = ApplyLocations.None,
        });

        ObjUpdate.AgeAffects(world, new RecordingSink(), item, new ScriptedRandom(1));

        Assert.Empty(item.Affects);
        Assert.Contains(item, world.GameObjects);
    }

    private static (MudWorld World, Character Character, Room Room) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", room, level: 10);

        return (world, ch, room);
    }

    private static (MudWorld World, Character Keeper) Shop()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        MobileData prototype = new()
        {
            Vnum = 3100,
            PlayerName = "grendel",
            ShortDescription = "Grendel the grocer",
            LongDescription = "Grendel the grocer is here.",
            Description = "",
            Act = ActFlags.IsNpc,
        };

        world.AddArea(new Area(new AreaHeader
        {
            FileName = "shop.are",
            Name = "Shop",
            MinVnum = 3100,
            MaxVnum = 3199,
        })
        {
            Mobiles = [prototype],
            Shops =
            [
                new ShopData
                {
                    Keeper = 3100,
                    BuyTypes = [ItemTypes.Treasure, 0, 0, 0, 0],
                    ProfitBuy = 100,
                    ProfitSell = 100,
                    OpenHour = 0,
                    CloseHour = 23,
                },
            ],
        });

        Character keeper = Character.FromPrototype(prototype, world.NewCharacterId(), new ScriptedRandom(0));

        world.AddCharacter(keeper);
        room.AddCharacter(keeper);

        return (world, keeper);
    }

    private static GameObject Make(
        MudWorld world,
        int vnum,
        int itemType,
        int timer,
        WearFlags wearFlags = WearFlags.Take,
        int cost = 0)
    {
        ObjectData prototype = new()
        {
            Vnum = vnum,
            Name = "trinket",
            ShortDescription = "a trinket",
            Description = "",
            ItemType = itemType,
            WearFlags = wearFlags,
            Cost = cost,
            Level = 1,
            Value = [0, 0, 0, 0, 0],
        };

        world.AddObjectPrototype(prototype);

        GameObject item = new(prototype)
        {
            Timer = timer,
        };

        world.AddGameObject(item);

        return item;
    }

    private static RecordingSink Tick(MudWorld world, int roll = 1)
    {
        RecordingSink sink = new();

        ObjUpdate.Tick(world, sink, new ScriptedRandom(roll));

        return sink;
    }
}
