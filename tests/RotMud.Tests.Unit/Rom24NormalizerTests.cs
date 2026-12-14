using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Area;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="Rom24Normalizer"/> and legacy area loading.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class Rom24NormalizerTests
{
    [Theory]
    [InlineData("ROT v1.2 format", AreaFlavor.Rot14)]
    [InlineData("ROT 1.4 format", AreaFlavor.Rot14)]
    [InlineData("ROM 2.4b6", AreaFlavor.Rom24)]
    [InlineData("  ROM 2.4b6  ", AreaFlavor.Rom24)]
    [InlineData("ROM 2.4", AreaFlavor.Rom24)]
    [InlineData("FROM 2.4", AreaFlavor.Rot14)]
    [InlineData("ROM 2.4 derived from ROT 1.4", AreaFlavor.Rom24)]
    [InlineData("ROT v1.2 (ROM 2.4 derived)", AreaFlavor.Rot14)]
    [InlineData("", AreaFlavor.Rot14)]
    public void DetectFlavor_ClassifiesLegacyFormatStrings(string text, AreaFlavor expected) => Assert.Equal(expected, Rom24Normalizer.DetectFlavor(text));

    [Fact]
    public void Normalize_Rom24_MovesSanctuaryAndClearsUnusedAffectedBits()
    {
        const ulong unused = (1UL << 1) | (1UL << 7) | (1UL << 13) | (1UL << 14);
        AffectedBy affected = (AffectedBy)(unused | (ulong)AffectedBy.Blind);
        AreaFile area = CreateArea(AreaFlavor.Rom24, CreateMobile(affected, ShieldFlags.Fire));

        AreaFile normalized = Rom24Normalizer.Normalize(area);
        MobileData mobile = Assert.Single(normalized.Mobiles);

        Assert.Equal(AffectedBy.Blind, mobile.AffectedBy);
        Assert.Equal(ShieldFlags.Fire | ShieldFlags.Sanctuary, mobile.ShieldedBy);
        Assert.NotSame(area, normalized);
        Assert.Equal(affected, area.Mobiles[0].AffectedBy);
    }

    [Fact]
    public void Normalize_Rom24_LeavesShieldsAloneWithoutSanctuary()
    {
        AreaFile area = CreateArea(
            AreaFlavor.Rom24,
            CreateMobile(AffectedBy.Charm, ShieldFlags.Ice));

        MobileData mobile = Assert.Single(Rom24Normalizer.Normalize(area).Mobiles);

        Assert.Equal(AffectedBy.Charm, mobile.AffectedBy);
        Assert.Equal(ShieldFlags.Ice, mobile.ShieldedBy);
    }

    [Fact]
    public void Normalize_Rot14_ReturnsTheOriginalArea()
    {
        AreaFile area = CreateArea(
            AreaFlavor.Rot14,
            CreateMobile(AffectedBy.Blind, ShieldFlags.Fire));

        AreaFile normalized = Rom24Normalizer.Normalize(area);

        Assert.Same(area, normalized);
    }

    [Fact]
    public void Load_Rom24LegacyHeader_NormalizesMobileSanctuary()
    {
        const string text =
            "#AREA\n" +
            "ROM 2.4b6~\n" +
            "rom.are~\n" +
            "Rom Test~\n" +
            "Credits~\n" +
            "1 99\n" +
            "#MOBILES\n" +
            "#1\n" +
            "guard cityguard~\n" +
            "the guard~\n" +
            "A guard stands here.~\n" +
            "He watches the gate.~\n" +
            "human~\n" +
            "0 H 0 0 0\n" +
            "10 0 1d10+0 1d10+100 1d5+0 slash\n" +
            "0 0 0 0\n" +
            "0 0 0 0\n" +
            "stand stand male 0\n" +
            "AHMV ABCDEFGHIJK medium none\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "rom.are");
        MobileData mobile = Assert.Single(area.Mobiles);

        Assert.Equal(AreaFlavor.Rom24, area.Flavor);
        Assert.Equal(AffectedBy.None, mobile.AffectedBy);
        Assert.True(mobile.ShieldedBy.HasFlag(ShieldFlags.Sanctuary));
    }

    [Fact]
    public void Load_UnmarkedRomHeader_ReadsMobileWithoutShieldField()
    {
        const string text =
            "#AREA\n" +
            "street.are~\n" +
            "The Street~\n" +
            "[35 50] Builder~\n" +
            "24000 24099\n" +
            "#MOBILES\n" +
            "#24005\n" +
            "guard~\n" +
            "the guard~\n" +
            "A guard stands here.~\n" +
            "A watchful guard.~\n" +
            "human~\n" +
            "AB H -500 7\n" +
            "40 3 15d10+1850 99d1+1 4d8+13 punch\n" +
            "-13 -13 -13 4\n" +
            "0 0 0 0\n" +
            "stand stand male 1722\n" +
            "0 0 medium 0\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "street.are");
        MobileData mobile = Assert.Single(area.Mobiles);

        Assert.Equal(AreaFlavor.Rom24, area.Flavor);
        Assert.Equal("street.are", area.Header.FileName);
        Assert.Equal("The Street", area.Header.Name);
        Assert.Equal("[35 50] Builder", area.Header.Credits);
        Assert.Equal(24000, area.Header.MinVnum);
        Assert.Equal(24099, area.Header.MaxVnum);
        Assert.Equal(-500, mobile.Alignment);
        Assert.Equal(7, mobile.Group);
        Assert.Equal(40, mobile.Level);
        Assert.Equal(3, mobile.HitRoll);
        Assert.Equal(AffectedBy.None, mobile.AffectedBy);
        Assert.True(mobile.ShieldedBy.HasFlag(ShieldFlags.Sanctuary));
    }

    [Fact]
    public void Load_AreaData_IsRot14()
    {
        const string text =
            "#AREADATA\n" +
            "Name Rot Test~\n" +
            "VNUMs 1 99\n" +
            "End\n" +
            "#$\n";

        Assert.Equal(AreaFlavor.Rot14, AreaLoader.Load(text, "rot.are").Flavor);
    }

    [Fact]
    public void Load_LegacyRotHeader_IsRot14()
    {
        const string text =
            "#AREA\n" +
            "ROT v1.2 format~\n" +
            "rot.are~\n" +
            "Rot Test~\n" +
            "Credits~\n" +
            "1 99\n" +
            "#$\n";

        Assert.Equal(AreaFlavor.Rot14, AreaLoader.Load(text, "rot.are").Flavor);
    }

    private static AreaFile CreateArea(AreaFlavor flavor, MobileData mobile) => new()
    {
        Header = new AreaHeader { FileName = "test.are", Name = "Test" },
        Flavor = flavor,
        Mobiles = [mobile],
    };

    private static MobileData CreateMobile(AffectedBy affected, ShieldFlags shielded) => new()
    {
        Vnum = 1,
        PlayerName = "guard",
        ShortDescription = "the guard",
        LongDescription = "A guard stands here.",
        Description = "He watches the gate.",
        AffectedBy = affected,
        ShieldedBy = shielded,
    };
}
