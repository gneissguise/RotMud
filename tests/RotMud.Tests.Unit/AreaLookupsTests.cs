using RotMud.Core.Domain;
using RotMud.IO.Area;
using Xunit;

namespace RotMud.Tests.Unit;

/// <summary>
/// Direct checks for the word-to-number tables used by the area loader. The
/// corpus exercises these indirectly; these cases pin the C table order and the
/// fallback values that a malformed record would hit.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AreaLookupsTests
{
    [Fact]
    public void KnownNamesMatchTheCConstTables()
    {
        Assert.Equal(5, AreaLookups.LookupItemType("weapon"));
        Assert.Equal(9, AreaLookups.LookupItemType("armor"));
        Assert.Equal(1, AreaLookups.LookupWeaponType("sword"));
        Assert.Equal(3, AreaLookups.LookupWeaponType("staff"));
        Assert.Equal(3, AreaLookups.LookupAttackType("slash"));
        Assert.Equal(8, AreaLookups.LookupPosition("standing"));
        Assert.Equal(1, AreaLookups.LookupSex("male"));
        Assert.Equal(2, AreaLookups.LookupSize("medium"));
        Assert.Equal(0, AreaLookups.LookupLiquid("water"));
        Assert.Equal(11, AreaLookups.LookupClass("paladin"));
        Assert.Equal(14, AreaLookups.LookupClan("rot"));
        Assert.Equal(1, AreaLookups.LookupRace("human"));
        Assert.Equal(1, AreaLookups.LookupSkill("acid blast"));
        Assert.Equal(1, AreaLookups.LookupSlot(70));
        Assert.Equal(MobProgTrigger.Speech, AreaLookups.LookupTrigger("speech"));
    }

    [Fact]
    public void UnknownNamesUseTheCFallbacks()
    {
        Assert.Equal(-1, AreaLookups.LookupItemType("nonsense"));
        Assert.Equal(0, AreaLookups.LookupWeaponType("nonsense"));
        Assert.Equal(0, AreaLookups.LookupAttackType("nonsense"));
        Assert.Equal(-1, AreaLookups.LookupPosition("nonsense"));
        Assert.Equal(-1, AreaLookups.LookupSex("nonsense"));
        Assert.Equal(-1, AreaLookups.LookupSize("nonsense"));
        Assert.Equal(-1, AreaLookups.LookupLiquid("nonsense"));
        Assert.Equal(-1, AreaLookups.LookupClass("nonsense"));
        Assert.Equal(0, AreaLookups.LookupClan("nonsense"));
        Assert.Equal(0, AreaLookups.LookupRace("nonsense"));
        Assert.Equal(-1, AreaLookups.LookupSkill("nonsense"));
        Assert.Equal(-1, AreaLookups.LookupSlot(9999));
        Assert.Equal(MobProgTrigger.None, AreaLookups.LookupTrigger("nonsense"));
    }
}
