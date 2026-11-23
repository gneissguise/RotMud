using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Tests.Unit;

/// <summary>
/// The money factory and the verbs that move coins and corpses: <c>get</c>, <c>drop</c>,
/// <c>give</c>, <c>split</c>, and <c>sacrifice</c>, plus the corpse and loot rules behind them.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LootTests
{
    [Fact]
    public void MoneyFactory_ASingleCoinCastsTheOneCoinPrototype()
    {
        MudWorld world = World();

        GameObject silver = MoneyFactory.Create(world, new Currency(0, 0, 1))!;
        GameObject gold = MoneyFactory.Create(world, new Currency(0, 1, 0))!;
        GameObject platinum = MoneyFactory.Create(world, new Currency(1, 0, 0))!;

        Assert.Equal(MoneyFactory.SilverOneVnum, silver.Vnum);
        Assert.Equal(MoneyFactory.GoldOneVnum, gold.Vnum);
        Assert.Equal(MoneyFactory.PlatinumOneVnum, platinum.Vnum);
    }

    [Fact]
    public void MoneyFactory_APileTakesItsCountAndItsWeight()
    {
        GameObject pile = MoneyFactory.Create(World(), new Currency(0, 0, 200))!;

        Assert.Equal(MoneyFactory.SilverSomeVnum, pile.Vnum);
        Assert.Equal("200 silver coins", pile.ShortDescription);
        Assert.Equal(200, pile.Value[0]);
        Assert.Equal(200, pile.Cost);
        Assert.Equal(10, pile.Weight);
    }

    [Fact]
    public void MoneyFactory_AMixedPurseKeepsSilverGoldAndPlatinumInThatOrder()
    {
        GameObject pile = MoneyFactory.Create(World(), new Currency(2, 3, 4))!;

        Assert.Equal(MoneyFactory.MixedVnum, pile.Vnum);
        Assert.Equal(4, pile.Value[0]);
        Assert.Equal(3, pile.Value[1]);
        Assert.Equal(2, pile.Value[2]);
        Assert.Equal((2 * 10_000) + (3 * 100) + 4, pile.Cost);
    }

    [Fact]
    public void MoneyFactory_AnEmptyPurseMakesNothing()
    {
        Assert.Null(MoneyFactory.Create(World(), Currency.Zero));
    }

    [Fact]
    public void MoneyFactory_WithoutThePrototypesMakesNothing()
    {
        MudWorld empty = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        Assert.Null(MoneyFactory.Create(empty, new Currency(1, 1, 1)));
    }

    [Fact]
    public void ValueOf_ReadsTheThreeSlotsBack()
    {
        GameObject pile = MoneyFactory.Create(World(), new Currency(2, 3, 4))!;

        Assert.Equal(new Currency(2, 3, 4), MoneyFactory.ValueOf(pile));
    }

    [Fact]
    public void Get_CoinsBanksThemAndDestroysTheObject()
    {
        MudWorld world = World();
        Character ch = Player(world);

        GameObject coins = MoneyFactory.Create(world, new Currency(0, 2, 3))!;
        world.AddGameObject(coins);
        world.GetRoom(3001)!.AddObject(coins);

        string output = CommandFixtures.Run(world, ch, "get coins");

        Assert.Contains("You get", output);
        Assert.Equal(new Currency(0, 2, 3), ch.Currency);
        Assert.DoesNotContain(coins, world.GameObjects);
        Assert.Null(ch.Carrying);
    }

    [Fact]
    public void Drop_CoinsLeavesAMoneyObjectInTheRoom()
    {
        MudWorld world = World();
        Character ch = Player(world);
        ch.Currency = new Currency(0, 0, 100);

        string output = CommandFixtures.Run(world, ch, "drop 40 coins");

        Assert.Contains("You drop 40 silver.", output);
        Assert.Equal(60, ch.Currency.Silver);

        GameObject pile = world.GetRoom(3001)!.Contents!;
        Assert.Equal(ItemTypes.Money, pile.Prototype.ItemType);
        Assert.Equal(new Currency(0, 0, 40), MoneyFactory.ValueOf(pile));
    }

    [Fact]
    public void Drop_MoreCoinsThanCarried_IsRefused()
    {
        MudWorld world = World();
        Character ch = Player(world);
        ch.Currency = new Currency(0, 0, 10);

        Assert.Contains("You don't have that much silver.", CommandFixtures.Run(world, ch, "drop 40 coins"));
        Assert.Equal(10, ch.Currency.Silver);
    }

    [Fact]
    public void Give_CoinsMovesThemBetweenPurses()
    {
        MudWorld world = World();
        Character ch = Player(world);
        Character other = CommandFixtures.CreatePlayer(world, "Other", world.GetRoom(3001)!, level: 10);
        ch.Currency = new Currency(0, 0, 500);

        string output = CommandFixtures.Run(world, ch, "give 200 coins other");

        Assert.Contains("You give Other 200 silver.", output);
        Assert.Equal(300, ch.Currency.TotalSilver);
        Assert.Equal(200, other.Currency.TotalSilver);
    }

    [Fact]
    public void Give_AnObjectMovesItAndItsSlotChecksApply()
    {
        MudWorld world = World();
        Character ch = Player(world);
        Character other = CommandFixtures.CreatePlayer(world, "Helper", world.GetRoom(3001)!, level: 10);

        GameObject rock = new(new ObjectData
        {
            Vnum = 3120,
            Name = "rock",
            ShortDescription = "a rock",
            Description = "",
            WearFlags = WearFlags.Take,
        });

        world.AddGameObject(rock);
        ch.AddCarried(rock);

        CommandFixtures.Run(world, ch, "give rock helper");

        Assert.Null(ch.Carrying);
        Assert.Same(rock, other.Carrying);
    }

    [Fact]
    public void Split_DividesEvenlyAndKeepsTheLooseSilver()
    {
        MudWorld world = World();
        Character ch = Player(world);
        Character second = CommandFixtures.CreatePlayer(world, "Second", world.GetRoom(3001)!, level: 10);
        Character third = CommandFixtures.CreatePlayer(world, "Third", world.GetRoom(3001)!, level: 10);

        second.Leader = ch;
        third.Leader = ch;
        ch.Currency = new Currency(0, 0, 100);

        CommandFixtures.Run(world, ch, "split 100");

        // Three members, so 33 each and the splitter keeps the extra silver.
        Assert.Equal(34, ch.Currency.Silver);
        Assert.Equal(33, second.Currency.Silver);
        Assert.Equal(33, third.Currency.Silver);
    }

    [Fact]
    public void Split_Alone_KeepsItAll()
    {
        MudWorld world = World();
        Character ch = Player(world);
        ch.Currency = new Currency(0, 0, 100);

        Assert.Contains("Just keep it all.", CommandFixtures.Run(world, ch, "split 50"));
        Assert.Equal(100, ch.Currency.Silver);
    }

    [Fact]
    public void Split_WithNothingToSplit_SaysSo()
    {
        MudWorld world = World();
        Character ch = Player(world);

        Assert.Contains("Split how much?", CommandFixtures.Run(world, ch, "split"));
    }

    [Fact]
    public void Sacrifice_PaysThreeSilverPerLevel()
    {
        MudWorld world = World();
        Character ch = Player(world);

        GameObject rock = new(new ObjectData
        {
            Vnum = 3121,
            Name = "rock",
            ShortDescription = "a big rock",
            Description = "",
            WearFlags = WearFlags.Take,
            Level = 10,
            Cost = 100,
        });

        world.AddGameObject(rock);
        world.GetRoom(3001)!.AddObject(rock);

        string output = CommandFixtures.Run(world, ch, "sacrifice rock");

        Assert.Contains("30", output);
        Assert.Equal(30, ch.Currency.Silver);
        Assert.DoesNotContain(rock, world.GameObjects);
    }

    [Fact]
    public void Sacrifice_Yourself_IsAJoke()
    {
        MudWorld world = World();
        Character ch = Player(world);

        string output = CommandFixtures.Run(world, ch, "sacrifice tester");

        // The refusal to accept the offer goes to the caster; the room hears the offer.
        Assert.Contains("appreciates your offer", output);
        Assert.Equal(0, ch.Currency.Silver);
    }

    [Fact]
    public void Sacrifice_AStuffedPlayerCorpse_IsRefused()
    {
        MudWorld world = World();
        Character ch = Player(world);

        GameObject corpse = GameObject.FromPrototype(world.GetObjectPrototype(ObjectVnums.CorpsePlayer)!);
        GameObject loot = new(new ObjectData
        {
            Vnum = 3122,
            Name = "ring",
            ShortDescription = "a ring",
            Description = "",
            WearFlags = WearFlags.Take,
        });

        world.AddGameObject(corpse);
        world.AddGameObject(loot);
        corpse.AddContent(loot);
        world.GetRoom(3001)!.AddObject(corpse);

        Assert.Contains("wouldn't like that", CommandFixtures.Run(world, ch, "sacrifice corpse"));
        Assert.Contains(corpse, world.GameObjects);
    }

    [Fact]
    public void MakeCorpse_MovesBelongingsAndPurseIntoTheBodyAndNamesIt()
    {
        MudWorld world = World();
        Room room = world.GetRoom(3001)!;
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        Character killer = Player(world);

        guard.Level = 7;
        guard.Currency = new Currency(0, 1, 5);

        GameObject sword = new(new ObjectData
        {
            Vnum = 3130,
            Name = "sword",
            ShortDescription = "a rusty sword",
            Description = "",
            WearFlags = WearFlags.Take,
        });

        world.AddGameObject(sword);
        guard.AddCarried(sword);

        RecordingSink sink = new();
        new Fight(world, sink, new ScriptedRandom(4)).RawKill(guard, killer);

        GameObject corpse = room.Contents!;
        Assert.Equal(ObjectVnums.CorpseNpc, corpse.Vnum);
        Assert.Equal("the corpse of the guard", corpse.ShortDescription);
        Assert.Equal(7, corpse.Level);
        Assert.Equal(0, corpse.Cost);
        Assert.False(guard.Currency != Currency.Zero);

        // The sword and a pile of coins are inside.
        bool coinsInside = false;

        foreach (GameObject item in ContentsOf(corpse))
        {
            coinsInside |= item.Prototype.ItemType == ItemTypes.Money;
        }

        Assert.Contains(sword, ContentsOf(corpse));
        Assert.True(coinsInside);
        Assert.DoesNotContain(guard, world.Characters);
    }

    [Fact]
    public void MakeCorpse_WithoutABodyLeavesNothingBehind()
    {
        MudWorld world = World();
        Room room = world.GetRoom(3001)!;
        Character ghost = CommandFixtures.CreateMobile(world, "wisp", "a wisp", room);
        ghost.Act |= ActFlags.NoBody;

        RecordingSink sink = new();
        new Fight(world, sink, new ScriptedRandom(4)).RawKill(ghost, Player(world));

        Assert.Null(room.Contents);
    }

    [Fact]
    public void MakeCorpse_APlayerCorpseRemembersTheOwner()
    {
        MudWorld world = World();
        Room arena = world.GetRoom(3001)!;
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", arena, level: 10);
        Character killer = CommandFixtures.CreatePlayer(world, "Killer", arena, level: 10);

        victim.Clan = 1;
        killer.Clan = 2;
        victim.Currency = new Currency(0, 0, 100);

        RecordingSink sink = new();
        new Fight(world, sink, new ScriptedRandom(4)).RawKill(victim, killer);

        GameObject corpse = arena.Contents!;
        Assert.Equal(ObjectVnums.CorpsePlayer, corpse.Vnum);
        Assert.Equal("Victim", corpse.Owner);
        Assert.Equal("Killer", corpse.Killer);

        // Half the purse goes into the body and half stays with the character.
        GameObject coins = corpse.Contains!;
        Assert.Equal(50, MoneyFactory.ValueOf(coins).Silver);
        Assert.Equal(50, victim.Currency.Silver);
    }

    [Fact]
    public void Get_FromAnotherPlayersCorpse_IsRefused()
    {
        MudWorld world = World();
        Room room = world.GetRoom(3001)!;
        Character looter = Player(world);
        CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);

        GameObject corpse = GameObject.FromPrototype(world.GetObjectPrototype(ObjectVnums.CorpsePlayer)!);
        corpse.Owner = "Victim";
        world.AddGameObject(corpse);
        room.AddObject(corpse);

        GameObject loot = new(new ObjectData
        {
            Vnum = 3131,
            Name = "gem",
            ShortDescription = "a gem",
            Description = "",
            WearFlags = WearFlags.Take,
        });

        world.AddGameObject(loot);
        corpse.AddContent(loot);

        Assert.Contains(
            "Corpse looting is not permitted.",
            CommandFixtures.Run(world, looter, "get gem corpse"));
    }

    [Fact]
    public void Get_FromYourOwnCorpse_IsAllowed()
    {
        MudWorld world = World();
        Room room = world.GetRoom(3001)!;
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room, level: 10);

        GameObject corpse = GameObject.FromPrototype(world.GetObjectPrototype(ObjectVnums.CorpsePlayer)!);
        corpse.Owner = "Victim";
        world.AddGameObject(corpse);
        room.AddObject(corpse);

        GameObject loot = new(new ObjectData
        {
            Vnum = 3132,
            Name = "gem",
            ShortDescription = "a gem",
            Description = "",
            WearFlags = WearFlags.Take,
        });

        world.AddGameObject(loot);
        corpse.AddContent(loot);

        CommandFixtures.Run(world, victim, "get gem corpse");

        Assert.Same(loot, victim.Carrying);
    }

    [Fact]
    public void Get_ASecondQuestItem_IsRefused()
    {
        MudWorld world = World();
        Room room = world.GetRoom(3001)!;
        Character taker = Player(world);

        QuestItem(world, taker, 5000, "writ", "a quest writ");

        GameObject seal = QuestItem(world, room, 5001, "seal", "a quest seal");

        Assert.Contains(
            "a quest seal: You already have a quest item.",
            CommandFixtures.Run(world, taker, "get seal"));
        Assert.Same(room, seal.InRoom);
    }

    [Fact]
    public void Get_AnOrdinaryItemAlongsideAQuestItem_IsAllowed()
    {
        MudWorld world = World();
        Room room = world.GetRoom(3001)!;
        Character taker = Player(world);

        QuestItem(world, taker, 5000, "writ", "a quest writ");

        GameObject gem = new(new ObjectData
        {
            Vnum = 3132,
            Name = "gem",
            ShortDescription = "a gem",
            Description = "",
            WearFlags = WearFlags.Take,
        });

        world.AddGameObject(gem);
        room.AddObject(gem);

        CommandFixtures.Run(world, taker, "get gem");

        Assert.Same(gem, taker.Carrying);
    }

    [Fact]
    public void Get_AQuestItemWithNoneCarried_IsAllowed()
    {
        MudWorld world = World();
        Room room = world.GetRoom(3001)!;
        Character taker = Player(world);

        GameObject writ = QuestItem(world, room, 5000, "writ", "a quest writ");

        CommandFixtures.Run(world, taker, "get writ");

        Assert.Same(writ, taker.Carrying);
    }

    [Fact]
    public void CanQuest_AMobileHasNoDescriptorAndIsAllowedThrough()
    {
        MudWorld world = World();
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", world.GetRoom(3001)!);
        Character taker = Player(world);

        QuestItem(world, mobile, 5000, "writ", "a quest writ");
        QuestItem(world, taker, 5001, "seal", "a quest seal");

        Assert.True(LootRights.CanQuest(mobile));
        Assert.False(LootRights.CanQuest(taker));
    }

    [Fact]
    public void DeathCry_ReachesTheNeighbouringRooms()
    {
        MudWorld world = World();
        Room room = world.GetRoom(3001)!;
        Room next = world.GetRoom(3002)!;
        CommandFixtures.Link(room, Directions.North, next);

        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        Character witness = CommandFixtures.CreatePlayer(world, "Witness", next, level: 10);

        RecordingSink sink = new();
        new Fight(world, sink, new ScriptedRandom(4)).DeathCry(guard);

        Assert.Contains("death cry", sink.TextFor(witness));
    }

    private static IEnumerable<GameObject> ContentsOf(GameObject container)
    {
        for (GameObject? item = container.Contains; item is not null; item = item.NextContent)
        {
            yield return item;
        }
    }

    private static Character Player(MudWorld world) =>
        CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!, level: 10);

    /// <summary>Puts one quest item into a character's hands or a room's floor.</summary>
    /// <param name="world">World to register the instance in.</param>
    /// <param name="holder">Room to drop it in.</param>
    /// <param name="vnum">Instance vnum.</param>
    /// <param name="name">Keyword list.</param>
    /// <param name="shortDescription">Short description.</param>
    /// <returns>The instance.</returns>
    private static GameObject QuestItem(
        MudWorld world,
        Room holder,
        int vnum,
        string name,
        string shortDescription) => Place(world, holder, vnum, name, shortDescription);

    private static GameObject QuestItem(
        MudWorld world,
        Character holder,
        int vnum,
        string name,
        string shortDescription) => Place(world, holder, vnum, name, shortDescription);

    private static GameObject Place(
        MudWorld world,
        Room holder,
        int vnum,
        string name,
        string shortDescription)
    {
        GameObject item = Build(vnum, name, shortDescription);

        world.AddGameObject(item);
        holder.AddObject(item);

        return item;
    }

    private static GameObject Place(
        MudWorld world,
        Character holder,
        int vnum,
        string name,
        string shortDescription)
    {
        GameObject item = Build(vnum, name, shortDescription);

        world.AddGameObject(item);
        holder.AddCarried(item);

        return item;
    }

    private static GameObject Build(int vnum, string name, string shortDescription) =>
        new(new ObjectData
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = "",
            WearFlags = WearFlags.Take,
            ExtraFlags = ExtraFlags.Quest,
        });

    /// <summary>
    /// A world with the limbo prototypes the money and corpse code needs: the seven coin
    /// objects, the two corpses, and the body parts.
    /// </summary>
    private static MudWorld World()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));

        Register(world, 1, "coin silver gcash", "a silver coin", "One miserable silver coin.", ItemTypes.Money);
        Register(world, 2, "coin gold gcash", "a gold coin", "One valuable gold coin.", ItemTypes.Money);
        Register(world, 3, "coins gold gcash", "%d gold coins", "A pile of gold coins.", ItemTypes.Money);
        Register(world, 4, "coins silver gcash", "%d silver coins", "A pile of silver coins.", ItemTypes.Money);
        Register(world, 5, "coins money gcash", "a pile of money", "A pile of money.", ItemTypes.Money);
        Register(world, 6, "coins platinum gcash", "a platinum coin", "One valuable platinum coin.", ItemTypes.Money);
        Register(world, 7, "coins platinum gcash", "%d platinum coins", "A pile of platinum coins.", ItemTypes.Money);

        Register(world, ObjectVnums.CorpseNpc, "corpse", "the corpse of %s", "The corpse of %s is lying here.", ItemTypes.CorpseNpc, WearFlags.Take);
        Register(world, ObjectVnums.CorpsePlayer, "corpse", "the corpse of %s", "The corpse of %s is lying here.", ItemTypes.CorpsePlayer, WearFlags.Take);
        Register(world, ObjectVnums.SeveredHead, "%s head", "the head of %s", "The severed head of %s is lying here.", ItemTypes.Trash, WearFlags.Take);
        Register(world, ObjectVnums.TornHeart, "%s heart", "the heart of %s", "The torn-out heart of %s is lying here.", ItemTypes.Food, WearFlags.Take);
        Register(world, ObjectVnums.SlicedArm, "%s arm", "the arm of %s", "The sliced-off arm of %s is lying here.", ItemTypes.Food, WearFlags.Take);
        Register(world, ObjectVnums.SlicedLeg, "%s leg", "the leg of %s", "The sliced-off leg of %s is lying here.", ItemTypes.Food, WearFlags.Take);
        Register(world, ObjectVnums.Guts, "%s guts entrails", "the guts of %s", "A steaming pile of %s's entrails is lying here.", ItemTypes.Food, WearFlags.Take);
        Register(world, ObjectVnums.Brains, "%s brains brain", "the brains of %s", "The splattered brains of %s are lying here.", ItemTypes.Food, WearFlags.Take);
        Register(world, ObjectVnums.Blood, "pool blood", "a pool of blood", "A small pool of blood is here.", ItemTypes.Fountain, WearFlags.Take);

        return world;
    }

    private static void Register(
        MudWorld world,
        int vnum,
        string name,
        string shortDescription,
        string description,
        int itemType,
        WearFlags wear = WearFlags.Take) =>
        world.AddObjectPrototype(new ObjectData
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = description,
            ItemType = itemType,
            WearFlags = wear,
        });
}
