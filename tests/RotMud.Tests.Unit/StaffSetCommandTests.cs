using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>set</c> and its four editors: the character fields, the skill percentages, the object
/// values, and the room sector.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class StaffSetCommandTests
{
    [Fact]
    public void Set_WithNoArgument_PrintsTheUsageBlock()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        string text = Run(fixture, staff, "set");

        Assert.Contains("Syntax:", text, StringComparison.Ordinal);
        Assert.Contains("  set mob   <name> <field> <value>", text, StringComparison.Ordinal);
        Assert.Contains("  set char  <name> <field> <value>", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Set_WithAnUnknownKindWord_PrintsTheUsageBlock()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(
            "  set skill <name> <spell or skill> <value>",
            Run(fixture, staff, "set nonsense"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetChar_Strength_WritesThePermanentStat()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        Run(fixture, staff, "set char Novice str 15");

        Assert.Equal(15, victim.PermStats[Stats.Strength]);
    }

    [Fact]
    public void SetChar_Strength_RefusesBelowTheRaceFloor()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        Assert.Contains(
            "Strength range is 3 to",
            Run(fixture, staff, "set char Novice str 2"),
            StringComparison.Ordinal);
        Assert.Equal(Stats.Default, victim.PermStats[Stats.Strength]);
    }

    [Fact]
    public void SetChar_Strength_MustBeSpelledOut()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        // str is the one field checked with str_cmp, so a prefix falls through to the usage block.
        Assert.Contains(
            "  set char <name> <field> <value>",
            Run(fixture, staff, "set char Novice st 15"),
            StringComparison.Ordinal);
        Assert.Equal(Stats.Default, victim.PermStats[Stats.Strength]);
    }

    [Fact]
    public void SetChar_Level_IsOnlyForMobiles()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mortal("Novice");

        Assert.Contains(
            "Not on PC's.",
            Run(fixture, staff, "set char Novice level 5"),
            StringComparison.Ordinal);

        Character mobile = fixture.Mobile("guard");

        Run(fixture, staff, "set char guard lev 12");

        Assert.Equal(12, mobile.Level);
    }

    [Fact]
    public void SetChar_Level_RefusesAboveTheBuildersOwnLevel()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 108);
        Character mobile = fixture.Mobile("guard");

        Assert.Contains(
            "Level range is 0 to 108.",
            Run(fixture, staff, "set char guard level 109"),
            StringComparison.Ordinal);
        Assert.NotEqual(109, mobile.Level);
    }

    [Fact]
    public void SetChar_Vitals_WriteTheMaximum()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        Run(fixture, staff, "set char Novice hp 500");
        Run(fixture, staff, "set char Novice mana 700");
        Run(fixture, staff, "set char Novice move 900");

        Assert.Equal(500, victim.Vitals.MaxHit);
        Assert.Equal(700, victim.Vitals.MaxMana);
        Assert.Equal(900, victim.Vitals.MaxMove);
    }

    [Fact]
    public void SetChar_Hp_RefusesAnOutOfRangeValue()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mortal("Novice");

        Assert.Contains(
            "Hp range is -10 to 30,000 hit points.",
            Run(fixture, staff, "set char Novice hp 40000"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetChar_Currency_WritesEachTier()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        Run(fixture, staff, "set char Novice platinum 3");
        Run(fixture, staff, "set char Novice gold 40");
        Run(fixture, staff, "set char Novice silver 900");

        Assert.Equal(3, victim.Currency.Platinum);
        Assert.Equal(40, victim.Currency.Gold);
        Assert.Equal(900, victim.Currency.Silver);
    }

    [Fact]
    public void SetChar_Quest_RefusesAMobile()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mobile("guard");

        Assert.Contains(
            "NPC's don't need quest points.",
            Run(fixture, staff, "set char guard quest 10"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetChar_Conditions_RefuseAMobileAndAcceptAPlayer()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        fixture.Mobile("guard");

        Assert.Contains(
            "Not on NPC's.",
            Run(fixture, staff, "set char guard thirst 10"),
            StringComparison.Ordinal);

        Run(fixture, staff, "set char Novice thirst 10");

        Assert.Equal(10, victim.Conditions[Conditions.Thirst]);
    }

    [Fact]
    public void SetChar_Class_RefusesAMobileAndListsTheClasses()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        fixture.Mobile("guard");

        Assert.Contains(
            "Mobiles have no class.",
            Run(fixture, staff, "set char guard class warrior"),
            StringComparison.Ordinal);

        string refusal = Run(fixture, staff, "set char Novice class bogus");

        Assert.Contains("Possible classes are: mage cleric thief", refusal, StringComparison.Ordinal);

        Run(fixture, staff, "set char Novice class warrior");

        Assert.Equal(3, victim.Class);
    }

    [Fact]
    public void SetChar_Race_AcceptsAPlayerRaceAndRefusesAnythingElse()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        Run(fixture, staff, "set char Novice race elf");

        Assert.Equal(RaceTable.Lookup("elf")!.Index, victim.Race);

        Assert.Contains(
            "That is not a valid race.",
            Run(fixture, staff, "set char Novice race bogus"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetChar_Security_CannotExceedTheSpeakersOwn()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        Assert.Contains(
            "Valid security is 0 only.",
            Run(fixture, staff, "set char Novice security 5"),
            StringComparison.Ordinal);

        staff.Security = 6;

        Run(fixture, staff, "set char Novice security 4");

        Assert.Equal(4, victim.Security);
    }

    [Fact]
    public void SetChar_Group_IsOnlyForMobiles()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mortal("Novice");
        Character mobile = fixture.Mobile("guard");

        Assert.Contains(
            "Only on NPCs.",
            Run(fixture, staff, "set char Novice group 3"),
            StringComparison.Ordinal);

        Run(fixture, staff, "set char guard group 3");

        Assert.Equal(3, mobile.Group);
    }

    [Fact]
    public void SetChar_WithAStranger_ReportsTheyAreNotHere()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(
            "They aren't here.",
            Run(fixture, staff, "set char Nobody str 15"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetSkill_All_WritesEverySlot()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        Run(fixture, staff, "set skill Novice all 88");

        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            Assert.Equal(88, victim.GetLearned(skill));
        }
    }

    [Fact]
    public void SetSkill_OneSkill_WritesThatSlotOnly()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        string name = SkillTable.NameOf(0).ToString();

        Run(fixture, staff, $"set skill Novice {name} 45");

        Assert.Equal(45, victim.GetLearned(0));
        Assert.Equal(0, victim.GetLearned(1));
    }

    [Fact]
    public void SetSkill_RefusesAnUnknownNameAndAMobile()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mortal("Novice");
        fixture.Mobile("guard");

        Assert.Contains(
            "No such skill or spell.",
            Run(fixture, staff, "set skill Novice nonsense 45"),
            StringComparison.Ordinal);
        Assert.Contains(
            "Not on NPC's.",
            Run(fixture, staff, "set skill guard all 45"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetSkill_RefusesAValueOutsideZeroToOneHundred()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mortal("Novice");

        Assert.Contains(
            "Value range is 0 to 100.",
            Run(fixture, staff, "set skill Novice all 101"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetObject_WeightCostAndTimer_WriteTheInstance()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        GameObject item = fixture.Sword();

        Run(fixture, staff, "set obj sword weight 50");
        Run(fixture, staff, "set obj sword cost 1200");
        Run(fixture, staff, "set obj sword timer 30");

        Assert.Equal(50, item.Weight);
        Assert.Equal(1200, item.Cost);
        Assert.Equal(30, item.Timer);
    }

    [Fact]
    public void SetObject_ValueZeroClampsToTheWeaponTable()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        GameObject item = fixture.Sword();

        Run(fixture, staff, "set obj sword v0 99");

        Assert.Equal(8, item.Value[0]);
    }

    [Fact]
    public void SetObject_ClanAndGuild_ArePerInstance()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        GameObject item = fixture.Sword();

        Run(fixture, staff, "set obj sword guild warrior");

        Assert.Equal(3, item.Class);
        Assert.Equal(0, item.Prototype.Class);

        Run(fixture, staff, "set obj sword guild none");

        Assert.Equal(0, item.Class);

        Assert.Contains(
            "No such guild exists.",
            Run(fixture, staff, "set obj sword guild bogus"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetObject_FlagFields_PointAtTheFlagCommand()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Sword();

        Assert.Contains(
            "Use the flag command instead.",
            Run(fixture, staff, "set obj sword extra 1"),
            StringComparison.Ordinal);
        Assert.Contains(
            "Use the flag command instead.",
            Run(fixture, staff, "set obj sword wear 1"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetObject_Level_RefusesToDropMoreThanFive()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 108);
        GameObject item = fixture.Sword();

        Assert.Contains(
            "You may not lower an item more than 5 levels!",
            Run(fixture, staff, "set obj sword level 1"),
            StringComparison.Ordinal);

        Run(fixture, staff, "set obj sword level 20");

        Assert.Equal(20, item.Level);
    }

    [Fact]
    public void SetObject_WithAStranger_ReportsNothingLikeThat()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(
            "Nothing like that in heaven or earth.",
            Run(fixture, staff, "set obj nonsense weight 5"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetRoom_Sector_WritesThePrototype()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Run(fixture, staff, "set room 3001 sector 5");

        Assert.Equal(5, fixture.Room.Prototype.SectorType);
    }

    [Fact]
    public void SetRoom_RefusesAnUnknownLocationAndTheFlagWord()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(
            "No such location.",
            Run(fixture, staff, "set room 9999 sector 5"),
            StringComparison.Ordinal);
        Assert.Contains(
            "Use the flag command instead.",
            Run(fixture, staff, "set room 3001 flags 5"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SetRoom_RefusesANonNumericValue()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(
            "Value must be numeric.",
            Run(fixture, staff, "set room 3001 sector north"),
            StringComparison.Ordinal);
    }

    private static string Run(Fixture fixture, Character character, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(character, fixture.World, sink), line);
        return sink.Text;
    }

    private sealed class Fixture
    {
        public Fixture()
        {
            World = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
            Room = World.Rooms[0];
        }

        public MudWorld World { get; }

        public Room Room { get; }

        public Character Immortal(string name, int level) =>
            CommandFixtures.CreatePlayer(World, name, Room, level);

        public Character Mortal(string name) =>
            CommandFixtures.CreatePlayer(World, name, Room, level: 5);

        public Character Mobile(string name) =>
            CommandFixtures.CreateMobile(World, name, "the " + name, Room);

        public GameObject Sword()
        {
            ObjectData prototype = new()
            {
                Vnum = 4001,
                Name = "sword",
                ShortDescription = "a sword",
                Description = "",
                ItemType = ItemTypes.Weapon,
                WearFlags = WearFlags.Take | WearFlags.Wield,
                Weight = 1,
                Level = 15,
            };

            World.AddObjectPrototype(prototype);

            GameObject item = GameObject.FromPrototype(prototype);

            World.AddGameObject(item);
            Room.AddObject(item);

            return item;
        }
    }
}
