using FsCheck;
using FsCheck.Fluent;
using RotMud.Core.Money;

namespace RotMud.Tests.Unit.Properties;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CurrencyPropertiesTests
{
    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property FromSilverIsCanonicalAndPreservesTheTotal() =>
        Prop.ForAll(Silver().ToArbitrary(), silver =>
        {
            Currency purse = Currency.FromSilver(silver);

            return purse.TotalSilver == silver
                && purse.Silver is >= 0 and < Currency.SilverPerGold
                && purse.Gold is >= 0 and < Currency.GoldPerPlatinum;
        });

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property NormalizePreservesTheTotal() =>
        Prop.ForAll(Silver().ToArbitrary(), silver =>
            Currency.FromSilver(silver).Normalize().TotalSilver == silver);

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property AddIsCommutativeBelowThePlatinumCap() =>
        Prop.ForAll(
            Purse().ToArbitrary(),
            Purse().ToArbitrary(),
            (leftTotal, rightTotal) =>
            {
                Currency left = Currency.FromSilver(leftTotal);
                Currency right = Currency.FromSilver(rightTotal);
                Currency sum = left.Add(right);

                return sum == right.Add(left) && sum.TotalSilver == leftTotal + rightTotal;
            });

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property SubtractClampsAtZero() =>
        Prop.ForAll(
            Purse().ToArbitrary(),
            Purse().ToArbitrary(),
            (leftTotal, rightTotal) =>
            {
                Currency remaining = Currency.FromSilver(leftTotal).Subtract(Currency.FromSilver(rightTotal));

                return remaining.TotalSilver == Math.Max(0, leftTotal - rightTotal);
            });

    private static Gen<long> Silver() => Gen.Choose(0, 10_000_000).Select(value => (long)value);

    private static Gen<long> Purse() => Gen.Choose(0, 1_000_000).Select(value => (long)value);
}
