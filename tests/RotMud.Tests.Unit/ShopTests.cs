using RotMud.Commands.Interp;
using RotMud.Commands.Money;
using RotMud.Core.Commerce;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Tests.Unit;

/// <summary>
/// The shop layer: the four trade verbs, the price arithmetic behind them, the keeper's
/// refusals, and the protection a shopkeeper enjoys in a fight.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ShopTests
{
    [Fact]
    public void List_ShowsTheStockWithLevelPriceAndQuantity()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();

        for (int i = 0; i < 3; i++)
        {
            Stock(world, keeper, Sword(world, level: 10, cost: 500));
        }

        RecordingSink sink = Run(world, ch, "list");

        Assert.Contains("[Lv Price Qty] Item", sink.TextFor(ch));
        Assert.Contains("03 ] a long sword", sink.TextFor(ch));
    }

    [Fact]
    public void List_AnEmptyShopSaysSo()
    {
        (MudWorld world, Character ch, _) = Shop();

        Assert.Contains("You can't buy anything here.", Run(world, ch, "list").TextFor(ch));
    }

    [Fact]
    public void List_AnUnlimitedLineShowsNoQuantity()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();
        GameObject sword = Sword(world, level: 10, cost: 500);
        sword.ExtraFlags |= ExtraFlags.Inventory;
        Stock(world, keeper, sword);

        Assert.Contains("-- ] a long sword", Run(world, ch, "list").TextFor(ch));
    }

    [Fact]
    public void List_WithoutAKeeperSaysYouCannotDoThatHere()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", world.GetRoom(3001)!, level: 10);

        Assert.Contains("You can't do that here.", Run(world, ch, "list").TextFor(ch));
    }

    [Fact]
    public void Buy_MovesTheItemAndTheMoney()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();
        ch.Currency = new Currency(0, 10, 0);
        Stock(world, keeper, Sword(world, level: 5, cost: 500));

        RecordingSink sink = Run(world, ch, "buy sword");

        Assert.Contains("You buy a long sword for {g500{x silver.", sink.TextFor(ch));
        Assert.NotNull(ch.Carrying);
        Assert.Equal(500, ch.Currency.TotalSilver);
        Assert.Equal(500, keeper.Currency.TotalSilver);
        Assert.Null(keeper.Carrying);
    }

    [Fact]
    public void Buy_ChargesTheShopsProfitRate()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(profitBuy: 150);
        ch.Currency = new Currency(0, 10, 0);
        Stock(world, keeper, Sword(world, level: 5, cost: 500));

        Run(world, ch, "buy sword");

        Assert.Equal(750, keeper.Currency.TotalSilver);
    }

    [Fact]
    public void Buy_RefusesMoreThanTheShelfHolds()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();
        ch.Currency = new Currency(0, 100, 0);
        Stock(world, keeper, Sword(world, level: 5, cost: 500));

        RecordingSink sink = Run(world, ch, "buy 3*sword");

        Assert.Contains("I don't have that many in stock", sink.TextFor(ch));
        Assert.Same(keeper, ch.Reply);
    }

    [Fact]
    public void Buy_RefusesWhatTheShopDoesNotSell()
    {
        (MudWorld world, Character ch, _) = Shop();

        RecordingSink sink = Run(world, ch, "buy sword");

        Assert.Contains("I don't sell that", sink.TextFor(ch));
    }

    [Fact]
    public void Buy_RefusesWhenThePurseIsShort()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();
        ch.Currency = new Currency(0, 0, 10);
        Stock(world, keeper, Sword(world, level: 5, cost: 500));

        RecordingSink sink = Run(world, ch, "buy sword");

        Assert.Contains("You can't afford to buy", sink.TextFor(ch));
        Assert.Null(ch.Carrying);
    }

    [Fact]
    public void Buy_IgnoresTheLevelGateBelowTheClassTierForCheapGear()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();
        ch.Class = 3;
        ch.Currency = new Currency(0, 10, 0);
        Stock(world, keeper, Sword(world, level: 15, cost: 500));

        Run(world, ch, "buy sword");

        Assert.NotNull(ch.Carrying);
    }

    [Fact]
    public void Buy_RefusesHighLevelGearForALowLevelCharacter()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();
        ch.Class = 3;
        ch.Currency = new Currency(0, 100, 0);
        Stock(world, keeper, Sword(world, level: 25, cost: 500));

        RecordingSink sink = Run(world, ch, "buy sword");

        Assert.Contains("You can't use", sink.TextFor(ch));
        Assert.Null(ch.Carrying);
    }

    [Fact]
    public void Buy_ANegativeCountIsRefusedAndProvokesTheKeeper()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();
        Stock(world, keeper, Sword(world, level: 5, cost: 500));

        RecordingSink sink = Run(world, ch, "buy -1*sword");

        Assert.Contains("Nice try, jackass!", sink.TextFor(ch));
    }

    [Fact]
    public void Sell_MovesTheItemAndPaysTheSellRate()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(profitSell: 50);
        GameObject sword = Sword(world, level: 5, cost: 500);
        ch.AddCarried(sword);
        keeper.Currency = new Currency(0, 10, 0);

        RecordingSink sink = Run(world, ch, "sell sword");

        Assert.Contains("You sell a long sword for {g250{x silver pieces.", sink.TextFor(ch));
        Assert.Equal(250, ch.Currency.TotalSilver);
        Assert.Null(ch.Carrying);
        Assert.Same(sword, keeper.Carrying);
        Assert.True(sword.Timer >= 50);
    }

    [Fact]
    public void Sell_RefusesAnItemTheShopDoesNotBuy()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(buyTypes: [ItemTypes.Armor]);
        ch.AddCarried(Sword(world, level: 5, cost: 500));

        RecordingSink sink = Run(world, ch, "sell sword");

        Assert.Contains("looks uninterested", sink.TextFor(ch));
        Assert.NotNull(ch.Carrying);
    }

    [Fact]
    public void Sell_PaysThreeQuartersWhenTheShopAlreadyStockedOne()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(profitSell: 100);
        Stock(world, keeper, Sword(world, level: 5, cost: 500));
        keeper.Currency = new Currency(0, 100, 0);

        ch.AddCarried(Sword(world, level: 5, cost: 500));
        Run(world, ch, "sell sword");

        Assert.Equal(375, ch.Currency.TotalSilver);
    }

    [Fact]
    public void Sell_PaysHalfWhenTheShopHasAnUnlimitedLineOfThem()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(profitSell: 100);
        GameObject twin = Sword(world, level: 5, cost: 500);
        twin.ExtraFlags |= ExtraFlags.Inventory;
        Stock(world, keeper, twin);
        keeper.Currency = new Currency(0, 100, 0);

        ch.AddCarried(Sword(world, level: 5, cost: 500));
        Run(world, ch, "sell sword");

        Assert.Equal(250, ch.Currency.TotalSilver);
    }

    [Fact]
    public void Sell_RefusesWhenTheKeeperCannotAffordIt()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(profitSell: 100);
        ch.AddCarried(Sword(world, level: 5, cost: 5000));

        RecordingSink sink = Run(world, ch, "sell sword");

        Assert.Contains("don't have enough wealth", sink.TextFor(ch));
        Assert.NotNull(ch.Carrying);
    }

    [Fact]
    public void Sell_RefusesANoDropItem()
    {
        (MudWorld world, Character ch, _) = Shop();
        GameObject sword = Sword(world, level: 5, cost: 500);
        sword.ExtraFlags |= ExtraFlags.NoDrop;
        ch.AddCarried(sword);

        Assert.Contains("You can't let go of it", Run(world, ch, "sell sword").TextFor(ch));
    }

    [Fact]
    public void Sell_RefusesAWornItem()
    {
        (MudWorld world, Character ch, _) = Shop();
        GameObject sword = Sword(world, level: 5, cost: 500);
        ch.AddCarried(sword);
        ch.Wear(sword, WearSlots.Wield);

        RecordingSink sink = Run(world, ch, "sell sword");

        Assert.Contains("You don't have that item", sink.TextFor(ch));
        Assert.Same(sword, ch.GetEquipment(WearSlots.Wield));
    }

    [Fact]
    public void Value_QuotesTheSellPrice()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(profitSell: 50);
        ch.AddCarried(Sword(world, level: 5, cost: 500));

        RecordingSink sink = Run(world, ch, "value sword");

        Assert.Contains("I'll give you {g250 silver coins{a for a long sword", sink.TextFor(ch));
        Assert.Same(keeper, ch.Reply);
        Assert.NotNull(ch.Carrying);
    }

    [Fact]
    public void Value_WithoutANameAsks()
    {
        (MudWorld world, Character ch, _) = Shop();

        Assert.Contains("Value what?", Run(world, ch, "value").TextFor(ch));
    }

    [Fact]
    public void Pricing_ScalesAWandByItsRemainingCharges()
    {
        (MudWorld world, Character _, Character keeper) = Shop(profitBuy: 100);
        GameObject wand = new(new ObjectData
        {
            Vnum = 3600,
            Name = "wand",
            ShortDescription = "a wand",
            Description = "",
            ItemType = ItemTypes.Wand,
            Cost = 1000,
            Value = [0, 10, 5, 0, 0],
        });

        world.AddGameObject(wand);

        ShopData shop = world.GetShop(keeper.Prototype!.Vnum)!;

        Assert.Equal(500, ShopPricing.BuyCost(shop, wand));
    }

    [Fact]
    public void Pricing_AWandWithNoChargesAtAllIsAQuarterPrice()
    {
        (MudWorld world, Character _, Character keeper) = Shop(profitBuy: 100);
        GameObject wand = new(new ObjectData
        {
            Vnum = 3601,
            Name = "wand",
            ShortDescription = "a wand",
            Description = "",
            ItemType = ItemTypes.Wand,
            Cost = 1000,
            Value = [0, 0, 0, 0, 0],
        });

        world.AddGameObject(wand);

        ShopData shop = world.GetShop(keeper.Prototype!.Vnum)!;

        Assert.Equal(250, ShopPricing.BuyCost(shop, wand));
    }

    [Fact]
    public void IsSafe_ProtectsAShopkeeper()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();

        RotMud.Commands.Combat.Fight fight = new(world, new RecordingSink(), new ScriptedRandom(0));

        Assert.True(fight.IsSafe(ch, keeper));
    }

    [Fact]
    public void Buy_RefusesBeforeTheShopOpens()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(openHour: 9, closeHour: 17);
        world.Time.Hour = 8;
        ch.Currency = new Currency(0, 10, 0);
        Stock(world, keeper, Sword(world, level: 5, cost: 500));

        RecordingSink sink = Run(world, ch, "buy sword");

        Assert.Contains("Sorry, I am closed. Come back later.", sink.TextFor(ch));
        Assert.Null(ch.Carrying);
        Assert.Equal(1000, ch.Currency.TotalSilver);
    }

    [Fact]
    public void Buy_RefusesAfterTheShopCloses()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(openHour: 9, closeHour: 17);
        world.Time.Hour = 18;
        ch.Currency = new Currency(0, 10, 0);
        Stock(world, keeper, Sword(world, level: 5, cost: 500));

        RecordingSink sink = Run(world, ch, "buy sword");

        Assert.Contains("Sorry, I am closed. Come back tomorrow.", sink.TextFor(ch));
        Assert.Null(ch.Carrying);
    }

    [Fact]
    public void Buy_TradesAtTheClosingHour()
    {
        (MudWorld world, Character ch, Character keeper) = Shop(openHour: 9, closeHour: 17);
        world.Time.Hour = 17;
        ch.Currency = new Currency(0, 10, 0);
        Stock(world, keeper, Sword(world, level: 5, cost: 500));

        Run(world, ch, "buy sword");

        Assert.NotNull(ch.Carrying);
        Assert.Equal(500, ch.Currency.TotalSilver);
    }

    [Fact]
    public void Give_ToAMoneyChangerRefusesAndHandsTheCoinsBack()
    {
        (MudWorld world, Character ch, Character keeper) = Shop();
        keeper.Act |= ActFlags.IsChanger;
        ch.Currency = new Currency(0, 10, 0);

        RecordingSink sink = new();
        CommandContext context = new(ch, world, sink, new ScriptedRandom(0));
        new Interpreter().Execute(context, "give 5 gold grendel");

        Assert.Contains("I no longer provide this service", sink.TextFor(ch));
        Assert.Equal(1000, ch.Currency.TotalSilver);
        Assert.Equal(0, keeper.Currency.TotalSilver);
    }

    private static (MudWorld World, Character Character, Character Keeper) Shop(
        int profitBuy = 100,
        int profitSell = 100,
        int[]? buyTypes = null,
        int openHour = 0,
        int closeHour = 23)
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

        Area area = new(new AreaHeader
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
                    BuyTypes = buyTypes ?? [ItemTypes.Weapon, 0, 0, 0, 0],
                    ProfitBuy = profitBuy,
                    ProfitSell = profitSell,
                    OpenHour = openHour,
                    CloseHour = closeHour,
                },
            ],
        };

        world.AddArea(area);

        Character ch = CommandFixtures.CreatePlayer(world, "Hero", room, level: 10);
        Character keeper = Character.FromPrototype(prototype, world.NewCharacterId(), new ScriptedRandom(0));

        world.AddCharacter(keeper);
        room.AddCharacter(keeper);

        return (world, ch, keeper);
    }

    /// <summary>
    /// Instances one sword from the shared prototype for that vnum, the way a loaded world
    /// would, so two swords of the same vnum compare equal by prototype.
    /// </summary>
    private static GameObject Sword(MudWorld world, int level, int cost)
    {
        if (world.GetObjectPrototype(3200) is not ObjectData prototype)
        {
            prototype = new ObjectData
            {
                Vnum = 3200,
                Name = "sword",
                ShortDescription = "a long sword",
                Description = "",
                ItemType = ItemTypes.Weapon,
                Cost = cost,
                Level = level,
                Value = [1, 2, 6, 3, 0],
            };

            world.AddObjectPrototype(prototype);
        }

        GameObject sword = new(prototype);

        world.AddGameObject(sword);

        return sword;
    }

    private static void Stock(MudWorld world, Character keeper, GameObject item) =>
        RotMud.Commands.Commerce.Shop.Stock(world, keeper, item);

    private static RecordingSink Run(MudWorld world, Character ch, string line)
    {
        RecordingSink sink = new();
        CommandContext context = new(ch, world, sink, new ScriptedRandom(0));
        new Interpreter().Execute(context, line);

        return sink;
    }
}
