// Ported from RoT 1.4 (ROT1_4Src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Commerce;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Commerce;

/// <summary>
/// The four trade verbs: <c>list</c>, <c>buy</c>, <c>sell</c>, and <c>value</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Most refusals here are the keeper speaking rather than the game, which is why each one sets
/// the customer's reply address: a player who wants to argue can <c>reply</c> without
/// retyping the name.
/// </para>
/// <para>
/// A pet shop is the exception. There is no keeper to argue with: the room flag
/// <c>ROOM_PET_SHOP</c> turns <c>list</c> and <c>buy</c> into a view of the mobiles one room
/// up, and the price is a formula rather than a shop's rate.
/// </para>
/// </remarks>
public static class ShopCommands
{
    /// <summary>Learning multiplier for a price that was haggled down.</summary>
    private const int HaggleMultiplier = 4;

    /// <summary>Most copies one <c>buy</c> line will hand over.</summary>
    /// <remarks>
    /// The source has no such cap, but its count comes from <c>atoi</c> and is narrowed into the
    /// capacity arithmetic. The cap is far above any carry limit, so it only turns an absurd or
    /// corrupt count into the refusal the source gives a negative one.
    /// </remarks>
    private const int MaximumPurchaseCount = 1000;

    /// <summary><c>act_obj.c:3386</c>'s hardcoded New Thalos pet shop room.</summary>
    private const int NewThalosPetShop = 9621;

    /// <summary>The stock room the New Thalos pet shop points at instead of the next vnum.</summary>
    private const int NewThalosPetStock = 9706;

