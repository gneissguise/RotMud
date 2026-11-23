using RotMud.Core.Money;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="Currency"/>. The exchange rates, the
/// platinum ceiling, and the carry weight formula come from <c>add_cost</c>,
/// <c>deduct_cost</c>, and the <c>get_carry_weight</c> macro in
/// <c>ROT1_4Src/src/</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CurrencyTests
{
    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(0, 1, 0, 100)]
    [InlineData(1, 0, 0, 10_000)]
    [InlineData(1, 2, 3, 10_203)]
    [InlineData(0, 0, 0, 0)]
    public void TotalSilver_UsesHundredToOneRates(long platinum, long gold, long silver, long expected)
    {
        Currency purse = new(platinum, gold, silver);

        Assert.Equal(expected, purse.TotalSilver);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(105, 0, 1, 5)]
    [InlineData(10_000, 1, 0, 0)]
    [InlineData(10_099, 1, 0, 99)]
    [InlineData(1_234_500, 123, 45, 0)]
    public void FromSilver_DecomposesIntoDenominations(long silver, long platinum, long gold, long coins)
    {
        Currency purse = Currency.FromSilver(silver);

        Assert.Equal(new Currency(platinum, gold, coins), purse);
    }

    [Theory]
    [InlineData(0, 0, 100, 0, 1, 0)]
    [InlineData(0, 100, 0, 1, 0, 0)]
    [InlineData(0, 0, 12_345, 1, 23, 45)]
    [InlineData(1, 2, 3, 1, 2, 3)]
    public void Normalize_CarriesUpward(
        long platinum,
        long gold,
        long silver,
        long expectedPlatinum,
        long expectedGold,
        long expectedSilver)
    {
        Currency purse = new(platinum, gold, silver);

        Assert.Equal(new Currency(expectedPlatinum, expectedGold, expectedSilver), purse.Normalize());
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 0, -5)]
    [InlineData(-1, 0, 0)]
    [InlineData(0, -3, 50)]
    public void Normalize_ClampsNonPositivePursesToZero(long platinum, long gold, long silver)
    {
        Currency purse = new(platinum, gold, silver);

        Assert.Equal(Currency.Zero, purse.Normalize());
    }

    [Fact]
    public void Add_CarriesIntoHigherDenominations()
    {
        Currency purse = new Currency(0, 0, 60).Add(new Currency(0, 0, 50));

        Assert.Equal(new Currency(0, 1, 10), purse);
    }

    [Fact]
    public void Add_CapsPlatinumAtTheSourceCeiling()
    {
        Currency purse = new Currency(Currency.MaxPlatinum, 99, 99).Add(new Currency(0, 0, 1));

        Assert.Equal(Currency.MaxPlatinum, purse.Platinum);
        Assert.Equal(0, purse.Gold);
        Assert.Equal(0, purse.Silver);
    }

    [Fact]
    public void Subtract_BorrowsAcrossDenominations()
    {
        Currency purse = new Currency(0, 1, 0).Subtract(new Currency(0, 0, 50));

        Assert.Equal(new Currency(0, 0, 50), purse);
    }

    [Fact]
    public void Subtract_ClampsAtZeroInsteadOfMintingCoin()
    {
        Currency purse = new Currency(0, 0, 10).Subtract(new Currency(0, 1, 0));

        Assert.Equal(Currency.Zero, purse);
    }

    [Fact]
    public void AddAndSubtract_RoundTripThroughOperators()
    {
        Currency purse = new(2, 0, 0);
        Currency toll = new(0, 5, 25);

        Assert.Equal(purse, (purse - toll) + toll);
    }

    [Theory]
    [InlineData(0, 0, 0, 100, false)]
    [InlineData(0, 0, 99, 100, false)]
    [InlineData(0, 1, 0, 100, true)]
    [InlineData(1, 0, 0, 10_000, true)]
    public void CanAfford_ComparesAgainstTotalSilver(long platinum, long gold, long silver, long price, bool expected)
    {
        Currency purse = new(platinum, gold, silver);

        Assert.Equal(expected, purse.CanAfford(price));
    }

    [Fact]
    public void TrySpend_ReturnsChangeAndFailsWithoutMutating()
    {
        Currency purse = new(0, 3, 0);

        Assert.True(purse.TrySpend(250, out Currency change));
        Assert.Equal(new Currency(0, 0, 50), change);

        Assert.False(purse.TrySpend(350, out Currency untouched));
        Assert.Equal(purse, untouched);
    }

    [Fact]
    public void TrySpend_RejectsNegativePrices()
    {
        Currency purse = Currency.FromSilver(100);

        Assert.Throws<ArgumentOutOfRangeException>(() => purse.TrySpend(-1, out _));
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(0, 0, 9, 0)]
    [InlineData(0, 0, 10, 1)]
    [InlineData(0, 0, 19, 1)]
    [InlineData(0, 2, 0, 0)]
    [InlineData(0, 5, 0, 2)]
    [InlineData(1, 0, 0, 0)]
    [InlineData(1, 100, 0, 40)]
    public void CarryWeight_MatchesTheSourceMacro(long platinum, long gold, long silver, int expected)
    {
        Currency purse = new(platinum, gold, silver);

        Assert.Equal(expected, purse.CarryWeight);
    }
}
