// Ported from RoT 1.4 (rot14-src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Core.Domain;

namespace RotMud.Core.Money;

/// <summary>
/// The <c>create_money</c> port from <c>handler.c:2559</c>: turns a purse into an object that
/// can be dropped, looted, and picked up again.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Seven prototypes in <c>limbo.are</c> carry the shapes: a single coin of each metal, a pile
/// of each, and a mixed pile. A single coin of one metal gets the matching one-coin object
/// because it reads better in a room; anything else becomes the pile whose short description
/// takes a count, or the mixed pile. The three value slots always mean silver, gold, and
/// platinum in that order, which is the opposite of the order the structural fields use.
/// </para>
/// <para>
/// Weight is a twentieth of the coin count, matching the source, so a hundred coins weigh
/// five pounds and a player has to think about what they pick up.
/// </para>
/// </remarks>
public static class MoneyFactory
{
    /// <summary><c>OBJ_VNUM_SILVER_ONE</c>.</summary>
    public const int SilverOneVnum = 1;

    /// <summary><c>OBJ_VNUM_GOLD_ONE</c>.</summary>
    public const int GoldOneVnum = 2;

    /// <summary><c>OBJ_VNUM_GOLD_SOME</c>.</summary>
    public const int GoldSomeVnum = 3;

    /// <summary><c>OBJ_VNUM_SILVER_SOME</c>.</summary>
    public const int SilverSomeVnum = 4;

    /// <summary><c>OBJ_VNUM_COINS</c>.</summary>
    public const int MixedVnum = 5;

    /// <summary><c>OBJ_VNUM_PLATINUM_ONE</c>.</summary>
    public const int PlatinumOneVnum = 6;

    /// <summary><c>OBJ_VNUM_PLATINUM_SOME</c>.</summary>
    public const int PlatinumSomeVnum = 7;

    /// <summary>Coins to a pound, which is what the source divides by.</summary>
    private const int CoinsPerPound = 20;

    /// <summary>
    /// Builds the money object for a purse.
    /// </summary>
    /// <param name="world">World supplying the prototypes.</param>
    /// <param name="money">Purse to represent.</param>
    /// <returns>The object, or null when the world has none of the money prototypes.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// An empty or negative purse is refused by the source and clamped to one coin of each
    /// metal, because callers reach here from arithmetic that can round to nothing. The port
    /// returns null instead, which reads as "there was nothing to leave behind".
    /// </remarks>
    public static GameObject? Create(MudWorld world, Currency money)
    {
        ArgumentNullException.ThrowIfNull(world);

        long platinum = Math.Max(0, money.Platinum);
        long gold = Math.Max(0, money.Gold);
        long silver = Math.Max(0, money.Silver);

        if (platinum == 0 && gold == 0 && silver == 0)
        {
            return null;
        }

        if (platinum == 0 && gold == 0 && silver == 1)
        {
            return Instantiate(world, SilverOneVnum);
        }

        if (platinum == 0 && gold == 1 && silver == 0)
        {
            return Instantiate(world, GoldOneVnum);
        }

        if (platinum == 1 && gold == 0 && silver == 0)
        {
            return Instantiate(world, PlatinumOneVnum);
        }

        GameObject? pile;

        if (gold == 0 && silver == 0)
        {
            pile = Instantiate(world, PlatinumSomeVnum);

            if (pile is not null)
            {
                pile.ShortDescription = Fill(pile.ShortDescription, platinum);
                pile.Value[2] = (int)platinum;
                pile.Cost = (int)platinum;
                pile.Weight = (int)(platinum / CoinsPerPound);
            }

            return pile;
        }

        if (platinum == 0 && silver == 0)
        {
            pile = Instantiate(world, GoldSomeVnum);

            if (pile is not null)
            {
                pile.ShortDescription = Fill(pile.ShortDescription, gold);
                pile.Value[1] = (int)gold;
                pile.Cost = (int)gold;
                pile.Weight = (int)(gold / CoinsPerPound);
            }

            return pile;
        }

        if (platinum == 0 && gold == 0)
        {
            pile = Instantiate(world, SilverSomeVnum);

            if (pile is not null)
            {
                pile.ShortDescription = Fill(pile.ShortDescription, silver);
                pile.Value[0] = (int)silver;
                pile.Cost = (int)silver;
                pile.Weight = (int)(silver / CoinsPerPound);
            }

            return pile;
        }

        pile = Instantiate(world, MixedVnum);

        if (pile is not null)
        {
            pile.Value[0] = (int)silver;
            pile.Value[1] = (int)gold;
            pile.Value[2] = (int)platinum;
            pile.Cost = (int)((Currency.SilverPerPlatinum * platinum)
                + (Currency.SilverPerGold * gold)
                + silver);
            pile.Weight = (int)((platinum + gold + silver) / CoinsPerPound);
        }

        return pile;
    }

    /// <summary>
    /// What a money object is worth, the value slots read back as a purse.
    /// </summary>
    /// <param name="item">Object to read.</param>
    /// <returns>The purse the object represents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <remarks>
    /// Slot 0 is silver, slot 1 gold, and slot 2 platinum, which is the order
    /// <c>create_money</c> writes and the order <c>do_get</c> reads.
    /// </remarks>
    public static Currency ValueOf(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.ItemType != ItemTypes.Money || item.Value.Length < 3)
        {
            return Currency.Zero;
        }

        return new Currency(
            Math.Max(0, item.Value[2]),
            Math.Max(0, item.Value[1]),
            Math.Max(0, item.Value[0]));
    }

    private static GameObject? Instantiate(MudWorld world, int vnum)
    {
        ObjectData? prototype = world.GetObjectPrototype(vnum);

        return prototype is null ? null : GameObject.FromPrototype(prototype);
    }

    // The pile descriptions are printf templates with one %d in them.
    private static string Fill(string template, long count)
    {
        int placeholder = template.IndexOf("%d", StringComparison.Ordinal);

        return placeholder < 0
            ? template
            : string.Concat(template[..placeholder], count.ToString(CultureInfo.InvariantCulture), template[(placeholder + 2)..]);
    }
}