    /// <summary>Runs <c>list</c>, the <c>do_list</c> port from <c>act_obj.c:3638</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional keyword filter.</param>
    public static void List(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if ((ch.InRoom?.Flags & RoomFlags.PetShop) != 0)
        {
            ListPets(context, ch);
            return;
        }

        if (Shop.FindKeeper(context, ch) is not Character keeper
            || context.World.GetShop(keeper.Prototype!.Vnum) is not ShopData shop)
        {
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);
        bool found = false;

        for (GameObject? item = keeper.Carrying; item is not null; item = item.NextContent)
        {
            if (item.WearLoc != WearSlots.None
                || !Visibility.CanSeeObject(ch, item)
                || (!name.IsEmpty && !KeywordResolver.IsName(name, item.Keywords)))
            {
                continue;
            }

            int cost = ShopPricing.BuyCost(shop, item);

            if (cost <= 0)
            {
                continue;
            }

            if (!found)
            {
                found = true;
                SendToCharacter.WriteLine(context, "[Lv Price Qty] Item");
            }

            if ((item.ExtraFlags & ExtraFlags.Inventory) != 0)
            {
                ListLine(context, item.Level, cost, quantity: null, item.ShortDescription);
                continue;
            }

            int count = 1;

            while (item.NextContent is GameObject next
                && ReferenceEquals(next.Prototype, item.Prototype)
                && string.Equals(next.ShortDescription, item.ShortDescription, StringComparison.Ordinal))
            {
                item = next;
                count++;
            }

            ListLine(context, item.Level, cost, count, item.ShortDescription);
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, "You can't buy anything here.");
        }
    }

    /// <summary>Runs <c>buy</c>, the <c>do_buy</c> port from <c>act_obj.c:3358</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Item keyword list, optionally led by a count.</param>
    public static void Buy(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        if (text.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Buy what?");
            return;
        }

        if ((ch.InRoom?.Flags & RoomFlags.PetShop) != 0)
        {
            BuyPet(context, ch, text);
            return;
        }

        if (Shop.FindKeeper(context, ch) is not Character keeper
            || context.World.GetShop(keeper.Prototype!.Vnum) is not ShopData shop)
        {
            return;
        }

        int number = ArgumentReader.MultArgument(text, out ReadOnlySpan<char> name);
        GameObject? item = Shop.FindStock(keeper, ch, name);
        int cost = item is null ? 0 : ShopPricing.BuyCost(shop, item);

        if (item is null || cost <= 0 || !Visibility.CanSeeObject(ch, item))
        {
            Refuse(context, keeper, ch, "$n tells you '{aI don't sell that -- try '{Mlist{a'{x'.");
            return;
        }

        if (number < 0 || number > MaximumPurchaseCount)
        {
            Refuse(context, keeper, ch, "$n tells you '{aNice try, jackass!{x'.");

            Fight fight = new(context.World, context.Sink, context.Generator);
            fight.MultiHit(keeper, ch, AttackTable.TypeUndefined);
            return;
        }

        if (number == 0)
        {
            number = 1;
        }

        if ((item.ExtraFlags & ExtraFlags.Inventory) == 0 && CountStock(item) < number)
        {
            Refuse(context, keeper, ch, "$n tells you '{aI don't have that many in stock{x'.");
            return;
        }

        long asking = (long)cost * number;

        if (!ch.Currency.CanAfford(asking))
        {
            if (number > 1)
            {
                Refuse(context, keeper, ch, "$n tells you '{aYou can't afford to buy that many{x'.");
            }
            else
            {
                Shop.KeeperSays(context, keeper, ch, "$n tells you '{aYou can't afford to buy $p{x'.", item);
                ch.Reply = keeper;
            }

            return;
        }

        bool tooHighLevel = ch.Class < Levels.TierClassMinimum
            ? item.Level > ch.Level && item.Level > 19
            : item.Level > ch.Level && item.Level > 27;

        if (tooHighLevel)
        {
            Shop.KeeperSays(context, keeper, ch, "$n tells you '{aYou can't use $p {ayet{x'.", item);
            ch.Reply = keeper;
            return;
        }

        // The count and the per-item figures are multiplied in `long`: both are unbounded ints, and
        // a wrapped product would pass the gate that is supposed to stop the purchase.
        if (ch.CarryNumber + ((long)number * item.TotalNumber) > ch.CarryCapacityNumber)
        {
            SendToCharacter.WriteLine(context, "You can't carry that many items.");
            return;
        }

        if (ch.CarryWeight + ((long)number * item.TotalWeight) > ch.CarryCapacityWeight)
        {
            SendToCharacter.WriteLine(context, "You can't carry that much weight.");
            return;
        }

        int roll = Roll.Percent(context.Generator);

        if ((item.ExtraFlags & ExtraFlags.SellExtract) == 0
            && roll < CombatMath.SkillPercent(ch, ShopSkills.Haggle))
        {
            cost -= item.Cost / 2 * roll / 100;
            asking = (long)cost * number;
            Act.Write(context, "You haggle with $N.", ActTarget.ToChar, keeper);
            SkillImprove.Check(context, ch, ShopSkills.Haggle, true, HaggleMultiplier);
        }

        string countText = number.ToString(CultureInfo.InvariantCulture);

        if (number > 1)
        {
            Act.Write(context, "$n buys $p[$t].", ActTarget.ToRoom, obj: item, text: countText);
            Act.Write(
                context,
                string.Concat("You buy $p[$t] for {g", asking.ToString(CultureInfo.InvariantCulture), "{x silver."),
                ActTarget.ToChar,
                obj: item,
                text: countText);
        }
        else
        {
            Act.Write(context, "$n buys $p.", ActTarget.ToRoom, obj: item);
            Act.Write(
                context,
                string.Concat("You buy $p for {g", ((long)cost).ToString(CultureInfo.InvariantCulture), "{x silver."),
                ActTarget.ToChar,
                obj: item);
        }

        Shop.Pay(ch, keeper, asking);

        for (int bought = 0; bought < number && item is not null; bought++)
        {
            GameObject sale;

            if ((item.ExtraFlags & ExtraFlags.Inventory) != 0)
            {
                sale = GameObject.FromPrototype(item.Prototype);
                context.World.AddGameObject(sale);
            }
            else
            {
                sale = item;
                item = item.NextContent;
                sale.Detach();
            }

            if (sale.Timer > 0 && (sale.ExtraFlags & ExtraFlags.HadTimer) == 0)
            {
                sale.Timer = 0;
            }

            sale.ExtraFlags &= ~ExtraFlags.HadTimer;
            sale.MoveToCharacter(ch);

            if (cost < sale.Cost)
            {
                sale.Cost = cost;
            }
        }
    }

    /// <summary>Runs <c>sell</c>, the <c>do_sell</c> port from <c>act_obj.c:3739</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Item keyword list.</param>
    public static void Sell(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Sell what?");
            return;
        }

        if (Shop.FindKeeper(context, ch) is not Character keeper
            || context.World.GetShop(keeper.Prototype!.Vnum) is not ShopData shop)
        {
            return;
        }

        GameObject? item = ObjectSearch.FindCarried(ch, name);

        if (item is null)
        {
            Refuse(context, keeper, ch, "$n tells you '{aYou don't have that item{x'.");
            return;
        }

        if ((item.ExtraFlags & ExtraFlags.NoDrop) != 0)
        {
            SendToCharacter.WriteLine(context, "{RYou can't let go of it{z!!{x");
            return;
        }

        if (!Visibility.CanSeeObject(keeper, item))
        {
            Shop.KeeperSays(context, keeper, ch, "$n doesn't see what you are offering.");
            return;
        }

        int cost = ShopPricing.SellCost(shop, item, keeper);

        if (cost <= 0)
        {
            Shop.KeeperSays(context, keeper, ch, "$n looks uninterested in $p.", item);
            return;
        }

        if (cost > keeper.Currency.TotalSilver)
        {
            Shop.KeeperSays(
                context,
                keeper,
                ch,
                "$n tells you '{aI'm afraid I don't have enough wealth to buy $p{x'.",
                item);

            return;
        }

        Act.Write(context, "$n sells $p.", ActTarget.ToRoom, obj: item);

        int roll = Roll.Percent(context.Generator);

        if ((item.ExtraFlags & ExtraFlags.SellExtract) == 0
            && roll < CombatMath.SkillPercent(ch, ShopSkills.Haggle))
        {
            SendToCharacter.WriteLine(context, "You haggle with the shopkeeper.");
            cost += item.Cost / 2 * roll / 100;
            cost = Math.Min(cost, 95 * ShopPricing.BuyCost(shop, item) / 100);
            cost = (int)Math.Min(cost, keeper.Currency.TotalSilver);
            SkillImprove.Check(context, ch, ShopSkills.Haggle, true, HaggleMultiplier);
        }

        Act.Write(
            context,
            string.Concat(
                "You sell $p for {g",
                cost.ToString(CultureInfo.InvariantCulture),
                cost == 1 ? "{x silver piece." : "{x silver pieces."),
            ActTarget.ToChar,
            obj: item);

        Shop.Pay(keeper, ch, cost);

        if (item.ItemType == ItemTypes.Trash
            || (item.ExtraFlags & ExtraFlags.SellExtract) != 0)
        {
            item.Detach();
            context.World.RemoveGameObject(item);
            return;
        }

        item.Detach();

        if (item.Timer != 0)
        {
            item.ExtraFlags |= ExtraFlags.HadTimer;
        }
        else
        {
            item.Timer = Roll.Range(context.Generator, 50, 100);
        }

        Shop.Stock(context.World, keeper, item);
    }

    /// <summary>Runs <c>value</c>, the <c>do_value</c> port from <c>act_obj.c:3848</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Item keyword list.</param>
    public static void Value(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Value what?");
            return;
        }

        if (Shop.FindKeeper(context, ch) is not Character keeper
            || context.World.GetShop(keeper.Prototype!.Vnum) is not ShopData shop)
        {
            return;
        }

        GameObject? item = ObjectSearch.FindCarried(ch, name);

        if (item is null)
        {
            Refuse(context, keeper, ch, "$n tells you '{aYou don't have that item{x'.");
            return;
        }

        if (!Visibility.CanSeeObject(keeper, item))
        {
            Shop.KeeperSays(context, keeper, ch, "$n doesn't see what you are offering.");
            return;
        }

        if ((item.ExtraFlags & ExtraFlags.NoDrop) != 0)
        {
            SendToCharacter.WriteLine(context, "You can't let go of it.");
            return;
        }

        int cost = ShopPricing.SellCost(shop, item, keeper);

        if (cost <= 0)
        {
            Shop.KeeperSays(context, keeper, ch, "$n looks uninterested in $p.", item);
            return;
        }

        string offer = string.Concat(
            cost.ToString(CultureInfo.InvariantCulture),
            cost == 1 ? " silver coin" : " silver coins");

        CommandContext keeperContext = new(keeper, context.World, context.Sink, context.Generator);
        Act.Write(
            keeperContext,
            "$n tells you '{aI'll give you {g$t{a for $p{x'.",
            ActTarget.ToVictim,
            ch,
            obj: item,
            text: offer);

        ch.Reply = keeper;
    }

    /// <summary>Writes a keeper's refusal and points the customer's reply at them.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="keeper">Shopkeeper speaking.</param>
    /// <param name="ch">Customer.</param>
    /// <param name="format">Sentence with <c>$n</c>.</param>
    private static void Refuse(
        in CommandContext context,
        Character keeper,
        Character ch,
        ReadOnlySpan<char> format)
    {
        Shop.KeeperSays(context, keeper, ch, format);
        ch.Reply = keeper;
    }

    /// <summary>How many of an item the shop has, counting its identical run.</summary>
    /// <param name="item">First item of the run.</param>
    /// <returns>The count, at least one.</returns>
    private static int CountStock(GameObject item)
    {
        int count = 1;

        for (GameObject? next = item.NextContent;
            next is not null
                && ReferenceEquals(next.Prototype, item.Prototype)
                && string.Equals(next.ShortDescription, item.ShortDescription, StringComparison.Ordinal);
            next = next.NextContent)
        {
            count++;
        }

        return count;
    }

    /// <summary>Writes one <c>list</c> row in the source's fixed columns.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="level">Item level.</param>
    /// <param name="cost">Asking price in silver.</param>
    /// <param name="quantity">Stock count, or null for an unlimited line.</param>
    /// <param name="shortDescription">Item name.</param>
    private static void ListLine(
        in CommandContext context,
        int level,
        int cost,
        int? quantity,
        string shortDescription)
    {
        string quantityText = quantity is int count
            ? count.ToString("00", CultureInfo.InvariantCulture)
            : "--";

        SendToCharacter.WriteLine(
            context,
            string.Concat(
                "[",
                level.ToString("00", CultureInfo.InvariantCulture),
                " ",
                cost.ToString("00000", CultureInfo.InvariantCulture),
                " ",
                quantityText,
                " ] ",
                shortDescription));
    }

    /// <summary>
    /// Lists the pets for sale, the <c>ROOM_PET_SHOP</c> branch of <c>do_list</c>
    /// (<c>act_obj.c:3642</c>).
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="ch">Customer.</param>
    /// <remarks>
    /// The stock is not on a shelf: it is a room full of charmed mobiles one vnum up, and the
    /// customer is shown that room's occupants. The price is the same formula the sale uses.
    /// </remarks>
    private static void ListPets(in CommandContext context, Character ch)
    {
        if (PetShopStock(context, ch) is not Room stock)
        {
            SendToCharacter.WriteLine(context, "You can't do that here.");
            return;
        }

        bool found = false;

        for (Character? pet = stock.People; pet is not null; pet = pet.NextInRoom)
        {
            if ((pet.Act & ActFlags.Pet) == 0)
            {
                continue;
            }

            if (!found)
            {
                found = true;
                SendToCharacter.WriteLine(context, "Pets for sale:");
            }

            int cost = PetPrice(pet);

            SendToCharacter.WriteLine(
                context,
                string.Concat(
                    "[",
                    pet.Level.ToString("00", CultureInfo.InvariantCulture),
                    "] ",
                    cost.ToString("00000000", CultureInfo.InvariantCulture),
                    " - ",
                    pet.ShortDescription));
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, "Sorry, we're out of pets right now.");
        }
    }

    /// <summary>
    /// Sells one pet, the <c>ROOM_PET_SHOP</c> branch of <c>do_buy</c>
    /// (<c>act_obj.c:3372</c>).
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="ch">Buyer.</param>
    /// <param name="argument">Pet keyword list, then an optional name for the pet.</param>
    private static void BuyPet(in CommandContext context, Character ch, ReadOnlySpan<char> argument)
    {
        if (ch.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> keyword = ArgumentReader.Word(argument, out ReadOnlySpan<char> second);

        if (PetShopStock(context, ch) is not Room stock)
        {
            SendToCharacter.WriteLine(context, "Sorry, you can't buy that here.");
            return;
        }

        Character? pet = null;

        for (Character? candidate = stock.People; candidate is not null; candidate = candidate.NextInRoom)
        {
            if ((candidate.Act & ActFlags.Pet) != 0
                && KeywordResolver.IsName(keyword, candidate.Name))
            {
                pet = candidate;
                break;
            }
        }

        if (pet is null)
        {
            SendToCharacter.WriteLine(context, "Sorry, you can't buy that here.");
            return;
        }

        if (ch.Pet is not null)
        {
            SendToCharacter.WriteLine(context, "You already own a pet.");
            return;
        }

        int cost = PetPrice(pet);

        if (!ch.Currency.CanAfford(cost))
        {
            SendToCharacter.WriteLine(context, "You can't afford it.");
            return;
        }

        if (ch.Level < pet.Level)
        {
            SendToCharacter.WriteLine(context, "You're not powerful enough to master this pet.");
            return;
        }

        int roll = Roll.Percent(context.Generator);

        if (roll < CombatMath.SkillPercent(ch, ShopSkills.Haggle))
        {
            cost -= cost / 2 * roll / 100;
            SendToCharacter.WriteLine(
                context,
                string.Concat(
                    "You haggle the price down to {g",
                    cost.ToString(CultureInfo.InvariantCulture),
                    "{x coins."));

            SkillImprove.Check(context, ch, ShopSkills.Haggle, true, HaggleMultiplier);
        }

        ch.Currency = ch.Currency.Subtract(Currency.FromSilver(cost)).Normalize();

        Character bought = Character.FromPrototype(
            pet.Prototype!,
            context.World.NewCharacterId(),
            context.Generator);

        bought.Act |= ActFlags.Pet;
        bought.AffectedBy |= AffectedBy.Charm;
        bought.Comm = CommFlags.NoTell | CommFlags.NoShout | CommFlags.NoChannels;

        // A second word becomes part of the pet's keywords, which is how a player names it.
        if (!second.IsEmpty)
        {
            bought.Name = string.Concat(bought.Name, " ", second);
        }

        bought.Description = string.Concat(
            bought.Description,
            "A neck tag says '{cI belong to ",
            ch.Name,
            "{x'.\n\r");

        if (ch.InRoom is Room here)
        {
            context.World.AddCharacter(bought);
            here.AddCharacter(bought);
        }

        Followers.Add(context.For(bought), bought, ch);
        bought.Leader = ch;
        ch.Pet = bought;
        bought.Alignment = ch.Alignment;

        SendToCharacter.WriteLine(context, "Enjoy your pet.");
        Act.Write(context, "$n bought $N as a pet.", ActTarget.ToRoom, bought);
    }

    /// <summary>The room whose occupants are the pet shop's stock.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="ch">Customer.</param>
    /// <returns>The stock room, or null when the shop is misconfigured.</returns>
    /// <remarks>
    /// The room one vnum up, except at New Thalos, where <c>act_obj.c:3386</c> hardcodes the
    /// jump from 9621 to 9706.
    /// </remarks>
    private static Room? PetShopStock(in CommandContext context, Character ch)
    {
        if (ch.InRoom is not Room here)
        {
            return null;
        }

        int vnum = here.Vnum == NewThalosPetShop ? NewThalosPetStock : here.Vnum + 1;

        return context.World.GetRoom(vnum);
    }

    /// <summary>What a pet costs, the source's <c>10 * level * level</c>.</summary>
    /// <param name="pet">Pet for sale.</param>
    /// <returns>Price in silver.</returns>
    private static int PetPrice(Character pet) => 10 * pet.Level * pet.Level;
}
