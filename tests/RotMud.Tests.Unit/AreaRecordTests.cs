using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Structural checks for the area records in <see cref="RotMud.Core.Domain"/>.
/// These guard the fixed-size slots and loader defaults that milestone 1.5 will
/// rely on.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AreaRecordTests
{
    [Fact]
    public void AreaHeaderUsesLoaderDefaults()
    {
        AreaHeader header = new() { FileName = "limbo.are", Name = "Limbo" };

        Assert.Equal("None", header.Builders);
        Assert.Equal("", header.Credits);
        Assert.Equal(9, header.Security);
        Assert.Equal(0, header.MinVnum);
        Assert.Equal(0, header.MaxVnum);
    }

    [Fact]
    public void RoomHasTwelveExitSlotsAndLoaderDefaults()
    {
        RoomData room = new() { Vnum = 3, Name = "The Corner", Description = "A corner." };

        Assert.Equal(12, room.Exits.Length);
        Assert.All(room.Exits, door => Assert.Null(door));
        Assert.Equal(100, room.HealRate);
        Assert.Equal(100, room.ManaRate);
        Assert.Equal("", room.Owner);
        Assert.Empty(room.ExtraDescriptions);
        Assert.Empty(room.Resets);
    }

    [Fact]
    public void DoorCarriesDirectionAndTarget()
    {
        DoorData door = new()
        {
            Direction = 2,
            Keywords = "gate",
            Description = "A gate leads south.",
            ExitInfo = ExitFlags.IsDoor | ExitFlags.Locked,
            Key = 3100,
            ToVnum = 3054,
        };

        Assert.Equal(2, door.Direction);
        Assert.Equal(3054, door.ToVnum);
        Assert.True(door.ExitInfo.HasFlag(ExitFlags.Locked));
    }

    [Fact]
    public void ShopHasFiveTradeSlots()
    {
        ShopData shop = new()
        {
            Keeper = 3000,
            ProfitBuy = 120,
            ProfitSell = 60,
            OpenHour = 6,
            CloseHour = 20,
        };

        Assert.Equal(5, shop.BuyTypes.Length);
        Assert.All(shop.BuyTypes, type => Assert.Equal(0, type));
    }

    [Fact]
    public void MobileDefaultsMatchTheLoader()
    {
        MobileData mob = new()
        {
            Vnum = 3000,
            PlayerName = "guard cityguard",
            ShortDescription = "the guard",
            LongDescription = "A guard stands here.",
            Description = "He looks alert.",
        };

        Assert.Equal(4, mob.ArmorClass.Length);
        Assert.Equal(0, mob.Hit.Count);
        Assert.Equal("none", mob.Material);
        Assert.Equal("", mob.DeathDescription);
        Assert.Equal("", mob.SayDescription);
        Assert.Empty(mob.MobProgs);
        Assert.False(mob.NewFormat);
    }

    [Fact]
    public void ObjectDefaultsMatchTheLoader()
    {
        ObjectData obj = new()
        {
            Vnum = 3001,
            Name = "sword",
            ShortDescription = "a sword",
            Description = "A plain sword.",
        };

        Assert.Equal(5, obj.Value.Length);
        Assert.Equal(100, obj.Condition);
        Assert.Empty(obj.Affects);
        Assert.Empty(obj.ExtraDescriptions);
    }

    [Fact]
    public void MobProgTriggerBitsMatchTheCHeader()
    {
        Assert.Equal(1UL << 0, (ulong)MobProgTrigger.Act);
        Assert.Equal(1UL << 11, (ulong)MobProgTrigger.Speech);
        Assert.Equal(1UL << 15, (ulong)MobProgTrigger.Surr);
    }

    [Fact]
    public void AffectWhereMatchesTheCHeader()
    {
        Assert.Equal(0, (int)AffectWhere.Affects);
        Assert.Equal(1, (int)AffectWhere.Object);
        Assert.Equal(6, (int)AffectWhere.Shields);
    }

    [Fact]
    public void MobProgBindingCanBeResolvedLater()
    {
        MobProgData code = new() { Vnum = 1001, Source = "say hello~" };
        MobProgBinding binding = new()
        {
            Trigger = MobProgTrigger.Greet,
            Vnum = 1001,
            Phrase = "100",
            Code = code,
        };

        Assert.Same(code, binding.Code);
        Assert.Equal(MobProgTrigger.Greet, binding.Trigger);
    }

    [Fact]
    public void HitDiceAreStoredAsDiceRoll()
    {
        MobileData mob = new()
        {
            Vnum = 3000,
            PlayerName = "guard",
            ShortDescription = "the guard",
            LongDescription = "A guard stands here.",
            Description = "He looks alert.",
            Hit = new DiceRoll(18, 9, 100),
        };

        Assert.Equal(18, mob.Hit.Count);
        Assert.Equal(9, mob.Hit.Sides);
        Assert.Equal(100, mob.Hit.Bonus);
    }
}
