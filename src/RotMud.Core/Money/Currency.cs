namespace RotMud.Core.Money;

/// <summary>
/// ROT's three-tier coinage: <see cref="Platinum"/>, <see cref="Gold"/>, and
/// <see cref="Silver"/>. Mirrors the <c>platinum</c>, <c>gold</c>, and
/// <c>silver</c> fields of <c>char_data</c> in <c>rot14-src/src/merc.h</c>.
/// </summary>
/// <remarks>
/// <para>
/// There is no copper. 1 platinum is 100 gold, 1 gold is 100 silver, so 1
/// platinum is 10,000 silver.
/// </para>
/// <para>
/// The three denominations are stored separately because the game reports and
/// spends them individually. <see cref="Normalize"/> folds an arbitrary set of
/// denominations into the canonical form used by the rest of the engine, where
/// silver and gold are both below 100.
/// </para>
/// <para>
/// <see cref="Subtract"/> clamps at <see cref="Zero"/> instead of reproducing
/// the shortfall handling in <c>deduct_cost</c> (<c>handler.c:2436</c>), which
/// borrows across denominations and can mint platinum when the payer is short
/// because it decrements a zero field and then clamps it back to zero.
/// </para>
/// </remarks>
public readonly record struct Currency(long Platinum, long Gold, long Silver)
{
    /// <summary>Silver coins in one gold coin.</summary>
    public const long SilverPerGold = 100;

    /// <summary>Gold coins in one platinum coin.</summary>
    public const long GoldPerPlatinum = 100;

    /// <summary>Silver coins in one platinum coin.</summary>
    public const long SilverPerPlatinum = SilverPerGold * GoldPerPlatinum;

    /// <summary>
    /// Platinum ceiling applied by <see cref="Add"/>, matching the
    /// <c>if (ch-&gt;platinum &gt; 50000)</c> clamp in <c>add_cost</c>
    /// (<c>handler.c:2524</c>).
    /// </summary>
    public const long MaxPlatinum = 50_000;

    /// <summary>No coins at all.</summary>
    public static Currency Zero => default;

    /// <summary>Everything converted to silver coins.</summary>
    public long TotalSilver => (Platinum * SilverPerPlatinum) + (Gold * SilverPerGold) + Silver;

    /// <summary>Builds a purse from a silver total, without capping the platinum field.</summary>
    /// <param name="silver">Total value in silver coins.</param>
    public static Currency FromSilver(long silver)
    {
        long platinum = silver / SilverPerPlatinum;
        long remainder = silver % SilverPerPlatinum;

        return new Currency(platinum, remainder / SilverPerGold, remainder % SilverPerGold);
    }

    /// <summary>Canonical form: silver and gold below 100, non-positive totals as <see cref="Zero"/>.</summary>
    public Currency Normalize()
    {
        long total = TotalSilver;
        return total <= 0 ? Zero : FromSilver(total);
    }

    /// <summary>Adds a purse, carrying upward and capping platinum at <see cref="MaxPlatinum"/>.</summary>
    /// <param name="other">Coins to add.</param>
    public Currency Add(Currency other)
    {
        long total = TotalSilver + other.TotalSilver;
        if (total <= 0)
        {
            return Zero;
        }

        Currency sum = FromSilver(total);
        return sum.Platinum > MaxPlatinum ? sum with { Platinum = MaxPlatinum } : sum;
    }

    /// <summary>Removes a purse, carrying upward and clamping the result at <see cref="Zero"/>.</summary>
    /// <param name="other">Coins to remove.</param>
    public Currency Subtract(Currency other)
    {
        long total = TotalSilver - other.TotalSilver;
        return total <= 0 ? Zero : FromSilver(total);
    }

    /// <summary>Whether this purse covers <paramref name="silver"/> coins of value.</summary>
    /// <param name="silver">Asking price in silver coins.</param>
    public bool CanAfford(long silver) => TotalSilver >= silver;

    /// <summary>Pays <paramref name="silver"/> coins if the purse covers them.</summary>
    /// <param name="silver">Asking price in silver coins, zero or more.</param>
    /// <param name="remaining">Purse after payment, or the unchanged purse on failure.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="silver"/> is negative.</exception>
    public bool TrySpend(long silver, out Currency remaining)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(silver);

        if (TotalSilver < silver)
        {
            remaining = this;
            return false;
        }

        remaining = Subtract(FromSilver(silver));
        return true;
    }

    /// <summary>
    /// Encumbrance contributed by carried coins, from the
    /// <c>get_carry_weight</c> macro (<c>merc.h:2192</c>): silver counts a tenth,
    /// gold four tenths, platinum a hundredth, each term truncated.
    /// </summary>
    public int CarryWeight => (int)((Silver / 10) + (Gold * 2 / 5) + (Platinum / 100));

    /// <summary>Adds two purses. See <see cref="Add"/>.</summary>
    public static Currency operator +(Currency left, Currency right) => left.Add(right);

    /// <summary>Subtracts two purses. See <see cref="Subtract"/>.</summary>
    public static Currency operator -(Currency left, Currency right) => left.Subtract(right);
}
