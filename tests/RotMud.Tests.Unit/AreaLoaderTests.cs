using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Area;
using RotMud.IO.Lexing;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="AreaLoader"/>. The corpus assertions use the
/// shipped <c>limbo.are</c>, <c>shire.are</c>, and <c>chapel.are</c>; the legacy
/// and ordering tests use small synthetic files because the corpus contains no
/// <c>#MOBOLD</c> or <c>#OBJOLD</c> sections.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AreaLoaderTests
{
    [Fact]
    public void Load_Helps_KeepsLevelKeywordsAndText()
    {
        const string text = """
            #HELPS

            -1 DIKU~
            Original game idea, concept, and design.
            ~

            5 BUILDER~
            Builder help.
            ~

            0 $~

            #$
            """;

        AreaFile area = AreaLoader.Load(text, "helps.are");

        Assert.Equal(2, area.Helps.Count);
        Assert.Equal(-1, area.Helps[0].Level);
        Assert.Equal("DIKU", area.Helps[0].Keywords);
        Assert.Contains("Original game idea", area.Helps[0].Text, StringComparison.Ordinal);
        Assert.Equal(5, area.Helps[1].Level);
        Assert.Equal("BUILDER", area.Helps[1].Keywords);
    }

    [Fact]
    public void EverySectionNameResolvesThroughTheReaderTable()
    {
        string[] expected =
        [
            "AREADATA",
            "AREA",
            "HELPS",
            "MOBILES",
            "MOBOLD",
            "MOBPROGS",
            "OBJECTS",
            "OBJOLD",
            "RESETS",
            "ROOMS",
            "SHOPS",
            "SOCIALS",
            "SPECIALS",
        ];

        Assert.Equal(expected.Order(), AreaLoader.LoadContext.KnownSectionNames.Order());

        foreach (string section in expected)
        {
            Assert.True(AreaLoader.LoadContext.Handles(section), section);
        }

        Assert.False(AreaLoader.LoadContext.Handles("BOGUS"));
    }

    [Fact]
    public void Load_Limbo_ParsesHeaderObjectsAndRooms()
    {
        AreaFile area = AreaLoader.Load(CorpusPath("limbo.are"));

        Assert.Equal("Limbo", area.Header.Name);
        Assert.Equal("None", area.Header.Builders);
        Assert.Equal(9, area.Header.Security);
        Assert.Equal(1, area.Header.MinVnum);
        Assert.Equal(54, area.Header.MaxVnum);
        Assert.Empty(area.Mobiles);
        Assert.Equal(26, area.Objects.Count);
        Assert.Equal(3, area.Rooms.Count);
        Assert.Empty(area.Shops);
        Assert.Empty(area.MobProgs);
        Assert.Empty(area.Specials);

        ObjectData coin = area.Objects.Single(obj => obj.Vnum == 1);
        Assert.Equal("coin silver gcash", coin.Name);
        Assert.Equal("a silver coin", coin.ShortDescription);
        Assert.Equal("One miserable silver coin.", coin.Description);
        Assert.Equal("silver", coin.Material);
        Assert.Equal(20, coin.ItemType);
        Assert.Equal(WearFlags.Take, coin.WearFlags);
        Assert.Equal([1, 0, 0, 0, 0], coin.Value);
        Assert.Equal(10, coin.Weight);
        Assert.Equal(100, coin.Condition);
        Assert.Empty(coin.Affects);

        RoomData voidRoom = area.Rooms.Single(room => room.Vnum == 1);
        Assert.Equal("The Void", voidRoom.Name);
        Assert.Equal(RoomFlags.NoMob | RoomFlags.Indoors, voidRoom.Flags);
        Assert.Equal(1, voidRoom.SectorType);
        Assert.Equal(100, voidRoom.HealRate);
        Assert.Equal(100, voidRoom.ManaRate);

        RoomData limbo = area.Rooms.Single(room => room.Vnum == 2);
        Assert.Equal(RoomFlags.Indoors, limbo.Flags);
        DoorData door = Assert.IsType<DoorData>(limbo.Exits[4]);
        Assert.Equal(4, door.Direction);
        Assert.Equal(3001, door.ToVnum);
        Assert.Equal(-1, door.Key);
        Assert.Equal(ExitFlags.None, door.ExitInfo);
    }

    [Fact]
    public void Load_Shire_ParsesMobilesObjectsRoomsShopsAndSpecials()
    {
        AreaFile area = AreaLoader.Load(CorpusPath("shire.are"));

        Assert.Equal("Shire", area.Header.Name);
        Assert.Equal(1100, area.Header.MinVnum);
        Assert.Equal(1199, area.Header.MaxVnum);
        Assert.Equal(32, area.Mobiles.Count);
        Assert.Equal(19, area.Objects.Count);
        Assert.Equal(58, area.Rooms.Count);
        Assert.Equal(5, area.Shops.Count);
        Assert.Equal(10, area.Specials.Count);
        Assert.Empty(area.MobProgs);

        MobileData wizard = area.Mobiles.Single(mob => mob.Vnum == 1100);
        Assert.Equal("oldstyle elven wizard", wizard.PlayerName);
        Assert.Equal(1, wizard.Race);
        Assert.Equal(35, wizard.Level);
        Assert.Equal(500, wizard.Alignment);
        Assert.Equal(0, wizard.Group);
        Assert.Equal(0, wizard.HitRoll);
        Assert.Equal(new(3, 9, 258), wizard.Hit);
        Assert.Equal(new(18, 9, 100), wizard.Mana);
        Assert.Equal(new(2, 6, 3), wizard.Damage);
        Assert.Equal(0, wizard.DamageType);
        Assert.Equal([-30, -30, -30, 40], wizard.ArmorClass);
        Assert.Equal(8, wizard.StartPosition);
        Assert.Equal(8, wizard.DefaultPosition);
        Assert.Equal(1, wizard.Sex);
        Assert.Equal(105, wizard.Wealth);
        Assert.Equal(2, wizard.Size);
        Assert.Equal("0", wizard.Material);
        Assert.True(wizard.NewFormat);
        Assert.True(wizard.Act.HasFlag(ActFlags.IsNpc));
        Assert.True(wizard.Act.HasFlag(ActFlags.Sentinel));
        Assert.True(wizard.Act.HasFlag(ActFlags.StayArea));
        Assert.True(wizard.Act.HasFlag(ActFlags.Mage));
        Assert.Equal(AffectedBy.DetectInvis, wizard.AffectedBy);
        Assert.Equal(ShieldFlags.None, wizard.ShieldedBy);
        Assert.Equal(OffenseFlags.Dodge | OffenseFlags.AssistVnum, wizard.Offense);
        Assert.Equal(FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal, wizard.Form);
        Assert.Equal(
            PartFlags.Head | PartFlags.Arms | PartFlags.Legs | PartFlags.Heart | PartFlags.Brains | PartFlags.Guts
            | PartFlags.Hands | PartFlags.Feet | PartFlags.Fingers | PartFlags.Ear | PartFlags.Eye,
            wizard.Parts);

        ObjectData staff = area.Objects.Single(obj => obj.Vnum == 1100);
        Assert.Equal(1, staff.ItemType);
        Assert.Equal(ExtraFlags.Magic, staff.ExtraFlags);
        Assert.Equal(WearFlags.Take, staff.WearFlags);
        Assert.Equal([0, 0, 999, 0, 0], staff.Value);
        Assert.Equal(9, staff.Level);
        Assert.Equal(80, staff.Weight);
        Assert.Equal(550, staff.Cost);
        AffectData staffApply = Assert.Single(staff.Affects);
        Assert.Equal(AffectWhere.Object, staffApply.Where);
        Assert.Equal(9, staffApply.Level);
        Assert.Equal(4, staffApply.Location);
        Assert.Equal(1, staffApply.Modifier);

        ObjectData sting = area.Objects.Single(obj => obj.Vnum == 1101);
        Assert.Equal(5, sting.ItemType);
        Assert.Equal("mithril", sting.Material);
        Assert.Equal([2, 2, 7, 10, 0], sting.Value);
        Assert.Equal(33, sting.Level);
        Assert.Equal(10, sting.Weight);
        Assert.Equal(3500, sting.Cost);
        Assert.Equal(100, sting.Condition);

        RoomData path = area.Rooms.Single(room => room.Vnum == 1100);
        Assert.Equal("A dimly lit path", path.Name);
        Assert.Equal(RoomFlags.None, path.Flags);
        Assert.Equal(3, path.SectorType);
        Assert.Equal(1101, path.Exits[0]!.ToVnum);
        Assert.Equal(6000, path.Exits[2]!.ToVnum);

        ShopData shop = area.Shops.Single(s => s.Keeper == 1113);
        Assert.Equal(5, shop.BuyTypes.Length);
        Assert.Equal([17, 0, 0, 0, 0], shop.BuyTypes);
        Assert.Equal(150, shop.ProfitBuy);
        Assert.Equal(50, shop.ProfitSell);
        Assert.Equal(0, shop.OpenHour);
        Assert.Equal(23, shop.CloseHour);

        Assert.Equal("spec_cast_mage", area.Specials[1100]);
    }

    [Fact]
    public void Load_Chapel_ParsesMobsAndSpecials()
    {
        AreaFile area = AreaLoader.Load(CorpusPath("chapel.are"));

        Assert.Equal("Chapel", area.Header.Name);
        Assert.Equal(3400, area.Header.MinVnum);
        Assert.Equal(3499, area.Header.MaxVnum);
        Assert.Equal(17, area.Mobiles.Count);
        Assert.Equal(24, area.Objects.Count);
        Assert.Equal(67, area.Rooms.Count);
        Assert.Empty(area.Shops);
        Assert.Equal(14, area.Specials.Count);

        MobileData skeleton = area.Mobiles.Single(mob => mob.Vnum == 3400);
        Assert.Equal(1, skeleton.Race);
        Assert.Equal(1, skeleton.Level);
        Assert.Equal(new(2, 6, 10), skeleton.Hit);
        Assert.Equal(new(0, 9, 100), skeleton.Mana);
        Assert.Equal(new(1, 4, 0), skeleton.Damage);
        Assert.Equal([90, 90, 90, 100], skeleton.ArmorClass);
        Assert.Equal(ActFlags.IsNpc | ActFlags.Aggressive, skeleton.Act);
        Assert.Equal(AffectedBy.None, skeleton.AffectedBy);
        Assert.Equal(
            OffenseFlags.Disarm | OffenseFlags.Dodge | OffenseFlags.Trip | OffenseFlags.AssistVnum,
            skeleton.Offense);
        Assert.Equal(8, skeleton.StartPosition);
        Assert.Equal(8, skeleton.DefaultPosition);
        Assert.Equal(1, skeleton.Sex);
        Assert.Equal(0, skeleton.Wealth);
    }

    [Fact]
    public void Load_LegacyAreaHeader_UsesFileFields()
    {
        const string text =
            "#AREA\n" +
            "ROT v1.4 format~\n" +
            "test.are~\n" +
            "Test Area~\n" +
            "Test Credits~\n" +
            "100 199\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "test.are");

        Assert.Equal("test.are", area.Header.FileName);
        Assert.Equal("Test Area", area.Header.Name);
        Assert.Equal("Test Credits", area.Header.Credits);
        Assert.Equal("None", area.Header.Builders);
        Assert.Equal(9, area.Header.Security);
        Assert.Equal(100, area.Header.MinVnum);
        Assert.Equal(199, area.Header.MaxVnum);
    }

    [Fact]
    public void Load_LegacyMobile_ConvertsDiceArmorAndRaceDefaults()
    {
        const string text =
            "#AREADATA\n" +
            "Name Legacy~\n" +
            "VNUMs 1 99\n" +
            "End\n" +
            "#MOBOLD\n" +
            "#1\n" +
            "oldstyle guard~\n" +
            "the guard~\n" +
            "a guard stands here.~\n" +
            "A guard watches the road.~\n" +
            "0 0 500 S 10\n" +
            "0 0 0 d 1 + 0 0 d 1 + 0\n" +
            "100 0 8 8 1\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "legacy.are");
        MobileData mob = Assert.Single(area.Mobiles);

        Assert.Equal("A guard stands here.", mob.LongDescription);
        Assert.Equal("A guard watches the road.", mob.Description);
        Assert.Equal(1, mob.Race);
        Assert.Equal(10, mob.Level);
        Assert.Equal(500, mob.Alignment);
        Assert.Equal(new(2, 33, 96), mob.Hit);
        Assert.Equal(new(10, 10, 100), mob.Mana);
        Assert.Equal(new(3, 5, 7), mob.Damage);
        Assert.Contains(mob.DamageType, (int[])[3, 7, 11]);
        Assert.Equal([38, 38, 38, 69], mob.ArmorClass);
        Assert.Equal(8, mob.StartPosition);
        Assert.Equal(8, mob.DefaultPosition);
        Assert.Equal(1, mob.Sex);
        Assert.Equal(0, mob.Wealth);
        Assert.Equal(2, mob.Size);
        Assert.Equal("none", mob.Material);
        Assert.Equal(4, mob.ArmorClass.Length);
        Assert.Empty(mob.MobProgs);
        Assert.Equal("", mob.DeathDescription);
        Assert.Equal("", mob.SayDescription);
        Assert.False(mob.NewFormat);
        Assert.True(mob.Act.HasFlag(ActFlags.IsNpc));
        Assert.True(mob.Act.HasFlag(ActFlags.Warrior));
        Assert.Equal(
            OffenseFlags.Dodge | OffenseFlags.Disarm | OffenseFlags.Trip | OffenseFlags.AssistVnum,
            mob.Offense);
        Assert.Equal(FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal, mob.Form);
        Assert.Equal(PartFlags.Head | PartFlags.Arms | PartFlags.Legs | PartFlags.Heart | PartFlags.Brains | PartFlags.Guts, mob.Parts);
    }

    [Fact]
    public void Load_LegacyMobile_PicksTheDamageTypeFromTheVnum()
    {
        const string text =
            "#AREADATA\n" +
            "Name Legacy~\n" +
            "VNUMs 1 99\n" +
            "End\n" +
            "#MOBOLD\n" +
            "#1\n" +
            "oldstyle guard~\n" +
            "the guard~\n" +
            "a guard stands here.~\n" +
            "A guard watches the road.~\n" +
            "0 0 500 S 10\n" +
            "0 0 0 d 1 + 0 0 d 1 + 0\n" +
            "100 0 8 8 1\n" +
            "#0\n" +
            "#$\n";

        MobileData first = Assert.Single(AreaLoader.Load(text, "legacy.are").Mobiles);
        MobileData again = Assert.Single(AreaLoader.Load(text, "legacy.are").Mobiles);

        // The C source rolled number_range(1,4) here. Booting the same area twice has to produce the
        // same mobiles, so the vnum decides: 1 % 3 is 1, which is pound.
        Assert.Equal(7, first.DamageType);
        Assert.Equal(first.DamageType, again.DamageType);
    }

    [Fact]
    public void Load_LegacyMobileWithAnImpossibleLevel_IsRefused()
    {
        // convert_mobile squares the level. A value far outside the game would overflow the
        // arithmetic and throw a raw argument exception out of the loader instead of a format
        // error naming the record.
        const string text =
            "#AREADATA\n" +
            "Name Legacy~\n" +
            "VNUMs 1 99\n" +
            "End\n" +
            "#MOBOLD\n" +
            "#1\n" +
            "oldstyle guard~\n" +
            "the guard~\n" +
            "a guard stands here.~\n" +
            "A guard watches the road.~\n" +
            "0 0 500 S 999999\n" +
            "0 0 0 d 1 + 0 0 d 1 + 0\n" +
            "100 0 8 8 1\n" +
            "#0\n" +
            "#$\n";

        AreaFormatException error = Assert.Throws<AreaFormatException>(() => AreaLoader.Load(text, "legacy.are"));

        Assert.Contains("out of range", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_LegacyObject_ParsesPreConversionFields()
    {
        const string text =
            "#AREADATA\n" +
            "Name Legacy~\n" +
            "VNUMs 1 99\n" +
            "End\n" +
            "#OBJOLD\n" +
            "#1\n" +
            "Two-Handed Sword~\n" +
            "a two-handed sword~\n" +
            "a heavy sword.~\n" +
            "~\n" +
            "5 0 A\n" +
            "10 0 0 0\n" +
            "100 50 0\n" +
            "A\n" +
            "1 2\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "legacy.are");
        ObjectData obj = Assert.Single(area.Objects);

        Assert.Equal("Two-Handed Sword", obj.Name);
        Assert.Equal("a two-handed sword", obj.ShortDescription);
        Assert.Equal("A heavy sword.", obj.Description);
        Assert.Equal("", obj.Material);
        Assert.Equal(5, obj.ItemType);
        Assert.Equal(WearFlags.Take, obj.WearFlags);
        Assert.Equal(5, obj.Value.Length);
        Assert.Equal([10, 0, 0, 0, 32], obj.Value);
        Assert.Empty(obj.ExtraDescriptions);
        Assert.Equal(0, obj.Level);
        Assert.Equal(100, obj.Weight);
        Assert.Equal(50, obj.Cost);
        Assert.Equal(100, obj.Condition);
        Assert.False(obj.NewFormat);
        AffectData apply = Assert.Single(obj.Affects);
        Assert.Equal(AffectWhere.Object, apply.Where);
        Assert.Equal(20, apply.Level);
        Assert.Equal(1, apply.Location);
        Assert.Equal(2, apply.Modifier);
    }

    [Fact]
    public void Load_ResetsBeforeRooms_AttachesAfterParsing()
    {
        const string text =
            "#AREADATA\n" +
            "Name Order~\n" +
            "VNUMs 1 10\n" +
            "End\n" +
            "#RESETS\n" +
            "M 0 1 1 1 1\n" +
            "S\n" +
            "#ROOMS\n" +
            "#1\n" +
            "Room~\n" +
            "A plain room.~\n" +
            "0 0 1\n" +
            "S\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "order.are");
        RoomData room = Assert.Single(area.Rooms);

        ResetData reset = Assert.Single(room.Resets);
        Assert.Equal(new ResetData('M', 1, 1, 1, 1), reset);
    }

    [Fact]
    public void Load_DoorReset_AdjustsTheDoorWithoutStoringAReset()
    {
        const string text =
            "#AREADATA\n" +
            "Name Door~\n" +
            "VNUMs 1 10\n" +
            "End\n" +
            "#ROOMS\n" +
            "#1\n" +
            "Room~\n" +
            "A plain room.~\n" +
            "0 0 1\n" +
            "D0\n" +
            "A north door.~\n" +
            "door~\n" +
            "1 -1 2\n" +
            "S\n" +
            "#0\n" +
            "#RESETS\n" +
            "D 0 1 0 2\n" +
            "S\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "door.are");
        RoomData room = Assert.Single(area.Rooms);
        DoorData door = Assert.IsType<DoorData>(room.Exits[0]);

        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked, door.ExitInfo);
        Assert.Empty(room.Resets);
    }

    [Fact]
    public void Load_RejectsDoorResetOutsideStandardDirections()
    {
        const string text =
            "#AREADATA\n" +
            "Name Door~\n" +
            "VNUMs 1 10\n" +
            "End\n" +
            "#ROOMS\n" +
            "#1\n" +
            "Room~\n" +
            "A plain room.~\n" +
            "0 0 1\n" +
            "D6\n" +
            "A weird door.~\n" +
            "door~\n" +
            "1 -1 2\n" +
            "S\n" +
            "#0\n" +
            "#RESETS\n" +
            "D 0 1 6 2\n" +
            "S\n" +
            "#$\n";

        AreaFormatException exception = Assert.Throws<AreaFormatException>(
            () => AreaLoader.Load(text, "door.are"));

        Assert.Contains("bad door number 6", exception.Message);
    }

    [Fact]
    public void Load_MobProgsBeforeMobiles_ResolvesBindings()
    {
        const string text =
            "#AREADATA\n" +
            "Name Prog~\n" +
            "VNUMs 1 10\n" +
            "End\n" +
            "#MOBPROGS\n" +
            "#500\n" +
            "say hi~\n" +
            "#0\n" +
            "#MOBILES\n" +
            "#1\n" +
            "prog guard~\n" +
            "the guard~\n" +
            "A guard stands here.~\n" +
            "~\n" +
            "human~\n" +
            "A 0 0 0 0\n" +
            "1 0 1d1+0 1d1+0 1d1+0 none\n" +
            "0 0 0 0\n" +
            "0 0 0 0\n" +
            "stand stand male 0\n" +
            "AHMV ABCDEFGHIJK medium none\n" +
            "M greet 500 100~\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "prog.are");
        MobileData mob = Assert.Single(area.Mobiles);

        Assert.Equal(MobProgTrigger.Greet, mob.MobProgFlags);
        MobProgBinding binding = Assert.Single(mob.MobProgs);
        Assert.Equal(MobProgTrigger.Greet, binding.Trigger);
        Assert.Equal(500, binding.Vnum);
        Assert.Equal("100", binding.Phrase);
        Assert.NotNull(binding.Code);
        Assert.Equal("say hi", binding.Code.Source);
    }

    [Fact]
    public void Load_MultipleMobProgBindings_RunInReverseFileOrder()
    {
        const string text =
            "#AREADATA\n" +
            "Name Prog~\n" +
            "VNUMs 1 10\n" +
            "End\n" +
            "#MOBPROGS\n" +
            "#500\n" +
            "first~\n" +
            "#501\n" +
            "second~\n" +
            "#0\n" +
            "#MOBILES\n" +
            "#1\n" +
            "prog guard~\n" +
            "the guard~\n" +
            "A guard stands here.~\n" +
            "~\n" +
            "human~\n" +
            "A 0 0 0 0\n" +
            "1 0 1d1+0 1d1+0 1d1+0 none\n" +
            "0 0 0 0\n" +
            "0 0 0 0\n" +
            "stand stand male 0\n" +
            "AHMV ABCDEFGHIJK medium none\n" +
            "M greet 500 100~\n" +
            "M greet 501 100~\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "prog.are");
        MobileData mob = Assert.Single(area.Mobiles);

        Assert.Collection(
            mob.MobProgs,
            first => Assert.Equal(501, first.Vnum),
            second => Assert.Equal(500, second.Vnum));
        Assert.All(mob.MobProgs, binding => Assert.NotNull(binding.Code));
    }

    [Fact]
    public void Load_Socials_KeepsEveryMessageInSourceOrder()
    {
        const string text =
            "#SOCIALS\n" +
            "smile 1 0\n" +
            "You smile happily.\n" +
            "$n smiles happily.\n" +
            "You smile at $M.\n" +
            "$n beams a smile at $N.\n" +
            "$n smiles at you.\n" +
            "There's no one by that name around.\n" +
            "You smile at yourself.\n" +
            "$n smiles at $mself.\n" +
            "kiss 0 0\n" +
            "Isn't there someone you want to kiss?\n" +
            "$\n" +
            "You kiss $M.\n" +
            "#\n" +
            "#0\n" +
            "#AREADATA\n" +
            "Name Help~\n" +
            "VNUMs 1 10\n" +
            "End\n" +
            "#ROOMS\n" +
            "#1\n" +
            "Room~\n" +
            "A plain room.~\n" +
            "0 0 1\n" +
            "S\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "help.are");

        Assert.Equal("Help", area.Header.Name);
        Assert.Single(area.Rooms);
        Assert.Equal(2, area.Socials.Count);

        SocialData smile = area.Socials[0];

        Assert.Equal("smile", smile.Name);
        Assert.Equal("You smile happily.", smile.CharNoArg);
        Assert.Equal("$n smiles happily.", smile.OthersNoArg);
        Assert.Equal("You smile at $M.", smile.CharFound);
        Assert.Equal("$n beams a smile at $N.", smile.OthersFound);
        Assert.Equal("$n smiles at you.", smile.VictFound);
        Assert.Equal("There's no one by that name around.", smile.CharNotFound);
        Assert.Equal("You smile at yourself.", smile.CharAuto);
        Assert.Equal("$n smiles at $mself.", smile.OthersAuto);

        SocialData kiss = area.Socials[1];

        Assert.Equal("kiss", kiss.Name);
        Assert.Equal("Isn't there someone you want to kiss?", kiss.CharNoArg);
        Assert.Equal("", kiss.OthersNoArg);
        Assert.Equal("You kiss $M.", kiss.CharFound);

        // A '#' ends the record early, so the remaining messages stay empty.
        Assert.Equal("", kiss.OthersFound);
        Assert.Equal("", kiss.VictFound);
        Assert.Equal("", kiss.CharNotFound);
        Assert.Equal("", kiss.CharAuto);
        Assert.Equal("", kiss.OthersAuto);
    }

    [Fact]
    public void Load_SocialFile_ParsesEveryShippedRecord()
    {
        AreaFile area = AreaLoader.Load(CorpusPath("social.are"));

        Assert.Equal(244, area.Socials.Count);
        Assert.All(area.Socials, social => Assert.False(string.IsNullOrWhiteSpace(social.Name)));

        SocialData smile = Assert.Single(area.Socials, social => social.Name == "smile");

        Assert.Equal("You smile happily.", smile.CharNoArg);
        Assert.Equal("$n beams a smile at $N.", smile.OthersFound);
        Assert.Equal("$n smiles at $mself.", smile.OthersAuto);
    }

    [Fact]
    public void Load_RejectsUnknownSections()
    {
        const string text =
            "#AREADATA\n" +
            "Name Bad~\n" +
            "End\n" +
            "#NONSENSE\n" +
            "#$\n";

        AreaFormatException exception = Assert.Throws<AreaFormatException>(
            () => AreaLoader.Load(text, "bad.are"));

        Assert.Contains("Unknown section", exception.Message);
        Assert.Equal("bad.are", exception.SourceName);
    }

    [Fact]
    public void Load_RejectsDuplicateVnums()
    {
        const string text =
            "#AREADATA\n" +
            "Name Dup~\n" +
            "End\n" +
            "#ROOMS\n" +
            "#1\n" +
            "One~\n" +
            "~\n" +
            "0 0 1\n" +
            "S\n" +
            "#1\n" +
            "Two~\n" +
            "~\n" +
            "0 0 1\n" +
            "S\n" +
            "#0\n" +
            "#$\n";

        AreaFormatException exception = Assert.Throws<AreaFormatException>(
            () => AreaLoader.Load(text, "dup.are"));

        Assert.Contains("Duplicate room vnum 1", exception.Message);
    }

    [Fact]
    public void Load_RetainsResetsThatTargetRoomsInAnotherFile()
    {
        const string text =
            "#AREADATA\n" +
            "Name Cross~\n" +
            "VNUMs 1000 1099\n" +
            "End\n" +
            "#ROOMS\n" +
            "#1000\n" +
            "One~\n" +
            "~\n" +
            "0 0 1\n" +
            "S\n" +
            "#0\n" +
            "#RESETS\n" +
            "M 0 3000 1 2000 2\n" +
            "S\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "cross.are");

        Assert.Empty(area.Rooms[0].Resets);
        OrphanReset orphan = Assert.Single(area.OrphanResets);
        Assert.Equal(2000, orphan.RoomVnum);
        Assert.Equal('M', orphan.Reset.Command);
        Assert.Equal(3000, orphan.Reset.Arg1);
    }

    [Fact]
    public void Load_MinimalArea_UsesTheLoaderDefaults()
    {
        const string text =
            "#AREADATA\n" +
            "Name Defaults~\n" +
            "VNUMs 1000 1099\n" +
            "End\n" +
            "#ROOMS\n" +
            "#1000\n" +
            "Empty Room~\n" +
            "A bare room.~\n" +
            "0 0 0\n" +
            "S\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "defaults.are");

        Assert.Equal("", area.Header.Builders);
        Assert.Equal("", area.Header.Credits);
        Assert.Equal(9, area.Header.Security);
        Assert.Equal(1000, area.Header.MinVnum);
        Assert.Equal(1099, area.Header.MaxVnum);

        RoomData room = Assert.Single(area.Rooms);
        Assert.Equal(12, room.Exits.Length);
        Assert.All(room.Exits, exit => Assert.Null(exit));
        Assert.Equal(100, room.HealRate);
        Assert.Equal(100, room.ManaRate);
        Assert.Equal("", room.Owner);
        Assert.Empty(room.ExtraDescriptions);
        Assert.Empty(room.Resets);
    }

    [Fact]
    public void Load_ObjectAffects_ParseEveryTarget()
    {
        const string text =
            "#AREADATA\n" +
            "Name Affects~\n" +
            "VNUMs 1000 1099\n" +
            "End\n" +
            "#OBJECTS\n" +
            "#1000\n" +
            "trinket token~\n" +
            "a trinket~\n" +
            "A small trinket.~\n" +
            "iron~\n" +
            "trash\n" +
            "0\n" +
            "A\n" +
            "0 0 0 0 0\n" +
            "0 1 1 P\n" +
            "A 1 0\n" +
            "F A 0 0 0\n" +
            "F S 0 0 0\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "affects.are");
        ObjectData obj = Assert.Single(area.Objects);

        Assert.Equal(3, obj.Affects.Count);
        Assert.Equal(AffectWhere.Object, obj.Affects[0].Where);
        Assert.Equal(AffectWhere.Affects, obj.Affects[1].Where);
        Assert.Equal(AffectWhere.Shields, obj.Affects[2].Where);
        Assert.Equal(1, (int)AffectWhere.Object);
        Assert.Equal(0, (int)AffectWhere.Affects);
        Assert.Equal(6, (int)AffectWhere.Shields);
    }

    [Fact]
    public void Load_MobProgBindings_ParseTheTriggerBits()
    {
        const string text =
            "#AREADATA\n" +
            "Name Triggers~\n" +
            "VNUMs 1000 1099\n" +
            "End\n" +
            "#MOBPROGS\n" +
            "#500\n" +
            "say hi~\n" +
            "#0\n" +
            "#MOBILES\n" +
            "#1000\n" +
            "prog guard~\n" +
            "the guard~\n" +
            "A guard stands here.~\n" +
            "~\n" +
            "human~\n" +
            "A 0 0 0 0\n" +
            "1 0 1d1+0 1d1+0 1d1+0 none\n" +
            "0 0 0 0\n" +
            "0 0 0 0\n" +
            "stand stand male 0\n" +
            "AHMV ABCDEFGHIJK medium none\n" +
            "M act 500 100~\n" +
            "M speech 500 100~\n" +
            "M surr 500 100~\n" +
            "#0\n" +
            "#$\n";

        AreaFile area = AreaLoader.Load(text, "triggers.are");
        MobileData mob = Assert.Single(area.Mobiles);

        Assert.Equal(MobProgTrigger.Act | MobProgTrigger.Speech | MobProgTrigger.Surr, mob.MobProgFlags);
        Assert.Equal(1UL << 0, (ulong)(mob.MobProgFlags & MobProgTrigger.Act));
        Assert.Equal(1UL << 11, (ulong)(mob.MobProgFlags & MobProgTrigger.Speech));
        Assert.Equal(1UL << 15, (ulong)(mob.MobProgFlags & MobProgTrigger.Surr));
        Assert.Equal(3, mob.MobProgs.Count);
    }

    private static string CorpusPath(string name)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "rot14-src", "area", name);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not find rot14-src/area/{name}.");
    }
}
