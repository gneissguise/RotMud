// Ported from RoT 1.4 (rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Commerce;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Commerce;

/// <summary>
/// The shop plumbing the four trade verbs share: finding the keeper, finding what they stock,
/// stocking what they buy, and moving the money.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The pet shop is not here: <c>list</c> and <c>buy</c> branch at the counter before they reach
/// this type, because a pet shop sells mobiles rather than stock, so
/// <see cref="ShopCommands"/> owns that pair and this file stays the object trade.
/// </para>
/// </remarks>
public static class Shop
{
    /// <summary>
    /// Finds the shopkeeper in the room, the <c>find_keeper</c> port from <c>act_obj.c:3177</c>.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Customer.</param>
    /// <returns>The keeper, or null after telling the customer why not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// The checks run in the source's order: is there a shop at all, is the customer a twit, are
    /// the shutters up, and can the keeper see them. Opening hours are the game clock's, so a
    /// keeper is shut before the opening hour and after the closing one, inclusive at both ends.
    /// </remarks>
    public static Character? FindKeeper(in CommandContext context, Character actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        Character? keeper = null;
        ShopData? shop = null;

        for (Character? other = actor.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (other.IsNpc
                && other.Prototype is MobileData prototype
                && context.World.GetShop(prototype.Vnum) is ShopData found)
            {
                keeper = other;
                shop = found;
                break;
            }
        }

        if (keeper is null || shop is null)
        {
            SendToCharacter.WriteLine(context, "You can't do that here.");
            return null;
        }

        if (!actor.IsNpc && ((ulong)actor.Act & (ulong)PlayerFlags.Twit) != 0)
        {
            KeeperSays(context, keeper, actor, "{aTwits are not welcome!{x");
            return null;
        }

        int hour = context.World.Time.Hour;

        if (hour < shop.OpenHour)
        {
            KeeperSays(context, keeper, actor, "{aSorry, I am closed. Come back later.{x");
            return null;
        }

        if (hour > shop.CloseHour)
        {
            KeeperSays(context, keeper, actor, "{aSorry, I am closed. Come back tomorrow.{x");
            return null;
        }

        if (!Visibility.CanSee(keeper, actor, context.World))
        {
            KeeperSays(context, keeper, actor, "{aI don't trade with folks I can't see.{x");
            return null;
        }

        return keeper;
    }

    /// <summary>
    /// Finds one of the keeper's wares, the <c>get_obj_keeper</c> port.
    /// </summary>
    /// <param name="keeper">Shopkeeper.</param>
    /// <param name="actor">Customer, for the second sight check.</param>
    /// <param name="argument">Keyword list, optionally led by a number.</param>
    /// <returns>The item, or null when the shop has nothing matching.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static GameObject? FindStock(Character keeper, Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(keeper);
        ArgumentNullException.ThrowIfNull(actor);

        int number = ArgumentReader.NumberArgument(argument, out ReadOnlySpan<char> name);
        int count = 0;

        for (GameObject? item = keeper.Carrying; item is not null; item = item.NextContent)
        {
            if (item.WearLoc != WearSlots.None
                || !Visibility.CanSeeObject(keeper, item)
                || !Visibility.CanSeeObject(actor, item)
                || !KeywordResolver.IsName(name, item.Keywords))
            {
                continue;
            }

            if (++count == number)
            {
                return item;
            }

            // Identical objects are one line on the list, so the count skips the run.
            while (item.NextContent is GameObject next
                && ReferenceEquals(next.Prototype, item.Prototype)
                && string.Equals(next.ShortDescription, item.ShortDescription, StringComparison.Ordinal))
            {
                item = next;
            }
        }

        return null;
    }

    /// <summary>
    /// Files an item into a keeper's stock, the <c>obj_to_keeper</c> port.
    /// </summary>
    /// <param name="world">World the item belongs to.</param>
    /// <param name="keeper">Shopkeeper taking the item.</param>
    /// <param name="item">Item being stocked.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// A duplicate joins its twin so the list can count them, and a duplicate of an unlimited
    /// line is destroyed instead, because the shop can make as many as it wants.
    /// </remarks>
    public static void Stock(MudWorld world, Character keeper, GameObject item)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(keeper);
        ArgumentNullException.ThrowIfNull(item);

        GameObject? twin = null;

        for (GameObject? other = keeper.Carrying; other is not null && twin is null; other = other.NextContent)
        {
            if (ReferenceEquals(other.Prototype, item.Prototype)
                && string.Equals(other.ShortDescription, item.ShortDescription, StringComparison.Ordinal))
            {
                twin = other;
            }
        }

        if (twin is not null)
        {
            if ((twin.ExtraFlags & ExtraFlags.Inventory) != 0)
            {
                item.Detach();
                world.RemoveGameObject(item);
                return;
            }

            item.Cost = twin.Cost;
        }

        item.MoveToCharacter(keeper);
    }

    /// <summary>
    /// Writes a line the keeper speaks, anchored on the keeper and addressed to the customer.
    /// </summary>
    /// <param name="context">Command context of the customer.</param>
    /// <param name="keeper">Shopkeeper speaking.</param>
    /// <param name="actor">Customer listening.</param>
    /// <param name="format">Sentence using <c>$n</c> for the keeper.</param>
    /// <param name="item">Object being named, if the sentence names one.</param>
    /// <remarks>
    /// The actor and the recipient are different characters here, which is why this cannot use
    /// the customer's own context: <c>$n</c> has to expand to the keeper while the text goes to
    /// the player.
    /// </remarks>
    public static void KeeperSays(
        in CommandContext context,
        Character keeper,
        Character actor,
        ReadOnlySpan<char> format,
        GameObject? item = null)
    {
        ArgumentNullException.ThrowIfNull(keeper);
        ArgumentNullException.ThrowIfNull(actor);

        CommandContext keeperContext = new(keeper, context.World, context.Sink, context.Generator);

        Act.Write(keeperContext, format, ActTarget.ToVictim, actor, item: item);
    }

    /// <summary>
    /// Moves silver from one purse to another, the <c>deduct_cost</c> and <c>add_cost</c> pair.
    /// </summary>
    /// <param name="from">Character paying.</param>
    /// <param name="to">Character receiving.</param>
    /// <param name="silver">Amount in silver coins.</param>
    /// <exception cref="ArgumentNullException">Either character is null.</exception>
    /// <remarks>
    /// The source walks the denominations so that a shop's purse fills with the largest coins
    /// first. Normalising both sides reaches the same answer in one step.
    /// </remarks>
    public static void Pay(Character from, Character to, long silver)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);

        if (silver <= 0)
        {
            return;
        }

        Currency coins = Currency.FromSilver(silver);

        from.Currency = from.Currency.Subtract(coins).Normalize();
        to.Currency = to.Currency.Add(coins).Normalize();
    }
}
