using System.Globalization;
using FsCheck;
using FsCheck.Fluent;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit.Properties;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FlagPropertiesTests
{
    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property LetterTokenRoundTrips() =>
        Prop.ForAll(Gen.Choose(0, 51).ToArbitrary(), bit =>
        {
            ReadOnlySpan<char> token = [Token(bit)];

            return FlagParser.TryParse(token, out ulong mask) && mask == 1UL << bit;
        });

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property DistinctLettersSumTheirBits() =>
        Prop.ForAll(
            Gen.Choose(1, 8)
                .SelectMany(length => Gen.Choose(0, 51).ListOf(length))
                .Select(bits => bits.Distinct().ToArray())
                .ToArbitrary(),
            bits =>
            {
                string text = string.Concat(bits.Select(Token));
                ulong expected = bits.Aggregate(0UL, (mask, bit) => mask | (1UL << bit));

                return FlagParser.TryParse(text, out ulong parsed) && parsed == expected;
            });

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property DecimalTokensRoundTrip() =>
        Prop.ForAll(Gen.Choose(0, 1_000_000).ToArbitrary(), value =>
            FlagParser.TryParse(value.ToString(CultureInfo.InvariantCulture), out ulong mask)
            && mask == (ulong)value);

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property NegatingATokenIsTwosComplement() =>
        Prop.ForAll(Gen.Choose(0, 51).ToArbitrary(), bit =>
        {
            string text = "-" + Token(bit);
            ulong expected = unchecked(0UL - (1UL << bit));

            return FlagParser.TryParse(text, out ulong mask) && mask == expected;
        });

    private static char Token(int bit) => bit < 26 ? (char)('A' + bit) : (char)('a' + (bit - 26));
}
