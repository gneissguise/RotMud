// Ported from RoT 1.4 (ROT1_4Src/src/olc_act.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests;

/// <summary>
/// The OLC object editor: <c>oedit</c>, its string fields, its five value slots, its two flag
/// vectors, its affect list, and its extra descriptions.
/// </summary>
/// <remarks>
/// The record is the session's target vnum, the <c>EDIT_OBJ</c> macro, so the builder editing it is
/// never standing on it.
/// </remarks>
public class ObjectEditorTests
{
    [Fact]
    public void ShowDumpsTheRecord()
    {
        Fixture f = new();

        f.Run("show");

        string text = f.Output;
        Assert.StartsWith("Name:        [sword long]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Vnum:        [ 3004]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Type:        [weapon]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Level:       [   10]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Material:    [steel]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Condition:   [  100]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Weight:      [   50]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Cost:        [  500]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Short desc:  a long sword\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Values:      [0 2 6 3 0]\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyLineDumpsTheRecord()
    {
        Fixture f = new();

        Assert.Equal(OlcOutcome.Consumed, f.Run(string.Empty));
        Assert.StartsWith("Name:        [sword long]\n\r", f.Output, StringComparison.Ordinal);
        Assert.True(f.Session.IsEditing);
    }

    [Fact]
    public void NameSetsTheKeywords()
    {
        Fixture f = new();

        f.Run("name blade long");

        Assert.Equal("blade long", f.Item.Name);
        Assert.Equal("Name set.\n\r", f.Output);
        Assert.True(f.Area.Changed);
    }

    [Fact]
    public void ShortLowerCasesTheFirstLetter()
    {
        Fixture f = new();

        f.Run("short The Blade");

        Assert.Equal("the Blade", f.Item.ShortDescription);
        Assert.Equal("Short description set.\n\r", f.Output);
    }

    [Fact]
    public void LongUpperCasesTheFirstLetter()
    {
        Fixture f = new();

        f.Run("long the blade lies here.");

        Assert.Equal("The blade lies here.", f.Item.Description);
        Assert.Equal("Long description set.\n\r", f.Output);
    }

    [Fact]
    public void AScalarWithoutItsNumberPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("weight");
        f.Run("cost");
        f.Run("level");

        Assert.Equal(
            "Syntax:  weight [number]\n\r"
            + "Syntax:  cost [number]\n\r"
            + "Syntax:  level [number]\n\r",
            f.Output);
    }

    [Fact]
    public void ScalarsSetTheirColumns()
    {
        Fixture f = new();

        f.Run("weight 75");
        f.Run("cost 900");
        f.Run("level 22");
        f.Run("material mithril");
        f.Run("condition 55");

        Assert.Equal(75, f.Item.Weight);
        Assert.Equal(900, f.Item.Cost);
        Assert.Equal(22, f.Item.Level);
        Assert.Equal("mithril", f.Item.Material);
        Assert.Equal(55, f.Item.Condition);
    }

    [Fact]
    public void ConditionRefusesAValuePastOneHundred()
    {
        Fixture f = new();

        f.Run("condition 101");

        Assert.Equal("Syntax:  condition [#xcondition]\n\r", f.Output);
        Assert.Equal(100, f.Item.Condition);
    }

    [Fact]
    public void EachValueSlotSetsItsOwnNumber()
    {
        Fixture f = new();

        f.Run("v0 1");
        f.Run("v1 3");
        f.Run("v2 9");
        f.Run("v3 4");
        f.Run("v4 7");

        Assert.Equal([1, 3, 9, 4, 7], f.Item.Value);
        Assert.Contains("Value 3 set.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ABareValueSlotPrintsTheFiveValues()
    {
        Fixture f = new();

        f.Run("v0");

        Assert.Equal("Values:      [0 2 6 3 0]\n\r", f.Output);
    }

    [Fact]
    public void TypeSetsTheItemTypeAndClearsTheValues()
    {
        Fixture f = new();

        f.Run("type armor");

        Assert.Equal(ItemTypes.Armor, f.Item.ItemType);
        Assert.Equal([0, 0, 0, 0, 0], f.Item.Value);
        Assert.Equal("Type set.\n\r", f.Output);
    }

    [Fact]
    public void AnUnknownTypePrintsTheRowSyntax()
    {
        Fixture f = new();

        f.Run("type nonsense");

        Assert.Equal(
            "Syntax:  type [flag]\n\rType '? type' for a list of flags.\n\r",
            f.Output);
    }

    [Fact]
    public void TheTwoFlagVectorsToggle()
    {
        Fixture f = new();

        f.Run("extra glowing");
        f.Run("wear take");

        Assert.True((f.Item.ExtraFlags & ExtraFlags.Glow) != 0);
        Assert.True((f.Item.WearFlags & WearFlags.Take) != 0);
        Assert.Contains("Extra flag toggled.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Wear flag toggled.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void AddAffectPrependsItsRow()
    {
        Fixture f = new();

        f.Run("addaffect hitroll 5");

        AffectData affect = f.Item.Affects[0];
        Assert.Equal(AffectWhere.Object, affect.Where);
        Assert.Equal(5, affect.Modifier);
        Assert.Equal(10, affect.Level);
        Assert.Equal("Affect added.\n\r", f.Output);
    }

    [Fact]
    public void AddAffectRefusesAnUnknownLocationAndListsTheValidOnes()
    {
        Fixture f = new();

        f.Run("addaffect nonsense 5");

        Assert.StartsWith("Valid affects are:\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("hitroll", f.Output, StringComparison.Ordinal);
        Assert.Empty(f.Item.Affects);
    }

    [Fact]
    public void AddApplyRecordsTheVectorItNames()
    {
        Fixture f = new();

        f.Run("addapply affects hitroll 3 flying");

        AffectData affect = f.Item.Affects[0];
        Assert.Equal(AffectWhere.Affects, affect.Where);
        Assert.Equal((ulong)AffectedBy.Flying, affect.BitVector);
        Assert.Equal("Apply added.\n\r", f.Output);
    }

    [Fact]
    public void AddApplyRefusesAnUnknownTypeAndVector()
    {
        Fixture f = new();

        f.Run("addapply nonsense hitroll 3 flying");
        Assert.StartsWith("Invalid apply type. Valid apply types are:\n\r", f.Output, StringComparison.Ordinal);

        f.Sink.Reset();
        f.Run("addapply affects hitroll 3 nonsense");
        Assert.StartsWith("Invalid bitvector type.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Empty(f.Item.Affects);
    }

    [Fact]
    public void DeleteAffectRemovesTheNumberedRow()
    {
        Fixture f = new();
        f.Run("addaffect hitroll 5");
        f.Run("addaffect damroll 7");

        f.Run("delaffect 0");

        AffectData remaining = Assert.Single(f.Item.Affects);
        Assert.Equal(5, remaining.Modifier);
        Assert.EndsWith("Affect removed.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void DeleteAffectRefusesANegativeOrMissingRow()
    {
        Fixture f = new();

        f.Run("delaffect -1");
        Assert.Equal("Only non-negative affect-numbers allowed.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("delaffect 0");
        Assert.Equal("OEdit:  Non-existant affect.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("addaffect hitroll 5");
        f.Sink.Reset();
        f.Run("delaffect 4");
        Assert.Equal("No such affect.\n\r", f.Output);
        Assert.Single(f.Item.Affects);
    }

    [Fact]
    public void EdAddCapturesAnExtraDescription()
    {
        Fixture f = new();

        f.Run("ed add runes");
        f.Type("Some runes.");
        f.Type("@");

        ExtraDescription entry = f.Item.ExtraDescriptions[0];
        Assert.Equal("runes", entry.Keywords);
        Assert.Equal("Some runes.\n\r", entry.Description);
    }

    [Fact]
    public void EdEditAndFormatAndDeleteWorkOnTheMatch()
    {
        Fixture f = new();
        f.Item.ExtraDescriptions.Add(new ExtraDescription { Keywords = "runes", Description = " a   rune. " });

        f.Run("ed format runes");
        Assert.Equal("A rune.", f.Item.ExtraDescriptions[0].Description.Trim());

        f.Run("ed edit runes");
        f.Type("More.");
        f.Type("@");
        Assert.Contains("More.", f.Item.ExtraDescriptions[0].Description, StringComparison.Ordinal);

        f.Run("ed delete runes");
        Assert.Empty(f.Item.ExtraDescriptions);
        Assert.EndsWith("Extra description deleted.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void EdRefusesAnUnknownKeyword()
    {
        Fixture f = new();

        f.Run("ed format nothing");

        Assert.Equal("OEdit:  Extra description keyword not found.\n\r", f.Output);
    }

    [Fact]
    public void EdWithoutArgumentsPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("ed");

        Assert.Equal(
            "Syntax:  ed add [keyword]\n\r"
            + "         ed delete [keyword]\n\r"
            + "         ed edit [keyword]\n\r"
            + "         ed format [keyword]\n\r",
            f.Output);
    }

    [Fact]
    public void ShowListsTheAffectTable()
    {
        Fixture f = new();
        f.Run("addaffect hitroll 5");

        f.Sink.Reset();
        f.Run("show");

        Assert.Contains("Number Modifier Affects\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("[   0] 5        hitroll\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateBuildsAnEmptyObjectAndOpensIt()
    {
        Fixture f = new();

        f.Run("create 3020");

        ObjectData created = f.World.GetObjectPrototype(3020)!;
        Assert.Equal("new object", created.Name);
        Assert.Equal(100, created.Condition);
        Assert.Contains(created, f.Area.Objects);
        Assert.Equal("Object Created.\n\r", f.Output);
        Assert.Equal(OlcState.Object, f.Session.State);
        Assert.Equal(3020, f.Session.TargetVnum);
    }

    [Fact]
    public void CreateRefusesATakenOrForeignVnum()
    {
        Fixture f = new();

        f.Run("create 3004");
        Assert.Equal("OEdit:  Object vnum already exists.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("create 9001");
        Assert.Equal("OEdit:  That vnum is not assigned an area.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("create");
        Assert.Equal("Syntax:  oedit create [vnum]\n\r", f.Output);
    }

    [Fact]
    public void TheRoomEditorCanInspectAnObject()
    {
        Fixture f = new();
        f.Session.Open(OlcState.Room, 3001);

        Assert.Equal(OlcOutcome.Consumed, f.Run("oshow 3004"));

        Assert.StartsWith("Name:        [sword long]\n\r", f.Output, StringComparison.Ordinal);
        Assert.Equal(OlcState.Room, f.Session.State);
    }

    [Fact]
    public void RoomEditorOshowRefusesAnUnknownVnum()
    {
        Fixture f = new();
        f.Session.Open(OlcState.Room, 3001);

        f.Run("oshow 3999");

        Assert.Equal("REdit:  That object does not exist.\n\r", f.Output);
    }

    [Fact]
    public void CommandsListsTheObjectRows()
    {
        Fixture f = new();

        f.Run("commands");

        Assert.Contains("addaffect", f.Output, StringComparison.Ordinal);
        Assert.Contains("delaffect", f.Output, StringComparison.Ordinal);
        Assert.Contains("v4", f.Output, StringComparison.Ordinal);
        Assert.Contains("condition", f.Output, StringComparison.Ordinal);
    }

    /// <summary>An area holding one weapon the builder edits by vnum.</summary>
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
                Objects = [Sword()],
            };

            Item = Area.Objects[0];
            World = new MudWorld();
            World.AddArea(Area);

            Character = CommandFixtures.CreatePlayer(
                World, "Tester", World.GetRoom(3001)!, Levels.Immortal);
            Character.Security = 9;

            Context = new CommandContext(Character, World, Sink, editor: Session);
        }

        public Area Area { get; }

        public ObjectData Item { get; }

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
                Session.Open(OlcState.Object, 3004);
            }

            return ModalInterpreters.Run(Session, Context, line);
        }

        /// <summary>Feeds a line to the open string capture.</summary>
        /// <param name="line">Line as typed.</param>
        public void Type(string line) => StringEditorCommands.Add(Session, Context, line);

        private static ObjectData Sword() => new()
        {
            Vnum = 3004,
            Name = "sword long",
            ShortDescription = "a long sword",
            Description = "A long sword lies here.\n\r",
            Material = "steel",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Wield,
            Value = [0, 2, 6, 3, 0],
            Level = 10,
            Weight = 50,
            Cost = 500,
            Condition = 100,
        };
    }
}
