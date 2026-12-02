using RotMud.Core.Domain;
using RotMud.IO.Area;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="LegacyObjectConverter"/>. Rules come from
/// <c>convert_objects</c> and <c>convert_object</c> in
/// <c>rot14-src/src/db2.c</c>: level derivation walks the reset program, shop
/// stock gets per-item-type floors, and the second pass rewrites cost and the
/// type-specific value slots.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LegacyObjectConverterTests
{
    [Fact]
    public void Convert_SkipsAreasThatAreEntirelyNewFormat()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Objects.Add(NewObject(1000));
        file.Rooms.Add(MakeRoom(1000));

        IReadOnlyDictionary<int, ObjectData> converted = LegacyObjectConverter.Convert([file]);

        Assert.Empty(converted);
    }

    [Fact]
    public void ObjectReset_ClampsTheLevelToTwoBelowTheMobile()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Mobiles.Add(MakeMobile(3000, 10));
        file.Objects.Add(LegacyObject(1000));
        RoomData room = MakeRoom(1000);
        room.Resets.Add(new ResetData('M', 3000, 1, 1000, 1));
        room.Resets.Add(new ResetData('O', 1000, 1, 1000, 1));
        file.Rooms.Add(room);

        IReadOnlyDictionary<int, ObjectData> converted = LegacyObjectConverter.Convert([file]);

        ObjectData result = converted[1000];
        Assert.Equal(8, result.Level);
        Assert.Equal(80, result.Cost);
        Assert.True(result.NewFormat);
    }

    [Theory]
    [InlineData(0, 8)]
    [InlineData(3, 3)]
    [InlineData(20, 8)]
    public void ObjectReset_KeepsAnExplicitLevelBelowTheCap(int explicitLevel, int expected)
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Mobiles.Add(MakeMobile(3000, 10));
        file.Objects.Add(LegacyObject(1000, level: explicitLevel));
        RoomData room = MakeRoom(1000);
        room.Resets.Add(new ResetData('M', 3000, 1, 1000, 1));
        room.Resets.Add(new ResetData('O', 1000, 1, 1000, 1));
        file.Rooms.Add(room);

        IReadOnlyDictionary<int, ObjectData> converted = LegacyObjectConverter.Convert([file]);

        Assert.Equal(expected, converted[1000].Level);
    }

    [Fact]
    public void PutReset_TakesTheLevelOfTheContainer()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Mobiles.Add(MakeMobile(3000, 12));
        file.Objects.Add(LegacyObject(1000, level: 0));
        file.Objects.Add(LegacyObject(1001, level: 0));
        RoomData room = MakeRoom(1000);
        room.Resets.Add(new ResetData('M', 3000, 1, 1000, 1));
        room.Resets.Add(new ResetData('O', 1001, 1, 1000, 1));
        room.Resets.Add(new ResetData('P', 1000, 1, 1001, 1));
        file.Rooms.Add(room);

        IReadOnlyDictionary<int, ObjectData> converted = LegacyObjectConverter.Convert([file]);

        Assert.Equal(10, converted[1001].Level);
        Assert.Equal(10, converted[1000].Level);
    }

    [Fact]
    public void GiveReset_WithoutAShop_TakesTheMobileLevel()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Mobiles.Add(MakeMobile(3000, 15));
        file.Objects.Add(LegacyObject(1000));
        RoomData room = MakeRoom(1000);
        room.Resets.Add(new ResetData('M', 3000, 1, 1000, 1));
        room.Resets.Add(new ResetData('G', 1000, 1, 1000, 1));
        file.Rooms.Add(room);

        IReadOnlyDictionary<int, ObjectData> converted = LegacyObjectConverter.Convert([file]);

        Assert.Equal(15, converted[1000].Level);
    }

    [Theory]
    [InlineData(AreaLookups.ItemPotion, 0, 5)]
    [InlineData(AreaLookups.ItemPill, 0, 5)]
    [InlineData(AreaLookups.ItemWeapon, 0, 10)]
    [InlineData(AreaLookups.ItemScroll, 0, 10)]
    [InlineData(AreaLookups.ItemArmor, 0, 10)]
    [InlineData(AreaLookups.ItemWand, 0, 15)]
    [InlineData(AreaLookups.ItemTreasure, 0, 15)]
    [InlineData(AreaLookups.ItemStaff, 0, 20)]
    [InlineData(AreaLookups.ItemPotion, 12, 12)]
    [InlineData(AreaLookups.ItemPotion, 3, 5)]
    public void GiveReset_FromAShopKeeper_UsesTheItemTypeFloor(int itemType, int explicitLevel, int expected)
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Mobiles.Add(MakeMobile(3000, 15));
        file.Objects.Add(LegacyObject(1000, itemType: itemType, level: explicitLevel));
        file.Shops.Add(new ShopData { Keeper = 3000, ProfitBuy = 120, ProfitSell = 60, OpenHour = 0, CloseHour = 23 });
        RoomData room = MakeRoom(1000);
        room.Resets.Add(new ResetData('M', 3000, 1, 1000, 1));
        room.Resets.Add(new ResetData('G', 1000, 1, 1000, 1));
        file.Rooms.Add(room);

        IReadOnlyDictionary<int, ObjectData> converted = LegacyObjectConverter.Convert([file]);

        Assert.Equal(expected, converted[1000].Level);
    }

    [Fact]
    public void EquipReset_WithoutACurrentMobile_LeavesTheLevelAlone()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Mobiles.Add(MakeMobile(3000, 15));
        file.Objects.Add(LegacyObject(1000));
        RoomData room = MakeRoom(1000);
        room.Resets.Add(new ResetData('E', 1000, 1, 1000, 1));
        file.Rooms.Add(room);

        IReadOnlyDictionary<int, ObjectData> converted = LegacyObjectConverter.Convert([file]);

        Assert.Equal(0, converted[1000].Level);
        Assert.Equal(0, converted[1000].Cost);
    }

    [Fact]
    public void ObjectOutsideEveryAreaRange_StaysLegacy()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Objects.Add(LegacyObject(9000));

        IReadOnlyDictionary<int, ObjectData> converted = LegacyObjectConverter.Convert([file]);

        Assert.Empty(converted);
    }

    [Fact]
    public void WeaponConversion_RewritesTheDiceSlots()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Objects.Add(LegacyObject(1000, itemType: AreaLookups.ItemWeapon, level: 10));
        file.Rooms.Add(MakeRoom(1000));

        ObjectData result = LegacyObjectConverter.Convert([file])[1000];

        Assert.Equal(3, result.Value[1]);
        Assert.Equal(5, result.Value[2]);
    }

    [Fact]
    public void WeaponConversion_CapsTheDiceCountAtFive()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Objects.Add(LegacyObject(1000, itemType: AreaLookups.ItemWeapon, level: 30));
        file.Rooms.Add(MakeRoom(1000));

        ObjectData result = LegacyObjectConverter.Convert([file])[1000];

        Assert.Equal(5, result.Value[1]);
        Assert.Equal(7, result.Value[2]);
    }

    [Fact]
    public void ArmorConversion_SetsTheThreeArmourSlots()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Objects.Add(LegacyObject(1000, itemType: AreaLookups.ItemArmor, level: 12));
        file.Rooms.Add(MakeRoom(1000));

        ObjectData result = LegacyObjectConverter.Convert([file])[1000];

        Assert.Equal([5, 5, 5], result.Value[..3]);
    }

    [Fact]
    public void WandConversion_CopiesChargesIntoTheMaxChargeSlot()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Objects.Add(LegacyObject(1000, itemType: AreaLookups.ItemWand, level: 4, value: [1, 7, 0, 0, 0]));
        file.Rooms.Add(MakeRoom(1000));

        ObjectData result = LegacyObjectConverter.Convert([file])[1000];

        Assert.Equal(7, result.Value[2]);
    }

    [Fact]
    public void MoneyConversion_SetsValueToTheCost()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Objects.Add(LegacyObject(1000, itemType: AreaLookups.ItemMoney, level: 4));
        file.Rooms.Add(MakeRoom(1000));

        ObjectData result = LegacyObjectConverter.Convert([file])[1000];

        Assert.Equal(40, result.Cost);
        Assert.Equal(40, result.Value[0]);
    }

    [Fact]
    public void NegativeLevels_KeepThePreClampCost()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Objects.Add(LegacyObject(1000, itemType: AreaLookups.ItemMoney, level: -5));
        file.Rooms.Add(MakeRoom(1000));

        ObjectData result = LegacyObjectConverter.Convert([file])[1000];

        Assert.Equal(0, result.Level);
        Assert.Equal(-50, result.Cost);
        Assert.Equal(-50, result.Value[0]);
    }

    [Fact]
    public void WeaponConversion_KeepsAtLeastOneDieForNegativeLevels()
    {
        AreaFile file = MakeFile(1000, 1009);
        file.Objects.Add(LegacyObject(1000, itemType: AreaLookups.ItemWeapon, level: -9));
        file.Rooms.Add(MakeRoom(1000));

        ObjectData result = LegacyObjectConverter.Convert([file])[1000];

        Assert.Equal(1, result.Value[1]);
        Assert.Equal(-2, result.Value[2]);
        Assert.Equal(0, result.Level);
    }

    private static AreaFile MakeFile(int minVnum, int maxVnum) => new()
    {
        Header = new AreaHeader
        {
            FileName = "test.are",
            Name = "Test",
            MinVnum = minVnum,
            MaxVnum = maxVnum,
        },
    };

    private static RoomData MakeRoom(int vnum) => new()
    {
        Vnum = vnum,
        Name = "A room",
        Description = "",
    };

    private static MobileData MakeMobile(int vnum, int level) => new()
    {
        Vnum = vnum,
        PlayerName = "keeper",
        ShortDescription = "the keeper",
        LongDescription = "A keeper stands here.",
        Description = "",
        Level = level,
    };

    private static ObjectData LegacyObject(int vnum, int itemType = 0, int level = 0, int[]? value = null) => new()
    {
        Vnum = vnum,
        Name = "obj",
        ShortDescription = "an object",
        Description = "",
        ItemType = itemType,
        Level = level,
        Value = value ?? new int[ObjectData.ValueCount],
        NewFormat = false,
    };

    private static ObjectData NewObject(int vnum) => LegacyObject(vnum) with { NewFormat = true };
}
