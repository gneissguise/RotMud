using FsCheck;
using FsCheck.Fluent;
using RotMud.Commands.Lookup;

namespace RotMud.Tests.Unit.Properties;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class KeywordPropertiesTests
{
    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property AWordMatchesItself() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word => KeywordResolver.IsName(word, word));

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property AProperPrefixMatches() =>
        Prop.ForAll(Bounded.Word(2, 8).ToArbitrary(), word => KeywordResolver.IsName(word.AsSpan(0, word.Length - 1), word));

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property ALongerQueryDoesNotMatch() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word => !KeywordResolver.IsName(word + "z", word));

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property MatchingIsCaseInsensitive() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word =>
            KeywordResolver.IsName(word.ToUpperInvariant(), word));

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property AnEmptyQueryMatchesAnyList() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word => KeywordResolver.IsName("", word));

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property AWholeMultiWordQueryMatchesTheSameList() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), Bounded.Word().ToArbitrary(), (first, second) =>
        {
            string list = first + " " + second;

            return KeywordResolver.IsName(list, list);
        });
}
