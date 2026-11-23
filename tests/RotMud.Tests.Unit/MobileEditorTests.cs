// Ported from RoT 1.4 (ROT1_4Src/src/olc_act.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The OLC mobile editor: <c>medit</c>, its string fields, its flag vectors, its dice pools, and
/// the shop block <c>medit shop</c> reads and writes.
/// </summary>
/// <remarks>
/// The record is the session's target vnum rather than the builder's room, which is the one way
/// <c>medit</c> differs from <c>redit</c>; the fixture therefore opens the editor on a mobile the
/// builder is not standing in.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobileEditorTests
{
    [Fact]
    public void ShowDumpsTheRecord()
    {
        Fixture f = new();

        f.Run("show");

        string text = f.Output;
        Assert.StartsWith("Name:        [guard test]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Vnum:        [ 3003]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Sex:         [neutral]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Race:        [human]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Level:       [ 5]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Align:       [   0]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Dam Type:    [pierce]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Hit dice:    [ 2d8  +  10]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Armor:       [pierce: 10  bash: 20  slash: 30  magic: 40]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Start pos.   [standing]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Wealth:      [  100]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Short descr: a test mobile\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ShowPrintsTheSpecFunOnlyWhenOneIsBound()
    {
        Fixture f = new();

        f.Run("show");
        Assert.DoesNotContain("Spec fun:", f.Output, StringComparison.Ordinal);

        f.Sink.Reset();
        f.Run("spec spec_guard");

        f.Run("show");
        Assert.Contains("Spec fun:    [spec_guard]\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyLineDumpsTheRecord()
    {
        Fixture f = new();

        Assert.Equal(OlcOutcome.Consumed, f.Run(string.Empty));
        Assert.StartsWith("Name:        [guard test]\n\r", f.Output, StringComparison.Ordinal);
        Assert.True(f.Session.IsEditing);
    }

    [Fact]
    public void NameSetsTheKeywords()
    {
        Fixture f = new();

        f.Run("name city guard");

        Assert.Equal("city guard", f.Mobile.PlayerName);
        Assert.Equal("Name set.\n\r", f.Output);
        Assert.True(f.Area.Changed);
    }

    [Fact]
    public void NameWithoutAnArgumentPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("name");

        Assert.Equal("Syntax:  name [string]\n\r", f.Output);
        Assert.Equal("guard test", f.Mobile.PlayerName);
    }

    [Fact]
    public void ShortAndLongSetTheirLines()
    {
        Fixture f = new();

        f.Run("short the city guard");
        f.Run("long a city guard patrols here.");

        Assert.Equal("the city guard", f.Mobile.ShortDescription);
        Assert.Equal("A city guard patrols here.\n\r", f.Mobile.LongDescription);
        Assert.Contains("Short description set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Long description set.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void DescCapturesTextUntilTheTerminator()
    {
        Fixture f = new();

        f.Run("desc");
        Assert.True(f.Session.IsEditingText);

        f.Type("He wears the city colours.");
        f.Type("@");

        // string_append continues from the text already on the record.
        Assert.Equal("A test mobile.\n\rHe wears the city colours.\n\r", f.Mobile.Description);
        Assert.False(f.Session.IsEditingText);
    }

    [Fact]
    public void DescWithAnArgumentPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("desc now");

        Assert.Equal("Syntax:  desc    - line edit\n\r", f.Output);
    }

    [Fact]
    public void LevelAndAlignmentSetTheirNumbers()
    {
        Fixture f = new();

        f.Run("level 22");
        f.Run("alignment -350");

        Assert.Equal(22, f.Mobile.Level);
        Assert.Equal(-350, f.Mobile.Alignment);
        Assert.Contains("Level set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Alignment set.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ABadLevelPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("level high");

        Assert.Equal("Syntax:  level [number]\n\r", f.Output);
        Assert.Equal(5, f.Mobile.Level);
    }

    [Fact]
    public void WealthAndHitRollSetTheirNumbers()
    {
        Fixture f = new();

        f.Run("wealth 2500");
        f.Run("hitroll 7");

        Assert.Equal(2500, f.Mobile.Wealth);
        Assert.Equal(7, f.Mobile.HitRoll);
        Assert.Contains("Wealth set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Hitroll set.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void MaterialSetsTheWord()
    {
        Fixture f = new();

        f.Run("material leather");

        Assert.Equal("leather", f.Mobile.Material);
        Assert.Equal("Material set.\n\r", f.Output);
    }

    [Fact]
    public void SexAcceptsATableWord()
    {
        Fixture f = new();

        f.Run("sex female");

        Assert.Equal(2, f.Mobile.Sex);
        Assert.Equal("Sex set.\n\r", f.Output);
    }

    [Fact]
    public void SexRefusesAWordTheTableDoesNotHave()
    {
        Fixture f = new();

        f.Run("sex plenty");

        Assert.Equal(
            "Syntax: sex [sex]\n\rType '? sex' for a list of flags.\n\r",
            f.Output);
        Assert.Equal(0, f.Mobile.Sex);
    }

    [Fact]
    public void ActTogglesTheBitAndKeepsTheMobileAMobile()
    {
        Fixture f = new();

        f.Run("act aggressive");

        Assert.True((f.Mobile.Act & ActFlags.Aggressive) != 0);
        Assert.True((f.Mobile.Act & ActFlags.IsNpc) != 0);
        Assert.Equal("Act flag toggled.\n\r", f.Output);

        f.Run("act aggressive");
        Assert.True((f.Mobile.Act & ActFlags.Aggressive) == 0);
    }

    [Fact]
    public void AffectTogglesTheBit()
    {
        Fixture f = new();

        f.Run("affect detect_invis");

        Assert.True((f.Mobile.AffectedBy & AffectedBy.DetectInvis) != 0);
        Assert.Equal("Affect flag toggled.\n\r", f.Output);
    }

    [Fact]
    public void TheFourFlagVectorsToggle()
    {
        Fixture f = new();

        f.Run("form edible");
        f.Run("part head");
        f.Run("imm fire");
        f.Run("res cold");
        f.Run("vuln lightning");
        f.Run("off dodge");

        Assert.True((f.Mobile.Form & FormFlags.Edible) != 0);
        Assert.True((f.Mobile.Parts & PartFlags.Head) != 0);
        Assert.True((f.Mobile.Immunity & ImmunityFlags.Fire) != 0);
        Assert.True((f.Mobile.Resistance & ResistanceFlags.Cold) != 0);
        Assert.True((f.Mobile.Vulnerability & VulnerabilityFlags.Lightning) != 0);
        Assert.True((f.Mobile.Offense & OffenseFlags.Dodge) != 0);

        string text = f.Output;
        Assert.Contains("Form toggled.\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Parts toggled.\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Immunity toggled.\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Resistance toggled.\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Vulnerability toggled.\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Offensive behaviour toggled.\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownFlagWordPrintsTheRowSyntaxAndItsHint()
    {
        Fixture f = new();

        f.Run("form nonsense");

        Assert.Equal(
            "Syntax: form [flags]\n\rType '? form' for a list of flags.\n\r",
            f.Output);
    }

    [Fact]
    public void ArmorSetsAllFourSlots()
    {
        Fixture f = new();

        f.Run("armor 11 22 33 44");

        Assert.Equal([11, 22, 33, 44], f.Mobile.ArmorClass);
        Assert.Equal("Ac set.\n\r", f.Output);
    }

    [Fact]
    public void ArmorKeepsTheSlotsItWasNotGiven()
    {
        Fixture f = new();

        f.Run("armor 99");

        Assert.Equal([99, 20, 30, 40], f.Mobile.ArmorClass);
    }

    [Fact]
    public void ArmorWithoutANumberPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("armor");

        Assert.Equal(
            "Syntax:  ac [ac-pierce [ac-bash [ac-slash [ac-exotic]]]]\n\r"
            + "help MOB_AC  gives a list of reasonable ac-values.\n\r",
            f.Output);
    }

    [Fact]
    public void HitDiceParsesTheThreeNumbers()
    {
        Fixture f = new();

        f.Run("hitdice 4d9+12");

        Assert.Equal(new DiceRoll(4, 9, 12), f.Mobile.Hit);
        Assert.Equal("Hitdice set.\n\r", f.Output);
    }

    [Fact]
    public void ManaAndDamageDiceParseToo()
    {
        Fixture f = new();

        f.Run("manadice 3d5+1");
        f.Run("damdice 2d6+2");

        Assert.Equal(new DiceRoll(3, 5, 1), f.Mobile.Mana);
        Assert.Equal(new DiceRoll(2, 6, 2), f.Mobile.Damage);
        Assert.Contains("Manadice set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Damdice set.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ADiceExpressionOutsideTheSourceRulesIsRefused()
    {
        Fixture f = new();

        f.Run("hitdice 0d6+0");

        Assert.Equal("Syntax:  hitdice <number> d <type> + <bonus>\n\r", f.Output);
        Assert.Equal(new DiceRoll(2, 8, 10), f.Mobile.Hit);
    }

    [Fact]
    public void SizeSetsTheColumn()
    {
        Fixture f = new();

        f.Run("size large");

        Assert.Equal(Sizes.Large, f.Mobile.Size);
        Assert.Equal("Size set.\n\r", f.Output);
    }

    [Fact]
    public void RaceSetsTheIndexAndFoldsInTheRaceFlags()
    {
        Fixture f = new();

        f.Run("race dragon");

        RaceEntry entry = Races.At(f.Mobile.Race);
        Assert.Equal("dragon", entry.Name);
        Assert.True((f.Mobile.Immunity & entry.Immunity) == entry.Immunity);
        Assert.True((f.Mobile.Form & entry.Form) == entry.Form);
        Assert.Equal("Race set.\n\r", f.Output);
    }

    [Fact]
    public void RaceQuestionMarkListsTheTable()
    {
        Fixture f = new();

        f.Run("race ?");

        Assert.StartsWith("Available races are:\n\r unique          human           elf", f.Output, StringComparison.Ordinal);
        Assert.Contains("dragon", f.Output, StringComparison.Ordinal);
        Assert.Equal("human", Races.NameOf(f.Mobile.Race));
    }

    [Fact]
    public void PositionSetsStartAndDefault()
    {
        Fixture f = new();

        f.Run("position start sleeping");
        f.Run("position default standing");

        Assert.Equal(Positions.Sleeping, f.Mobile.StartPosition);
        Assert.Equal(Positions.Standing, f.Mobile.DefaultPosition);
        Assert.Contains("Start position set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Default position set.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void PositionRefusesAnUnknownSlot()
    {
        Fixture f = new();

        f.Run("position middle standing");

        Assert.Equal(
            "Syntax:  position [start/default] [position]\n\r"
            + "Type '? position' for a list of positions.\n\r",
            f.Output);
    }

    [Fact]
    public void DamageTypeResolvesAnAttackName()
    {
        Fixture f = new();

        f.Run("damtype slash");

        Assert.Equal("slash", AttackTable.NameOf(f.Mobile.DamageType).ToString());
        Assert.Equal("Damage type set.\n\r", f.Output);
    }

    [Fact]
    public void DamageTypeWithoutAWordPrintsBothSyntaxLines()
    {
        Fixture f = new();

        f.Run("damtype");

        Assert.Equal(
            "Syntax:  damtype [damage message]\n\r"
            + "For a list of message types, type '? weapon'.\n\r",
            f.Output);
    }

    [Fact]
    public void SpecBindsAndClearsTheProcedure()
    {
        Fixture f = new();

        f.Run("spec spec_guard");
        Assert.Equal(SpecFun.Guard, f.Mobile.SpecFun);
        Assert.Equal("Spec set.\n\r", f.Output);

        f.Run("spec none");
        Assert.Equal(SpecFun.None, f.Mobile.SpecFun);
        Assert.EndsWith("Spec removed.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void SpecRefusesAnUnknownProcedure()
    {
        Fixture f = new();

        f.Run("spec spec_nonsense");

        Assert.Equal("MEdit: No such special function.\n\r", f.Output);
        Assert.Equal(SpecFun.None, f.Mobile.SpecFun);
    }

    [Fact]
    public void GroupSetsTheNumber()
    {
        Fixture f = new();

        f.Run("group 12");

        Assert.Equal(12, f.Mobile.Group);
        Assert.Equal("Group set.\n\r", f.Output);
    }

    [Fact]
    public void GroupShowListsThePeersInTheSameGroup()
    {
        Fixture f = new();
        f.World.AddMobile(f.Area, Prototype(3008, "peer one", group: 12));
        f.World.AddMobile(f.Area, Prototype(3009, "peer two", group: 12));
        f.World.AddMobile(f.Area, Prototype(3010, "outsider", group: 4));

        f.Run("group show 12");

        Assert.Contains("[ 3008] peer one\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("[ 3009] peer two\n\r", f.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("outsider", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void GroupShowZeroIsRefusedWithTheSourceLine()
    {
        Fixture f = new();

        f.Run("group show 0");

        Assert.Equal("Are you crazy?\n\r", f.Output);
    }

    [Fact]
    public void GroupShowWithNoPeersSaysSo()
    {
        Fixture f = new();

        f.Run("group show 999");

        Assert.Equal("No mobs in that group.\n\r", f.Output);
    }

    [Fact]
    public void ShopAssignMakesTheMobileAKeeper()
    {
        Fixture f = new();

        f.Run("shop assign");

        ShopData? shop = f.World.GetShop(3003);
        Assert.NotNull(shop);
        Assert.Equal("New shop assigned to mobile.\n\r", f.Output);
        Assert.Contains(shop, f.Area.Shops);
    }

    [Fact]
    public void ShopAssignRefusesASecondShop()
    {
        Fixture f = new();
        f.Run("shop assign");

        f.Run("shop assign");

        Assert.EndsWith("Mob already has a shop assigned to it.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ShopHoursProfitAndTypeWriteTheRecord()
    {
        Fixture f = new();
        f.Run("shop assign");

        f.Run("shop hours 6 20");
        f.Run("shop profit 120 60");
        f.Run("shop type 0 potion");

        ShopData shop = f.World.GetShop(3003)!;
        Assert.Equal(6, shop.OpenHour);
        Assert.Equal(20, shop.CloseHour);
        Assert.Equal(120, shop.ProfitBuy);
        Assert.Equal(60, shop.ProfitSell);
        Assert.Equal(ItemTypes.Potion, shop.BuyTypes[0]);
        Assert.Contains("Shop hours set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Shop profit set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Shop type set.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ShopEditsRefuseWithoutAShop()
    {
        Fixture f = new();

        f.Run("shop hours 6 20");

        Assert.Equal("MEdit:  You must create a shop first (shop assign).\n\r", f.Output);
    }

    [Fact]
    public void ShopTypeRefusesASlotPastTheTradeLimit()
    {
        Fixture f = new();
        f.Run("shop assign");

        f.Run("shop type 5 potion");

        Assert.Contains("MEdit:  May sell 5 items max.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ShopTypeRefusesAnUnknownItemType()
    {
        Fixture f = new();
        f.Run("shop assign");

        f.Run("shop type 0 nonsense");

        Assert.EndsWith("MEdit:  That type of item is not known.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ShopRemoveDropsTheRecord()
    {
        Fixture f = new();
        f.Run("shop assign");

        f.Run("shop remove");

        Assert.Null(f.World.GetShop(3003));
        Assert.Empty(f.Area.Shops);
        Assert.EndsWith("Mobile is no longer a shopkeeper.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ShopWithoutASubcommandPrintsTheWholeBlock()
    {
        Fixture f = new();

        f.Run("shop");

        string text = f.Output;
        Assert.Contains("Syntax:  shop hours [#xopening] [#xclosing]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("         shop profit [#xbuying%] [#xselling%]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("         shop type [#x0-4] [item type]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("         shop assign\n\r", text, StringComparison.Ordinal);
        Assert.Contains("         shop remove\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ShowPrintsTheShopBlockWithItsTradeTypes()
    {
        Fixture f = new();
        f.Run("shop assign");
        f.Run("shop hours 6 20");
        f.Run("shop profit 120 60");
        f.Run("shop type 0 potion");

        f.Run("show");

        string text = f.Output;
        Assert.Contains("Shop data for [ 3003]:\n\r", text, StringComparison.Ordinal);
        Assert.Contains("  Markup for purchaser: 120%\n\r", text, StringComparison.Ordinal);
        Assert.Contains("  Markdown for seller:  60%\n\r", text, StringComparison.Ordinal);
        Assert.Contains("  Hours: 6 to 20.\n\r", text, StringComparison.Ordinal);
        Assert.Contains("  Number Trades Type\n\r", text, StringComparison.Ordinal);
        Assert.Contains("  [   0] potion\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ShowPrintsTheMobProgBlock()
    {
        Fixture f = new();
        f.Mobile.MobProgs.Add(new MobProgBinding
        {
            Trigger = MobProgTrigger.Speech,
            Vnum = 4010,
            Phrase = "help",
        });

        f.Run("show");

        string text = f.Output;
        Assert.Contains("MOBPrograms for [ 3003]:\n\r", text, StringComparison.Ordinal);
        Assert.Contains(" Number Vnum Trigger Phrase\n\r", text, StringComparison.Ordinal);
        Assert.Contains("[    0] 4010  speech help\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateBuildsAnEmptyMobileAndOpensIt()
    {
        Fixture f = new();

        f.Run("create 3020");

        MobileData created = f.World.GetMobilePrototype(3020)!;
        Assert.True((created.Act & ActFlags.IsNpc) != 0);
        Assert.Contains(created, f.Area.Mobiles);
        Assert.Equal("Mobile Created.\n\r", f.Output);
        Assert.Equal(OlcState.Mobile, f.Session.State);
        Assert.Equal(3020, f.Session.TargetVnum);
    }

    [Fact]
    public void CreateRefusesAVnumThatIsTaken()
    {
        Fixture f = new();

        f.Run("create 3003");

        Assert.Equal("MEdit:  Mobile vnum already exists.\n\r", f.Output);
    }

    [Fact]
    public void CreateRefusesAVnumOutsideEveryArea()
    {
        Fixture f = new();

        f.Run("create 9001");

        Assert.Equal("MEdit:  That vnum is not assigned an area.\n\r", f.Output);
    }

    [Fact]
    public void CreateWithoutAVnumPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("create");

        Assert.Equal("Syntax:  medit create [vnum]\n\r", f.Output);
    }

    [Fact]
    public void TheRoomEditorCanInspectAMobile()
    {
        Fixture f = new();
        f.Session.Open(OlcState.Room, 3001);

        Assert.Equal(OlcOutcome.Consumed, f.Run("mshow 3003"));

        Assert.StartsWith("Name:        [guard test]\n\r", f.Output, StringComparison.Ordinal);
        Assert.Equal(OlcState.Room, f.Session.State);
    }

    [Fact]
    public void RoomEditorMshowRefusesAnUnknownVnumAndANonNumber()
    {
        Fixture f = new();
        f.Session.Open(OlcState.Room, 3001);

        f.Run("mshow 3999");
        Assert.Equal("REdit:  That mobile does not exist.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("mshow guard");
        Assert.Equal("REdit: Enter a number.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("mshow");
        Assert.Equal("Syntax:  mshow <vnum>\n\r", f.Output);
    }

    [Fact]
    public void CommandsListsTheMobileRows()
    {
        Fixture f = new();

        f.Run("commands");

        string text = f.Output;
        Assert.Contains("hitdice", text, StringComparison.Ordinal);
        Assert.Contains("manadice", text, StringComparison.Ordinal);
        Assert.Contains("damtype", text, StringComparison.Ordinal);
        Assert.Contains("shop", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AWordWithNoRowFallsThroughToTheGameInterpreter()
    {
        Fixture f = new();

        Assert.Equal(OlcOutcome.FallThrough, f.Run("flee"));
        Assert.True(f.Session.IsEditing);
    }

    private static MobileData Prototype(int vnum, string name, int group) => new()
    {
        Vnum = vnum,
        PlayerName = name,
        ShortDescription = "a test mobile",
        LongDescription = $"{name} stands here.\n\r",
        Description = "A test mobile.\n\r",
        Race = 1,
        Level = 5,
        DamageType = 11,
        StartPosition = Positions.Standing,
        DefaultPosition = Positions.Standing,
        Wealth = 100,
        Hit = new DiceRoll(2, 8, 10),
        Group = group,
    };

    /// <summary>An area with one mobile the builder edits without standing in its room.</summary>
    private sealed class Fixture
    {
        public Fixture()
        {
            Area = new Area(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 3000,
                MaxVnum = 3999,
                Builders = "All",
            })
            {
                Rooms = [CommandFixtures.CreateRoomData(3001, "The Test Room")],
                Mobiles = [Prototype(3003, "guard test", group: 0)],
            };

            Mobile = Area.Mobiles[0];
            Mobile.ArmorClass[0] = 10;
            Mobile.ArmorClass[1] = 20;
            Mobile.ArmorClass[2] = 30;
            Mobile.ArmorClass[3] = 40;

            World = new MudWorld();
            World.AddArea(Area);

            Character = CommandFixtures.CreatePlayer(
                World, "Tester", World.GetRoom(3001)!, Levels.Immortal);
            Character.Security = 9;

            Context = new CommandContext(Character, World, Sink, editor: Session);
        }

        public Area Area { get; }

        public MobileData Mobile { get; }

        public MudWorld World { get; }

        public Character Character { get; }

        public RecordingSink Sink { get; } = new();

        public OlcSession Session { get; } = new();

        public CommandContext Context { get; }

        public string Output => string.Concat(Sink.Writes
            .Where(write => ReferenceEquals(write.Target, Character))
            .Select(write => write.Line ? write.Text + "\n\r" : write.Text));

        public OlcOutcome Run(string line)
        {
            if (!Session.IsEditing)
            {
                Session.Open(OlcState.Mobile, 3003);
            }

            return ModalInterpreters.Run(Session, Context, line);
        }

        /// <summary>Feeds a line to the open string capture.</summary>
        /// <param name="line">Line as typed.</param>
        public void Type(string line) => StringEditorCommands.Add(Session, Context, line);
    }
}
