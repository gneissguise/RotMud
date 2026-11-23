using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ObjectCommandTests
{
    private static ObjectData Prototype(
        int vnum,
        string name,
        string shortDescription,
        int itemType = ItemTypes.Clothing,
        WearFlags wear = WearFlags.Take,
        int weight = 1,
        ExtraFlags extra = ExtraFlags.None,
        int level = 1,
        int[]? value = null) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = "Something is here.",
            ItemType = itemType,
            WearFlags = wear,
            Weight = weight,
            Level = level,
            ExtraFlags = extra,
            Value = value ?? new int[ObjectData.ValueCount],
        };

    private static MudWorld CreateWorld(params ObjectData[] objects) => CreateWorld([], objects);

    private static MudWorld CreateWorld(MobileData[] mobiles, ObjectData[] objects)
    {
        MudWorld world = new();
        Area area = new(new AreaHeader
        {
            FileName = "test.are",
            Name = "Test",
            MinVnum = 1000,
            MaxVnum = 3999,
        })
        {
            Rooms = [CommandFixtures.CreateRoomData(3001)],
            Mobiles = [.. mobiles],
            Objects = [.. objects],
        };

        world.AddArea(area);
        return world;
    }

    private static ObjectData Sword() =>
        Prototype(3100, "sword long", "a long sword", ItemTypes.Weapon, WearFlags.Take | WearFlags.Wield);

    private static ObjectData Vest() =>
        Prototype(3101, "vest leather", "a leather vest", ItemTypes.Clothing, WearFlags.Take | WearFlags.WearBody);

    private static ObjectData Pack() =>
        Prototype(3102, "pack backpack", "a backpack", ItemTypes.Container, WearFlags.Take);

    private static ObjectData Bread() =>
        Prototype(3103, "bread loaf", "a loaf of bread", ItemTypes.Food);

    private static ObjectData Pit() =>
        Prototype(
            3112,
            "pit donation",
            "a donation pit",
            ItemTypes.Pit,
            WearFlags.None,
            value: [500, 0, 0, 0, 0]);

    /// <summary>A weapon that needs both hands, from the <c>WEAPON_TWO_HANDS</c> value bit.</summary>
    private static ObjectData GreatSword() =>
        Prototype(
            3110,
            "sword great",
            "a great sword",
            ItemTypes.Weapon,
            WearFlags.Take | WearFlags.Wield,
            weight: 5,
            value: [0, 0, 0, 0, (int)WeaponFlags.TwoHands]);

    private static ObjectData Shield() =>
        Prototype(
            3111,
            "shield round",
            "a round shield",
            ItemTypes.Armor,
            WearFlags.Take | WearFlags.WearShield,
            weight: 2);

    /// <summary>One ready world with a sword on the floor and a vest and pack carried.</summary>
    private sealed record Fixture(
        MudWorld World,
        Character Actor,
        RecordingSink Sink,
        GameObject Vest,
        GameObject Pack)
    {
        public void Run(string line) =>
            new Interpreter().Execute(new CommandContext(Actor, World, Sink), line);
    }

    private static Fixture Setup(bool withRoomSword = true)
    {
        MudWorld world = CreateWorld(Sword(), Vest(), Pack(), Bread(), Pit());
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        actor.Race = RaceTable.Lookup("human")!.Index;
        actor.Class = 3;
        actor.PermStats = [13, 13, 13, 13, 13];

        if (withRoomSword)
        {
            room.AddObject(Spawn(world, world.GetObjectPrototype(3100)!));
        }

        GameObject pack = Spawn(world, world.GetObjectPrototype(3102)!);
        GameObject vest = Spawn(world, world.GetObjectPrototype(3101)!);
        actor.AddCarried(vest);
        actor.AddCarried(pack);

        return new Fixture(world, actor, new RecordingSink(), vest, pack);
    }

    private static GameObject Spawn(MudWorld world, ObjectData prototype)
    {
        GameObject item = GameObject.FromPrototype(prototype);
        world.AddGameObject(item);
        return item;
    }

    [Fact]
    public void Get_OfAForcedWeapon_WieldsIt()
    {
        ObjectData forced = Prototype(
            3120,
            "sword forced",
            "a forced sword",
            ItemTypes.Weapon,
            WearFlags.Take | WearFlags.Wield,
            extra: ExtraFlags.Forced);

        MudWorld world = CreateWorld(forced);
        Room room = world.GetRoom(3001)!;
        Character actor = Player(world, room);
        GameObject sword = Spawn(world, world.GetObjectPrototype(3120)!);

        room.AddObject(sword);
        new Interpreter().Execute(new CommandContext(actor, world, new RecordingSink()), "get sword");

        Assert.Equal(WearSlots.Wield, sword.WearLoc);
    }

    [Fact]
    public void Get_OfAForcedPieceDoesNotParseItsKeywordsAsACommandLine()
    {
        // The keyword list is free text, and the forced path used to hand it back to the wear
        // verb. A list whose first word is "all" wore everything the taker carried.
        ObjectData forced = Prototype(
            3122,
            "all vest",
            "a forced vest",
            wear: WearFlags.Take | WearFlags.WearBody,
            extra: ExtraFlags.Forced);

        ObjectData hat = Prototype(
            3123,
            "hat wool",
            "a wool hat",
            wear: WearFlags.Take | WearFlags.WearHead);

        MudWorld world = CreateWorld(forced, hat);
        Room room = world.GetRoom(3001)!;
        Character actor = Player(world, room);
        GameObject vest = Spawn(world, world.GetObjectPrototype(3122)!);
        GameObject cap = Spawn(world, world.GetObjectPrototype(3123)!);

        actor.AddCarried(cap);
        room.AddObject(vest);

        GetCommand.Execute(new CommandContext(actor, world, new RecordingSink()), "vest");

        Assert.Equal(WearSlots.Body, vest.WearLoc);
        Assert.Equal(WearSlots.None, cap.WearLoc);
    }

    [Fact]
    public void Get_OfAVoodooDollNamingTheTaker_StartsItsTimer()
    {
        ObjectData doll = Prototype(ObjectVnums.Voodoo, "tester doll", "a tester doll", wear: WearFlags.Take);

        MudWorld world = CreateWorld(doll);
        Room room = world.GetRoom(3001)!;
        Character actor = Player(world, room);
        GameObject carried = Spawn(world, world.GetObjectPrototype(ObjectVnums.Voodoo)!);

        room.AddObject(carried);
        new Interpreter().Execute(new CommandContext(actor, world, new RecordingSink()), "get doll");

        Assert.Equal(1, carried.Timer);
    }

    [Fact]
    public void Get_OfAVoodooDollThatNamesSomebodyElse_LeavesTheTimerAlone()
    {
        ObjectData doll = Prototype(ObjectVnums.Voodoo, "stranger doll", "a stranger doll", wear: WearFlags.Take);

        MudWorld world = CreateWorld(doll);
        Room room = world.GetRoom(3001)!;
        Character actor = Player(world, room);

        actor.Level = 20;

        GameObject carried = Spawn(world, world.GetObjectPrototype(ObjectVnums.Voodoo)!);

        room.AddObject(carried);
        new Interpreter().Execute(new CommandContext(actor, world, new RecordingSink()), "get doll");

        Assert.Equal(0, carried.Timer);
    }

    [Fact]
    public void Give_ToAShopkeeper_IsRefused()
    {
        MudWorld world = CreateWorld([KeeperPrototype()], [Sword(), Vest()]);
        Room room = world.GetRoom(3001)!;
        Character actor = Player(world, room);
        Character keeper = Keeper(world, room);

        world.AddShop(world.Areas[0], new ShopData { Keeper = keeper.Prototype!.Vnum });

        GameObject vest = Spawn(world, world.GetObjectPrototype(3101)!);
        RecordingSink sink = new();

        actor.AddCarried(vest);
        new Interpreter().Execute(new CommandContext(actor, world, sink), "give vest keeper");

        Assert.Contains("Sorry, you'll have to sell that", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Give_OfAQuestItem_IsRefused()
    {
        ObjectData token = Prototype(
            3130,
            "token quest",
            "a quest token",
            extra: ExtraFlags.Quest);

        MudWorld world = CreateWorld(token);
        Room room = world.GetRoom(3001)!;
        Character actor = Player(world, room);
        Character receiver = CommandFixtures.CreatePlayer(world, "Receiver", room);
        GameObject questItem = Spawn(world, world.GetObjectPrototype(3130)!);
        RecordingSink sink = new();

        actor.AddCarried(questItem);
        new Interpreter().Execute(new CommandContext(actor, world, sink), "give token receiver");

        Assert.Contains("You can't give quest items.", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.Same(questItem, actor.Carrying);
    }

    [Fact]
    public void Give_OfAVoodooDoll_IsRefused()
    {
        ObjectData doll = Prototype(ObjectVnums.Voodoo, "doll stranger", "a stranger doll");

        MudWorld world = CreateWorld(doll);
        Room room = world.GetRoom(3001)!;
        Character actor = Player(world, room);
        Character receiver = CommandFixtures.CreatePlayer(world, "Receiver", room);
        GameObject carried = Spawn(world, world.GetObjectPrototype(ObjectVnums.Voodoo)!);
        RecordingSink sink = new();

        actor.AddCarried(carried);
        new Interpreter().Execute(new CommandContext(actor, world, sink), "give doll receiver");

        Assert.Contains("You can't give voodoo dolls.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    /// <summary>A player with the stats the wear and carry ladders read.</summary>
    private static Character Player(MudWorld world, Room room)
    {
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);

        actor.Race = RaceTable.Lookup("human")!.Index;
        actor.Class = 3;
        actor.PermStats = [13, 13, 13, 13, 13];
        return actor;
    }

    /// <summary>A mobile with a prototype, so the shop index can find it.</summary>
    private static Character Keeper(MudWorld world, Room room)
    {
        Character keeper = Character.FromPrototype(world.GetMobilePrototype(3180)!, world.NewCharacterId(), new Random(2026));

        world.AddCharacter(keeper);
        room.AddCharacter(keeper);
        return keeper;
    }

    /// <summary>The shopkeeper's prototype, with every required field the record demands.</summary>
    private static MobileData KeeperPrototype() =>
        new()
        {
            Vnum = 3180,
            PlayerName = "keeper",
            ShortDescription = "the keeper",
            LongDescription = "A keeper stands here.",
            Description = "",
            Act = ActFlags.IsNpc,
            Level = 10,
        };

    [Fact]
    public void Get_FromTheRoom_MovesTheObjectToTheCarryingList()
    {
        Fixture f = Setup();

        f.Run("get sword");

        Assert.Equal(3100, f.Actor.Carrying!.Vnum);
        Assert.Null(f.Actor.InRoom!.Contents);
        Assert.Contains("You get a long sword.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_WithoutAMatch_SaysWhatItCannotSee()
    {
        Fixture f = Setup();

        f.Run("get axe");

        Assert.Contains("I see no axe here.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_WithNoArgument_AsksWhatToGet()
    {
        Fixture f = Setup();

        f.Run("get");

        Assert.Contains("Get what?", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_FromAContainer_TakesOnlyThatObject()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Pack.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));

        f.Run("get bread pack");

        Assert.Equal(0, f.Pack.ContentsCount);
        Assert.Equal(3103, f.Actor.Carrying!.Vnum);
        Assert.Contains("You get a loaf of bread from a backpack.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_AcceptsTheFromKeyword()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Pack.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));

        f.Run("get bread from pack");

        Assert.Equal(0, f.Pack.ContentsCount);
    }

    [Fact]
    public void GetAll_FromAPit_IsRefusedForAMortal()
    {
        Fixture f = Setup(withRoomSword: false);
        GameObject pit = Spawn(f.World, f.World.GetObjectPrototype(3112)!);
        f.Actor.InRoom!.AddObject(pit);
        pit.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));

        f.Run("get all pit");

        // act_obj.c refuses the bulk take outright rather than taking what fits.
        Assert.Contains("Don't be so greedy!", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
        Assert.Equal(1, pit.ContentsCount);
    }

    [Fact]
    public void GetAll_FromAPit_WorksForAnImmortal()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Actor.Level = Levels.Immortal;

        GameObject pit = Spawn(f.World, f.World.GetObjectPrototype(3112)!);
        f.Actor.InRoom!.AddObject(pit);
        pit.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));

        f.Run("get all pit");

        Assert.Equal(0, pit.ContentsCount);
        Assert.Contains("You get a loaf of bread", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_OneObjectFromAPit_IsAllowedForAMortal()
    {
        Fixture f = Setup(withRoomSword: false);
        GameObject pit = Spawn(f.World, f.World.GetObjectPrototype(3112)!);
        f.Actor.InRoom!.AddObject(pit);
        pit.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));

        f.Run("get bread pit");

        // Only the bulk form is refused; one at a time is the whole point of a pit.
        Assert.Equal(0, pit.ContentsCount);
        Assert.DoesNotContain("greedy", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_FromAClosedContainer_Refuses()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Pack.Value[1] = ContainerFlags.Closed;
        f.Pack.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));

        f.Run("get bread pack");

        Assert.Contains("is closed.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
        Assert.Equal(1, f.Pack.ContentsCount);
    }

    [Fact]
    public void Get_FromSomethingThatIsNotAContainer_Refuses()
    {
        Fixture f = Setup();

        f.Run("get bread vest");

        Assert.Contains("That's not a container.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void GetAll_TakesEveryVisibleObjectAndReportsWhenThereIsNothing()
    {
        Fixture f = Setup();

        f.Run("get all");

        Assert.Null(f.Actor.InRoom!.Contents);

        f.Run("get all");

        Assert.Contains("I see nothing here.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_AnUndroppableObject_IsTakenButCannotBeDropped()
    {
        MudWorld world = CreateWorld(Prototype(3110, "stone", "a heavy stone", extra: ExtraFlags.NoDrop));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        room.AddObject(Spawn(world, world.GetObjectPrototype(3110)!));
        RecordingSink sink = new();

        GetCommand.Execute(new CommandContext(actor, world, sink), "stone");
        DropCommand.Execute(new CommandContext(actor, world, sink), "stone");

        Assert.Contains("You can't let go of it.", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.Equal(3110, actor.Carrying!.Vnum);
        Assert.Null(actor.InRoom!.Contents);
    }

    [Fact]
    public void Drop_OfAWornItem_Refuses()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Actor.Wear(f.Vest, WearSlots.Body);

        f.Run("drop vest");

        // get_obj_carry skips equipped objects, so a worn piece is not a drop target.
        Assert.Equal(WearSlots.Body, f.Vest.WearLoc);
        Assert.Same(f.Actor, f.Vest.CarriedBy);
        Assert.Null(f.Actor.InRoom!.Contents);
        Assert.Contains("You do not have that item.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Wear_OfAnAlreadyWornItem_Refuses()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Actor.Wear(f.Vest, WearSlots.Body);

        f.Run("wear vest");

        Assert.Equal(WearSlots.Body, f.Vest.WearLoc);
        Assert.Contains("You do not have that item.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_APieceThatWasZappedOutOfItsSlot_ArrivesUnworn()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Actor.Wear(f.Vest, WearSlots.Body);

        // The misaligned zap is the obj_from_char and obj_to_room pair: the piece lands on
        // the floor and has to leave the slot behind on the way.
        f.Vest.MoveToRoom(f.Actor.InRoom!);
        Assert.Equal(WearSlots.None, f.Vest.WearLoc);

        f.Run("get vest");

        Assert.Same(f.Actor, f.Vest.CarriedBy);
        Assert.Equal(WearSlots.None, f.Vest.WearLoc);
        Assert.Null(f.Actor.GetEquipment(WearSlots.Body));
    }

    [Fact]
    public void Drop_AllLeavesWornObjectsAlone()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Actor.Wear(f.Vest, WearSlots.Body);

        f.Run("drop all");

        // Only the unworn pack goes; the worn vest stays where it is.
        Assert.Same(f.Vest, f.Actor.Carrying);
        Assert.NotNull(f.Actor.Carrying);
        Assert.Null(f.Actor.Carrying.NextContent);
        Assert.Same(f.Pack, f.Actor.InRoom!.Contents);
        Assert.Contains("You drop a backpack.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Drop_WithoutTheItem_Refuses()
    {
        Fixture f = Setup();

        f.Run("drop axe");

        Assert.Contains("You do not have that item.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Wear_APieceTheWearerCannotUse_ZapsWithEquipCharsOwnLines()
    {
        ObjectData relic = Prototype(
            3140,
            "relic clan",
            "a clan relic",
            wear: WearFlags.Take | WearFlags.WearBody,
            extra: ExtraFlags.AntiGood);

        MudWorld world = CreateWorld(relic);
        Room room = world.GetRoom(3001)!;
        Character actor = Player(world, room);
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", room);
        GameObject item = Spawn(world, world.GetObjectPrototype(3140)!);
        RecordingSink sink = new();

        actor.Alignment = 1000;
        actor.AddCarried(item);

        new Interpreter().Execute(new CommandContext(actor, world, sink, new ScriptedRandom(1)), "wear relic");

        // equip_char's own pair, which is not the one group_gain writes for a misaligned piece.
        Assert.Contains(
            "{RYou are {Yzapped {Rby a clan relic and drop it.{x",
            sink.TextFor(actor),
            StringComparison.Ordinal);

        Assert.Contains(
            "is {Yzapped {Rby a clan relic and drops it.{x",
            sink.TextFor(watcher),
            StringComparison.Ordinal);

        Assert.Equal(WearSlots.None, item.WearLoc);
        Assert.Same(room, item.InRoom);
    }

    [Fact]
    public void Wear_PutsAClothingItemInItsBodySlot()
    {
        Fixture f = Setup();

        f.Run("wear vest");

        Assert.Equal(WearSlots.Body, f.Vest.WearLoc);
        Assert.Contains("You wear a leather vest on your torso.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Wear_AnnouncesTheRoomLineInTheThirdPerson()
    {
        Fixture f = Setup();
        Character watcher = CommandFixtures.CreatePlayer(f.World, "Watcher", f.Actor.InRoom!);
        f.Actor.Sex = 1;

        f.Run("wear vest");

        Assert.Contains(
            "Tester wears a leather vest on his torso.",
            f.Sink.TextFor(watcher),
            StringComparison.Ordinal);
        Assert.DoesNotContain("your torso", f.Sink.TextFor(watcher), StringComparison.Ordinal);
        Assert.Contains(
            "You wear a leather vest on your torso.",
            f.Sink.TextFor(f.Actor),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Wear_ANeckItemNamesNoSide()
    {
        Fixture f = Setup(withRoomSword: false);
        Character watcher = CommandFixtures.CreatePlayer(f.World, "Watcher", f.Actor.InRoom!);
        f.Actor.Sex = 1;

        GameObject amulet = Spawn(
            f.World,
            Prototype(
                3130,
                "amulet gold",
                "a gold amulet",
                itemType: ItemTypes.Clothing,
                wear: WearFlags.Take | WearFlags.WearNeck));

        f.Actor.AddCarried(amulet);

        f.Run("wear amulet");

        Assert.Contains(
            "Tester wears a gold amulet around his neck.",
            f.Sink.TextFor(watcher),
            StringComparison.Ordinal);
        Assert.Contains(
            "You wear a gold amulet around your neck.",
            f.Sink.TextFor(f.Actor),
            StringComparison.Ordinal);
        Assert.DoesNotContain("left neck", f.Sink.TextFor(watcher), StringComparison.Ordinal);
        Assert.DoesNotContain("right neck", f.Sink.TextFor(watcher), StringComparison.Ordinal);
        Assert.DoesNotContain("left neck", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
        Assert.DoesNotContain("right neck", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Wear_ReplacesWhatIsAlreadyInTheSlot()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Actor.Wear(f.Vest, WearSlots.Body);

        GameObject second = Spawn(f.World, f.World.GetObjectPrototype(3101)!);
        f.Actor.AddCarried(second);

        f.Run("wear vest");

        // The lookup finds the newly carried one first, so it lands in the slot the first
        // vest vacates.
        Assert.Equal(WearSlots.None, f.Vest.WearLoc);
        Assert.Equal(WearSlots.Body, second.WearLoc);
        Assert.Contains("You stop using a leather vest.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Wear_WithNoArgument_AsksWhatToWear()
    {
        Fixture f = Setup();

        f.Run("wear");

        Assert.Contains("Wear, wield, or hold what?", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Wear_SomethingUnwearable_Refuses()
    {
        MudWorld world = CreateWorld(Bread());
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        actor.AddCarried(Spawn(world, world.GetObjectPrototype(3103)!));
        RecordingSink sink = new();

        WearCommand.Execute(new CommandContext(actor, world, sink), "bread");

        Assert.Contains("You can't wear, wield, or hold that.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Wield_PutsAWeaponInTheWieldSlot()
    {
        Fixture f = Setup();

        f.Run("get sword");
        f.Run("wield sword");

        Assert.Equal(WearSlots.Wield, f.Actor.Carrying!.WearLoc);
        Assert.Contains("You wield a long sword.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(100, "a long sword feels like a part of you!")]
    [InlineData(99, "You feel quite confident with a long sword.")]
    [InlineData(86, "You feel quite confident with a long sword.")]
    [InlineData(85, "You are skilled with a long sword.")]
    [InlineData(71, "You are skilled with a long sword.")]
    [InlineData(70, "Your skill with a long sword is adequate.")]
    [InlineData(51, "Your skill with a long sword is adequate.")]
    [InlineData(50, "a long sword feels a little clumsy in your hands.")]
    [InlineData(26, "a long sword feels a little clumsy in your hands.")]
    [InlineData(25, "You fumble and almost drop a long sword.")]
    [InlineData(2, "You fumble and almost drop a long sword.")]
    [InlineData(1, "You don't even know which end is up on a long sword.")]
    [InlineData(0, "You don't even know which end is up on a long sword.")]
    public void Wield_CommentsOnTheWeaponSkill(int learned, string expected)
    {
        Assert.Contains(expected, WieldWith(learned, ItemTypes.Weapon), StringComparison.Ordinal);
    }

    [Fact]
    public void Wield_HandToHandSaysNothing()
    {
        // A wieldable object that is not a weapon leaves the character on hand to hand, and the
        // source returns before the comment.
        string text = WieldWith(learned: 100, ItemTypes.Food);

        Assert.Contains("You wield", text, StringComparison.Ordinal);
        Assert.DoesNotContain("feels like a part of you", text, StringComparison.Ordinal);
    }

    private static string WieldWith(int learned, int itemType)
    {
        MudWorld world = CreateWorld(
            Prototype(
                3120,
                "sword long",
                "a long sword",
                itemType,
                WearFlags.Take | WearFlags.Wield,
                value: [WeaponTypes.Sword, 0, 0, 0, 0]));

        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        actor.PermStats = [13, 13, 13, 13, 13];
        actor.SetLearned(CombatSkills.Sword, learned);
        actor.AddCarried(Spawn(world, world.GetObjectPrototype(3120)!));

        RecordingSink sink = new();
        WearCommand.Execute(new CommandContext(actor, world, sink), "sword");

        return sink.TextFor(actor);
    }

    [Fact]
    public void Wield_TooHeavyForStrength_Refuses()
    {
        MudWorld world = CreateWorld(
            Prototype(3111, "axe huge", "a huge axe", ItemTypes.Weapon, WearFlags.Take | WearFlags.Wield, weight: 400));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        actor.PermStats = [3, 13, 13, 13, 13];
        actor.AddCarried(Spawn(world, world.GetObjectPrototype(3111)!));
        RecordingSink sink = new();

        WearCommand.Execute(new CommandContext(actor, world, sink), "axe");

        Assert.Contains("It is too heavy for you to wield.", sink.TextFor(actor), StringComparison.Ordinal);
        Assert.Equal(WearSlots.None, actor.Carrying!.WearLoc);
    }

    [Fact]
    public void Remove_TakesTheObjectOutOfItsSlot()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Actor.Wear(f.Vest, WearSlots.Body);

        f.Run("remove vest");

        Assert.Equal(WearSlots.None, f.Vest.WearLoc);
        Assert.Contains("You stop using a leather vest.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Remove_SomethingNotWorn_Refuses()
    {
        Fixture f = Setup(withRoomSword: false);

        f.Run("remove vest");

        Assert.Contains("You do not have that item.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Remove_ANoRemoveObject_Refuses()
    {
        MudWorld world = CreateWorld(
            Prototype(
                3112,
                "collar iron",
                "an iron collar",
                itemType: ItemTypes.Clothing,
                wear: WearFlags.Take | WearFlags.WearNeck,
                extra: ExtraFlags.NoRemove));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        GameObject collar = Spawn(world, world.GetObjectPrototype(3112)!);
        actor.AddCarried(collar);
        actor.Wear(collar, WearSlots.NeckFirst);
        RecordingSink sink = new();

        RemoveCommand.Execute(new CommandContext(actor, world, sink), "collar");

        Assert.Equal(WearSlots.NeckFirst, collar.WearLoc);
        Assert.Contains("You can't remove an iron collar.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Remove_AllClearsEverySlot()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Actor.Wear(f.Vest, WearSlots.Body);
        f.Actor.Wear(f.Pack, WearSlots.About);

        f.Run("remove all");

        Assert.Equal(WearSlots.None, f.Vest.WearLoc);
        Assert.Equal(WearSlots.None, f.Pack.WearLoc);
    }

    [Fact]
    public void Equipment_ListsSlotsInDisplayOrder()
    {
        Fixture f = Setup();

        f.Run("get sword");
        f.Run("wield sword");
        f.Run("wear vest");
        f.Run("equipment");

        string text = f.Sink.TextFor(f.Actor);

        Assert.Contains("You are using:", text, StringComparison.Ordinal);
        Assert.Contains("worn on torso", text, StringComparison.Ordinal);
        Assert.Contains("primary wield", text, StringComparison.Ordinal);
        Assert.True(
            text.IndexOf("worn on torso", StringComparison.Ordinal)
            < text.IndexOf("primary wield", StringComparison.Ordinal),
            "where_order lists the torso slot before the wield slot");
    }

    [Fact]
    public void Equipment_WithNothingWorn_SaysNothing()
    {
        Fixture f = Setup();

        f.Run("equipment");

        Assert.Equal("You are using:\nNothing.\n", f.Sink.TextFor(f.Actor));
    }

    [Fact]
    public void LookIn_ShowsAContainersContents()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Pack.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));

        f.Run("look in pack");

        string text = f.Sink.TextFor(f.Actor);

        Assert.Contains("a loaf of bread", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You are carrying:", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookIn_TheSecondOfTwoCarriedContainers()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Pack.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));

        // obj_to_char links at the head, so the added pack is the first match and the setup
        // pack is the second.
        f.Actor.AddCarried(Spawn(f.World, f.World.GetObjectPrototype(3102)!));

        f.Run("look in 2.pack");

        string text = f.Sink.TextFor(f.Actor);

        Assert.Contains("a loaf of bread", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You do not see that here.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookIn_FindsAContainerWornAboutTheBody()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Pack.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));

        // A backpack carries the about flag in the shipped areas, so a player who wears one
        // and carries a spare is the case the count has to survive.
        f.Pack.WearFlags |= WearFlags.WearAbout;
        Assert.True(f.Actor.Wear(f.Pack, WearSlots.About));
        f.Actor.AddCarried(Spawn(f.World, f.World.GetObjectPrototype(3102)!));

        f.Run("look in 2.pack");

        string text = f.Sink.TextFor(f.Actor);

        Assert.Contains("a loaf of bread", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You do not see that here.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookIn_CountsTheInventoryBeforeTheFloor()
    {
        Fixture f = Setup(withRoomSword: false);
        Room room = f.Actor.InRoom!;

        // do_look reads the inventory before the room, so the carried pack is the first match
        // and the floor pack the second, which is what these two lines assert.
        GameObject floorPack = Spawn(f.World, f.World.GetObjectPrototype(3102)!);
        floorPack.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));
        floorPack.MoveToRoom(room);

        f.Run("look in pack");
        f.Run("look in 2.pack");

        string text = f.Sink.TextFor(f.Actor);

        Assert.Contains("Nothing.", text, StringComparison.Ordinal);
        Assert.Contains("a loaf of bread", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You do not see that here.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LookIn_AClosedOrNonContainer_Refuses()
    {
        Fixture f = Setup(withRoomSword: false);

        f.Run("look in vest");
        Assert.Contains("That's not a container.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);

        f.Pack.Value[1] = ContainerFlags.Closed;
        f.Run("look in pack");
        Assert.Contains("is closed.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);

        f.Run("look in crate");
        Assert.Contains("You do not see that here.", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Get_TheSecondOfTwoMatchesTakesTheSecondOne()
    {
        Fixture f = Setup(withRoomSword: false);
        Room room = f.Actor.InRoom!;
        GameObject far = Spawn(f.World, f.World.GetObjectPrototype(3100)!);
        GameObject near = Spawn(f.World, f.World.GetObjectPrototype(3100)!);

        // obj_to_room links at the head, so the room list reads near then far.
        room.AddObject(far);
        room.AddObject(near);

        f.Run("get 2.sword");

        Assert.Same(f.Actor, far.CarriedBy);
        Assert.Same(room, near.InRoom);
    }

    [Fact]
    public void Drop_TheSecondOfTwoMatchesDropsTheSecondOne()
    {
        Fixture f = Setup(withRoomSword: false);
        GameObject far = Spawn(f.World, f.World.GetObjectPrototype(3100)!);
        GameObject near = Spawn(f.World, f.World.GetObjectPrototype(3100)!);

        // obj_to_char links at the head, so the carrying list reads near then far.
        f.Actor.AddCarried(far);
        f.Actor.AddCarried(near);

        f.Run("drop 2.sword");

        Assert.Same(f.Actor, near.CarriedBy);
        Assert.Same(f.Actor.InRoom, far.InRoom);
    }

    [Fact]
    public void Wear_TheSecondOfTwoMatchesWearsTheSecondOne()
    {
        Fixture f = Setup(withRoomSword: false);
        GameObject far = Spawn(f.World, f.World.GetObjectPrototype(3101)!);
        GameObject near = Spawn(f.World, f.World.GetObjectPrototype(3101)!);

        f.Actor.AddCarried(far);
        f.Actor.AddCarried(near);

        f.Run("wear 2.vest");

        Assert.Same(f.Actor, near.CarriedBy);
        Assert.Equal(WearSlots.Body, far.WearLoc);
        Assert.Equal(WearSlots.None, near.WearLoc);
    }

    [Fact]
    public void ObjectSearch_MatchesAllForms()
    {
        Assert.True(ObjectSearch.IsAll("all", out ReadOnlySpan<char> plain));
        Assert.True(plain.IsEmpty);

        Assert.True(ObjectSearch.IsAll("ALL.sword", out ReadOnlySpan<char> keyword));
        Assert.Equal("sword", keyword.ToString());

        Assert.False(ObjectSearch.IsAll("alloy", out _));
    }

    [Fact]
    public void CarryCapacity_FollowsTheSourceFormulas()
    {
        MudWorld world = CreateWorld();
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room, level: 10);
        actor.PermStats = [13, 13, 13, 13, 13];

        // can_carry_n = MAX_WEAR + 2 * dex + level; can_carry_w = str_app.carry * 10 + level * 25.
        Assert.Equal(WearSlots.Count + (2 * 13) + 10, actor.CarryCapacityNumber);
        Assert.Equal((AttributeTables.CarryCapacity(13) * 10) + (10 * 25), actor.CarryCapacityWeight);
    }

    [Fact]
    public void Wear_AShieldWhileWieldingATwoHander_IsRefused()
    {
        (MudWorld world, Character actor, RecordingSink sink, _, GameObject shield) = Armed();

        Run(world, actor, sink, "wield great", "wear shield");

        Assert.Null(actor.GetEquipment(WearSlots.Shield));
        Assert.Same(actor, shield.CarriedBy);
        Assert.Contains("Your hands are tied up with your weapon!", sink.TextFor(actor));
    }

    [Fact]
    public void Wear_AShieldWhileWieldingATwoHander_IsAllowedWhenTheCharacterIsLarge()
    {
        (MudWorld world, Character actor, RecordingSink sink, _, GameObject shield) = Armed();
        actor.Size = Sizes.Large;

        Run(world, actor, sink, "wield great", "wear shield");

        Assert.Same(shield, actor.GetEquipment(WearSlots.Shield));
        Assert.Contains("You wear a round shield as a shield.", sink.TextFor(actor));
    }

    [Fact]
    public void Wear_AShieldWhileWieldingATwoHander_LevitatesForAMage()
    {
        (MudWorld world, Character actor, RecordingSink sink, _, GameObject shield) = Armed(classIndex: 0);

        Run(world, actor, sink, "wield great", "wear shield");

        Assert.Same(shield, actor.GetEquipment(WearSlots.Shield));
        Assert.Contains("You levitate a round shield in front of you.", sink.TextFor(actor));
    }

    [Fact]
    public void Wield_ATwoHanderWhileWearingAShield_IsRefused()
    {
        (MudWorld world, Character actor, RecordingSink sink, GameObject greatSword, GameObject shield) = Armed();

        Run(world, actor, sink, "wear shield", "wield great");

        Assert.Same(shield, actor.GetEquipment(WearSlots.Shield));
        Assert.Null(actor.GetEquipment(WearSlots.Wield));
        Assert.Same(actor, greatSword.CarriedBy);
        Assert.Contains("You need two hands free for that weapon.", sink.TextFor(actor));
    }

    [Fact]
    public void Wield_ATwoHanderWhileWearingAShield_LevitatesForAClericAtFifty()
    {
        (MudWorld world, Character actor, RecordingSink sink, GameObject greatSword, GameObject shield) =
            Armed(classIndex: 1, level: 50);

        Run(world, actor, sink, "wear shield", "wield great");

        Assert.Same(greatSword, actor.GetEquipment(WearSlots.Wield));
        Assert.Same(shield, actor.GetEquipment(WearSlots.Shield));
        Assert.Contains("You levitate a round shield in front of you.", sink.TextFor(actor));
    }

    [Fact]
    public void Wield_ATwoHanderWhileWearingAShield_IsRefusedToAClericBelowFifty()
    {
        (MudWorld world, Character actor, RecordingSink sink, GameObject greatSword, _) =
            Armed(classIndex: 1, level: 49);

        Run(world, actor, sink, "wear shield", "wield great");

        Assert.Null(actor.GetEquipment(WearSlots.Wield));
        Assert.Same(actor, greatSword.CarriedBy);
        Assert.Contains("You need two hands free for that weapon.", sink.TextFor(actor));
    }

    [Fact]
    public void Wear_AnObjectCarryingAQuestPoint_PaysItAndClearsTheFlag()
    {
        ObjectData trinket = Prototype(
            3112,
            "trinket silver",
            "a silver trinket",
            ItemTypes.Clothing,
            WearFlags.Take | WearFlags.WearNeck,
            extra: ExtraFlags.QuestPoint);

        MudWorld world = CreateWorld(trinket);
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        actor.Race = RaceTable.Lookup("human")!.Index;
        actor.Class = 3;
        actor.PermStats = [13, 13, 13, 13, 13];

        GameObject item = Spawn(world, world.GetObjectPrototype(3112)!);
        actor.AddCarried(item);

        RecordingSink sink = new();
        Run(world, actor, sink, "wear trinket");

        Assert.Equal(1, actor.QuestPoints);
        Assert.Equal(ExtraFlags.None, item.ExtraFlags & ExtraFlags.QuestPoint);
        Assert.Contains("You gained a {RQuest Point {Yfrom a silver trinket!{x", sink.TextFor(actor));
    }

    private static (MudWorld World, Character Actor, RecordingSink Sink, GameObject GreatSword, GameObject Shield)
        Armed(int classIndex = 3, int level = 1)
    {
        MudWorld world = CreateWorld(GreatSword(), Shield());
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room, level);
        actor.Race = RaceTable.Lookup("human")!.Index;
        actor.Class = classIndex;
        actor.PermStats = [13, 13, 13, 13, 13];

        GameObject greatSword = Spawn(world, world.GetObjectPrototype(3110)!);
        GameObject shield = Spawn(world, world.GetObjectPrototype(3111)!);
        actor.AddCarried(greatSword);
        actor.AddCarried(shield);

        return (world, actor, new RecordingSink(), greatSword, shield);
    }

    private static void Run(MudWorld world, Character actor, RecordingSink sink, params string[] lines)
    {
        foreach (string line in lines)
        {
            new Interpreter().Execute(new CommandContext(actor, world, sink), line);
        }
    }

    [Fact]
    public void CarriedObjects_RoundTripThroughTheSaveDocument()
    {
        Fixture f = Setup(withRoomSword: false);
        f.Pack.AddContent(Spawn(f.World, f.World.GetObjectPrototype(3103)!));
        f.Actor.Wear(f.Vest, WearSlots.Body);
        f.Pack.Level = 5;

        RotMud.Core.Serialization.CharacterSaveData save =
            RotMud.Core.Serialization.CharacterSaveData.FromCharacter(f.Actor, DateTimeOffset.UnixEpoch);

        Character restored = new(f.World.NewCharacterId(), "Tester");
        save.ApplyTo(restored, f.World);

        Assert.Equal(2, save.Items.Count);

        GameObject? restoredPack = null;
        GameObject? restoredVest = null;

        for (GameObject? item = restored.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Vnum == 3102)
            {
                restoredPack = item;
            }
            else if (item.Vnum == 3101)
            {
                restoredVest = item;
            }
        }

        Assert.NotNull(restoredPack);
        Assert.NotNull(restoredVest);
        Assert.Equal(5, restoredPack.Level);
        Assert.Equal(1, restoredPack.ContentsCount);
        Assert.Equal(3103, restoredPack.Contains!.Vnum);
        Assert.Equal(WearSlots.Body, restoredVest.WearLoc);
    }

    [Fact]
    public void CarriedObjects_RoundTripTheInstanceHalfOfTheDocument()
    {
        Fixture f = Setup(withRoomSword: false);

        GameObject vest = f.Vest;
        vest.Keywords = "jerkin leather stitched";
        vest.ShortDescription = "a stitched leather jerkin";
        vest.Description = "A stitched leather jerkin lies here.";
        vest.Weight = 4;
        vest.Cost = 275;
        vest.ExtraFlags = ExtraFlags.Glow | ExtraFlags.Hum;
        vest.WearFlags = WearFlags.Take | WearFlags.WearBody;
        vest.Clan = 3;
        vest.Class = 2;
        vest.ExtraDescriptions.Add(new ExtraDescription
        {
            Keywords = "stitching leather",
            Description = "The stitching is fine work.",
        });
        vest.Affects.Add(new Affect
        {
            Where = AffectWhere.Object,
            Type = 0,
            Level = 12,
            Duration = -1,
            Location = ApplyLocations.HitRoll,
            Modifier = 2,
        });

        RotMud.Core.Serialization.CharacterSaveData save =
            RotMud.Core.Serialization.CharacterSaveData.FromCharacter(f.Actor, DateTimeOffset.UnixEpoch);

        Character restored = new(f.World.NewCharacterId(), "Tester");
        save.ApplyTo(restored, f.World);

        GameObject? reloaded = null;

        for (GameObject? item = restored.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Vnum == 3101)
            {
                reloaded = item;
            }
        }

        Assert.NotNull(reloaded);
        Assert.Equal("jerkin leather stitched", reloaded.Keywords);
        Assert.Equal("a stitched leather jerkin", reloaded.ShortDescription);
        Assert.Equal("A stitched leather jerkin lies here.", reloaded.Description);
        Assert.Equal(4, reloaded.Weight);
        Assert.Equal(275, reloaded.Cost);
        Assert.Equal(ExtraFlags.Glow | ExtraFlags.Hum, reloaded.ExtraFlags);
        Assert.Equal(WearFlags.Take | WearFlags.WearBody, reloaded.WearFlags);
        Assert.Equal(3, reloaded.Clan);
        Assert.Equal(2, reloaded.Class);
        Assert.Equal("stitching leather", Assert.Single(reloaded.ExtraDescriptions).Keywords);

        Affect affect = Assert.Single(reloaded.Affects);
        Assert.Equal(AffectWhere.Object, affect.Where);
        Assert.Equal(ApplyLocations.HitRoll, affect.Location);
        Assert.Equal(2, affect.Modifier);
        Assert.Equal(-1, affect.Duration);
    }

    [Fact]
    public void CarriedObjects_KeepARestringedNameAndAnEnchant()
    {
        Fixture f = Setup(withRoomSword: false);

        // What `restring` and the two enchantments leave behind: one rewritten string, the enchant
        // flag, and the instance affect the spell lifted off the prototype.
        f.Vest.ShortDescription = "an enchanted jerkin{x";
        f.Vest.Enchanted = true;
        f.Vest.Affects.Add(new Affect
        {
            Where = AffectWhere.Object,
            Type = 0,
            Level = 20,
            Duration = -1,
            Location = ApplyLocations.ArmorClass,
            Modifier = -4,
        });

        RotMud.Core.Serialization.CharacterSaveData save =
            RotMud.Core.Serialization.CharacterSaveData.FromCharacter(f.Actor, DateTimeOffset.UnixEpoch);

        Character restored = new(f.World.NewCharacterId(), "Tester");
        save.ApplyTo(restored, f.World);

        GameObject? reloaded = null;

        for (GameObject? item = restored.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Vnum == 3101)
            {
                reloaded = item;
            }
        }

        Assert.NotNull(reloaded);
        Assert.Equal("an enchanted jerkin{x", reloaded.ShortDescription);
        Assert.True(reloaded.Enchanted);
        Assert.Equal(ApplyLocations.ArmorClass, Assert.Single(reloaded.Affects).Location);
    }

    [Fact]
    public void CarriedObjects_FromABodyWithoutTheInstanceKeys_TakeThePrototypeValues()
    {
        Fixture f = Setup(withRoomSword: false);
        ObjectData prototype = f.World.GetObjectPrototype(3101)!;

        // A version 3 body: the six keys the document used to carry, and nothing else.
        RotMud.Core.Serialization.CharacterSaveData save =
            RotMud.Core.Serialization.CharacterSaveData.FromCharacter(f.Actor, DateTimeOffset.UnixEpoch) with
            {
                Items =
                [
                    new RotMud.Core.Serialization.ItemSaveData { Vnum = 3101, Level = 1 },
                ],
            };

        Character restored = new(f.World.NewCharacterId(), "Tester");
        save.ApplyTo(restored, f.World);

        GameObject reloaded = Assert.IsType<GameObject>(restored.Carrying);

        Assert.Equal(prototype.Name, reloaded.Keywords);
        Assert.Equal(prototype.ShortDescription, reloaded.ShortDescription);
        Assert.Equal(prototype.Description, reloaded.Description);
        Assert.Equal(prototype.Weight, reloaded.Weight);
        Assert.Equal(prototype.Cost, reloaded.Cost);
        Assert.Equal(prototype.ExtraFlags, reloaded.ExtraFlags);
        Assert.Equal(prototype.WearFlags, reloaded.WearFlags);
        Assert.Equal(prototype.Clan, reloaded.Clan);
        Assert.Equal(prototype.Class, reloaded.Class);
        Assert.Empty(reloaded.ExtraDescriptions);
        Assert.Empty(reloaded.Affects);
    }

    [Fact]
    public void CarriedObjects_WithAGonePrototype_AreDroppedNotThrown()
    {
        MudWorld world = CreateWorld(Sword());
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        actor.AddCarried(Spawn(world, world.GetObjectPrototype(3100)!));

        RotMud.Core.Serialization.CharacterSaveData save =
            RotMud.Core.Serialization.CharacterSaveData.FromCharacter(actor, DateTimeOffset.UnixEpoch);

        MudWorld empty = CreateWorld();
        Character restored = new(empty.NewCharacterId(), "Tester");
        save.ApplyTo(restored, empty);

        Assert.Null(restored.Carrying);
    }
}
