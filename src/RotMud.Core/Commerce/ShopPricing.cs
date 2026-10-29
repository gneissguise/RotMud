// Ported from RoT 1.4 (ROT1_4Src/src/const.c and ROT1_4Src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Core.Commerce;

/// <summary>
/// The <c>gsn_*</c> slots the shop code reaches for by name.
/// </summary>
public static class ShopSkills
{
    /// <summary><c>gsn_haggle</c>, the skill that moves the price.</summary>
    public static readonly int Haggle = SkillTable.Lookup("haggle");
}

/// <summary>
/// <c>get_cost</c> from <c>act_obj.c:3306</c>: what a shop charges, and what it pays.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Price is a chain of multipliers and nothing else. A sale starts at the shop's
/// <c>profit_sell</c> rate only if the item's type is one the shop trades in; otherwise the
/// shop will not take it at all, which is the zero this returns. A shop that already stocks a
/// matching item pays three quarters for another, and half for one it has an unlimited supply
/// of. A wand or staff is finally scaled by how many charges are left.
/// </para>
/// </remarks>
public static class ShopPricing
{
    /// <summary>What the shop charges a customer, the <c>get_cost(..., TRUE)</c> call.</summary>
    /// <param name="shop">Shop settings.</param>
    /// <param name="item">Item being sold.</param>
    /// <returns>The price in silver, or zero when the shop has none.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static int BuyCost(ShopData shop, GameObject item)
    {
        ArgumentNullException.ThrowIfNull(shop);
        ArgumentNullException.ThrowIfNull(item);

        return Cost(shop, item, buying: true, stock: null);
    }

    /// <summary>What the shop pays for an item, the <c>get_cost(..., FALSE)</c> call.</summary>
    /// <param name="shop">Shop settings.</param>
    /// <param name="item">Item being offered.</param>
    /// <param name="stock">Items the shop already carries, which changes the offer.</param>
    /// <returns>The price in silver, or zero when the shop does not trade in it.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static int SellCost(ShopData shop, GameObject item, Character stock)
    {
        ArgumentNullException.ThrowIfNull(shop);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(stock);

        return Cost(shop, item, buying: false, stock);
    }

    /// <summary>The full <c>get_cost</c> body.</summary>
    /// <param name="shop">Shop settings.</param>
    /// <param name="item">Item being priced.</param>
    /// <param name="buying">Whether the shop is selling rather than buying.</param>
    /// <param name="stock">Keeper whose inventory decides the resale discount, or null.</param>
    /// <returns>The price in silver.</returns>
    public static int Cost(ShopData shop, GameObject item, bool buying, Character? stock)
    {
        ArgumentNullException.ThrowIfNull(shop);
        ArgumentNullException.ThrowIfNull(item);

        int cost;

        if (buying)
        {
            cost = item.Cost * shop.ProfitBuy / 100;
        }
        else
        {
            cost = 0;

            foreach (int buyType in shop.BuyTypes)
            {
                if (item.Prototype.ItemType == buyType)
                {
                    cost = item.Cost * shop.ProfitSell / 100;
                    break;
                }
            }

            if ((item.ExtraFlags & ExtraFlags.SellExtract) == 0 && stock is not null)
            {
                for (GameObject? other = stock.Carrying; other is not null; other = other.NextContent)
                {
                    if (!ReferenceEquals(other.Prototype, item.Prototype)
                        || !string.Equals(other.ShortDescription, item.ShortDescription, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    cost = (other.ExtraFlags & ExtraFlags.Inventory) != 0 ? cost / 2 : cost * 3 / 4;
                }
            }
        }

        if (item.Prototype.ItemType is ItemTypes.Staff or ItemTypes.Wand)
        {
            int maxCharges = item.Value[1];

            cost = maxCharges == 0 ? cost / 4 : cost * item.Value[2] / maxCharges;
        }

        return cost;
    }
}
