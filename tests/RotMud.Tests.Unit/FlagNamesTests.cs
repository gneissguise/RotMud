using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers the <c>bit_name</c> family from <c>handler.c</c>, which the identify and staff commands
/// read.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FlagNamesTests
{
    [Fact]
    public void SeveralBitsKeepTheirSourceOrderAndSeparator()
    {
        Assert.Equal(
            "blind detect_invis curse",
            FlagNames.Affected(AffectedBy.Blind | AffectedBy.DetectInvis | AffectedBy.Curse));

        Assert.Equal(
            "prot_voodoo invisible sanctuary",
            FlagNames.Shield(ShieldFlags.ProtectVoodoo | ShieldFlags.Invisible | ShieldFlags.Sanctuary));

        Assert.Equal(
            "glow hum dark",
            FlagNames.Extra(ExtraFlags.Glow | ExtraFlags.Hum | ExtraFlags.Dark));
    }

    [Fact]
    public void AnEmptyVectorPrintsNone()
    {
        Assert.Equal("none", FlagNames.Affected(AffectedBy.None));
        Assert.Equal("none", FlagNames.Shield(ShieldFlags.None));
        Assert.Equal("none", FlagNames.Extra(ExtraFlags.None));
    }
}
