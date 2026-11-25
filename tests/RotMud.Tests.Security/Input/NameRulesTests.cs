using RotMud.Core.Domain;

namespace RotMud.Tests.Security;

/// <summary>
/// Behavioral tests for <see cref="NameRules"/>. Every refusal in
/// <c>check_parse_name</c> (<c>ROT1_4Src/src/comm.c</c>) gets a case on each side of its
/// boundary, so a port that drops a rule or reorders the checks fails here.
/// </summary>
[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class NameRulesTests
{
    private static NameVerdict Check(string name) => NameRules.Check(name);

    [Fact]
    public void AnOrdinaryNameIsAccepted()
    {
        Assert.Equal(NameVerdict.Accepted, Check("Bob"));
        Assert.Equal(NameVerdict.Accepted, Check("Aelric"));
    }

    [Theory]
    [InlineData("Al")]
    [InlineData("Honor")]
    [InlineData("Immortal")]
    [InlineData("Demise")]
    public void ANameThatPrefixesAReservedWordIsRefused(string name)
    {
        // is_name(name, "all auto immortal immortals self ..."): the candidate must be a
        // prefix of a reserved word, so "Al" collides with "all" but "Allx" does not.
        Assert.Equal(NameVerdict.Reserved, Check(name));
    }

    [Fact]
    public void ANameThatMerelyStartsLikeAReservedWordIsAccepted()
    {
        Assert.Equal(NameVerdict.Accepted, Check("Allx"));
    }

    [Fact]
    public void TheReservedWordItselfIsReportedBeforeTheProfanityScan()
    {
        // "Immortal" trips both the reserved list and the "immortal" substring rule. The
        // source tests the reserved list first, so the verdict must name that rule.
        Assert.Equal(NameVerdict.Reserved, Check("Immortal"));
    }

    [Theory]
    [InlineData("Alanderx")]
    [InlineData("Xalander")]
    public void TheAlanderVariantsAreRefused(string name)
    {
        Assert.Equal(NameVerdict.Reserved, Check(name));
    }

    [Fact]
    public void AlanderItselfIsTheOneException()
    {
        Assert.Equal(NameVerdict.Accepted, Check("Alander"));
    }

    [Fact]
    public void AClanNamePrefixIsRefused()
    {
        // Row 0 is the unused "unaffiliated" slot, so the source loop starts at 1 and row
        // 1 is "loner". "loner" is also a reserved word, hence "example" for the clan case.
        Assert.Equal(NameVerdict.ClanName, Check("Examplex"));
        Assert.Equal(NameVerdict.Accepted, Check("Exampl"));
    }

    [Theory]
    [InlineData("Ximmortalx")]
    [InlineData("Bobfuck")]
    [InlineData("Shitx")]
    [InlineData("Assholex")]
    [InlineData("Pussycat")]
    public void ANameCarryingAProfaneWordIsRefused(string name)
    {
        Assert.Equal(NameVerdict.ProfaneWord, Check(name));
    }

    [Fact]
    public void SpacesAreProfaneToTheSource()
    {
        Assert.Equal(NameVerdict.ProfaneWord, Check("Bob Bob"));
    }

    [Theory]
    [InlineData("Z")]
    [InlineData("z")]
    public void ANameShorterThanTwoCharactersIsRefused(string name)
    {
        Assert.Equal(NameVerdict.TooShort, Check(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    public void ANameShorterThanTwoCharactersCanStillBeReservedFirst(string name)
    {
        // A name that is a prefix of a reserved word is refused as reserved, and every name is a
        // prefix of the empty one, so the length test never sees these two.
        Assert.Equal(NameVerdict.Reserved, Check(name));
    }

    [Fact]
    public void ANameLongerThanTwelveCharactersIsRefused()
    {
        Assert.Equal(NameVerdict.TooLong, Check("Abcdefghijklm"));
        Assert.Equal(NameVerdict.Accepted, Check("Abcdefghijkl"));
    }

    [Theory]
    [InlineData("Bob2")]
    [InlineData("Bo'B")]
    [InlineData("Bo-b")]
    public void ANameCarryingANonLetterIsRefused(string name)
    {
        Assert.Equal(NameVerdict.NotAlphabetic, Check(name));
    }

    [Fact]
    public void ANameMadeOnlyOfThinLettersIsUnpronounceable()
    {
        // "Bill" contains its vowel, so only the all i/l case is refused.
        Assert.Equal(NameVerdict.Unpronounceable, Check("IllIll"));
        Assert.Equal(NameVerdict.Accepted, Check("Bill"));
    }

    [Theory]
    [InlineData("AB")]
    [InlineData("BOb")]
    public void AdjacentCapitalsAreRefused(string name)
    {
        Assert.Equal(NameVerdict.Capitalisation, Check(name));
    }

    [Fact]
    public void ScatteredCapitalsAreAccepted()
    {
        // Two capitals in a four-letter name is fine; the source only rejects three or more
        // capitals below length 3.
        Assert.Equal(NameVerdict.Accepted, Check("BoB"));
    }

    [Fact]
    public void AMobileKeywordMatchIsRefused()
    {
        static bool Matches(ReadOnlySpan<char> name) => NameRules.MatchesKeywordList(name, "guard cityguard");

        Assert.Equal(NameVerdict.MobileName, NameRules.Check("guar", Matches));
        Assert.Equal(NameVerdict.Accepted, NameRules.Check("guardian", Matches));
    }

    [Fact]
    public void WithoutAMobileProbeTheNameFallsThrough()
    {
        Assert.Equal(NameVerdict.Accepted, NameRules.Check("guard", null));
    }

    [Theory]
    [InlineData("guar", "guard citizen", true)]
    [InlineData("guard", "guard citizen", true)]
    [InlineData("citizen", "guard citizen", true)]
    [InlineData("guardian", "guard citizen", false)]
    [InlineData("gua", "guard", true)]
    [InlineData("guard", "", false)]
    public void KeywordListsMatchByPrefixInTheSourceDirection(string name, string keywords, bool expected)
    {
        // is_name takes the candidate as the prefix and each keyword as the full word.
        Assert.Equal(expected, NameRules.MatchesKeywordList(name, keywords));
    }
}
