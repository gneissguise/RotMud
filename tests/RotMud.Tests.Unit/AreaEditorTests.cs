// Ported from RoT 1.4 (ROT1_4Src/src/olc_act.c and ROT1_4Src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The OLC area editor, the two OLC listings (<c>alist</c> and <c>resets</c>), and the room
/// editor's <c>oshow</c> neighbour <c>mshow</c> already covers.
/// </summary>
/// <remarks>
/// <c>asave</c> is not covered here because the row is still unbound: writing a file is the area
/// writer's milestone, and the writer is what makes a save testable.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AreaEditorTests
{
    [Fact]
    public void ShowDumpsTheHeader()
    {
        Fixture f = new();

        f.Run("show");

        string text = f.Output;
        Assert.StartsWith("Name:     [    0] Test\n\r", text, StringComparison.Ordinal);
        Assert.Contains("File:     test.are\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Vnums:    [3000-3999]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Age:      [15]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Security: [9]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Builders: [None]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Flags:    [none]\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyLineDumpsTheHeader()
    {
        Fixture f = new();

        Assert.Equal(OlcOutcome.Consumed, f.Run(string.Empty));
        Assert.StartsWith("Name:     [    0] Test\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void NameAndCreditsSetTheirStrings()
    {
        Fixture f = new();

        f.Run("name The Northern Reaches");
        f.Run("credits Russ Walsh");

        Assert.Equal("The Northern Reaches", f.Area.Name);
        Assert.Equal("Russ Walsh", f.Area.Header.Credits);
        Assert.Contains("Name set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Credits set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.True(f.Area.Changed);
    }

    [Fact]
    public void FileAppendsTheExtensionAndLowerCasesTheName()
    {
        Fixture f = new();

        f.Run("filename Midgaard");

        Assert.Equal("midgaard.are", f.Area.Header.FileName);
        Assert.Equal("Filename set.\n\r", f.Output);
    }

    [Fact]
    public void FileRefusesALongOrNonAlphanumericName()
    {
        Fixture f = new();

        f.Run("filename toolongname");
        Assert.Equal("No more than eight characters allowed.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("filename mid-gard");
        Assert.Equal("Only letters and numbers are valid.\n\r", f.Output);
        Assert.Equal("test.are", f.Area.Header.FileName);
    }

    [Fact]
    public void AgeSetsTheResetAge()
    {
        Fixture f = new();

        f.Run("age 10");

        Assert.Equal(10, f.Area.Age);
        Assert.Equal("Age set.\n\r", f.Output);
    }

    [Fact]
    public void SecurityBelowTheBuildersOwnLevelIsAccepted()
    {
        Fixture f = new();

        f.Run("security 5");

        Assert.Equal(5, f.Area.Header.Security);
        Assert.Equal("Security set.\n\r", f.Output);
    }

    [Fact]
    public void SecurityAboveTheBuildersOwnLevelIsRefused()
    {
        Fixture f = new();
        f.Area.Header.Security = 2;
        f.Character.Security = 3;

        f.Run("security 5");

        Assert.Equal("Security is 0-3.\n\r", f.Output);
        Assert.Equal(2, f.Area.Header.Security);

        f.Sink.Reset();
        f.Run("security 3");
        Assert.Equal(3, f.Area.Header.Security);
        Assert.Equal("Security set.\n\r", f.Output);
    }

    [Fact]
    public void BuilderAddsAndRemovesOneName()
    {
        Fixture f = new();

        f.Run("builder tester");
        Assert.Equal("Tester", f.Area.Header.Builders);
        Assert.StartsWith("Builder added.\n\r", f.Output, StringComparison.Ordinal);

        f.Sink.Reset();
        f.Run("builder tester");
        Assert.Equal("None", f.Area.Header.Builders);
        Assert.Equal("Builder removed.\n\r", f.Output);
    }

    [Fact]
    public void BuilderWithoutANamePrintsBothSyntaxLines()
    {
        Fixture f = new();

        f.Run("builder");

        Assert.Equal(
            "Syntax:  builder [$name]  -toggles builder\n\r"
            + "Syntax:  builder All      -allows everyone\n\r",
            f.Output);
    }

    [Fact]
    public void VnumSetsBothBounds()
    {
        Fixture f = new();

        f.Run("vnum 3000 3999");

        Assert.Equal(3000, f.Area.MinVnum);
        Assert.Equal(3999, f.Area.MaxVnum);
        Assert.Contains("Lower vnum set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Upper vnum set.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void VnumRefusesAGapOrAReversedPair()
    {
        Fixture f = new();

        f.Run("vnum 3999 3000");
        Assert.Equal("AEdit:  Upper must be larger then lower.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("vnum 3000 4500");
        Assert.Equal("AEdit:  Range must include only this area.\n\r", f.Output);
    }

    [Fact]
    public void LowerAndUpperVnumRefuseTheWrongSide()
    {
        Fixture f = new();

        f.Run("lvnum 4100");
        Assert.Equal("AEdit:  Value must be less than the max_vnum.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("uvnum 2900");
        Assert.Equal("AEdit:  Value must be greater than the min_vnum.\n\r", f.Output);

        f.Sink.Reset();
        f.Run("lvnum 3010");
        Assert.Equal(3010, f.Area.MinVnum);
        Assert.Equal("Lower vnum set.\n\r", f.Output);
    }

    [Fact]
    public void CreateAddsAnAreaAndOpensIt()
    {
        Fixture f = new();

        Assert.Equal(OlcOutcome.Consumed, f.Run("create"));

        Assert.Equal(3, f.World.Areas.Count);
        Area created = f.World.Areas[^1];
        Assert.True(created.Added);
        Assert.Equal("Area Created.\n\r", f.Output);
        Assert.Equal(OlcState.Area, f.Session.State);
        Assert.Equal(created.Vnum, f.Session.TargetVnum);
    }

    [Fact]
    public void ResetRepopulatesTheArea()
    {
        Fixture f = new();
        f.Room.Prototype.Resets.Add(new ResetData('O', 3004, 0, 3001, 0));

        // reset_room leaves an area alone while a player stands in it, so the builder watches
        // from the next area.
        f.Character.MoveToRoom(f.World.GetRoom(4001)!);

        f.Run("reset");

        Assert.Equal("Area reset.\n\r", f.Output);

        bool spawned = false;

        for (GameObject? item = f.World.GetRoom(3001)!.Contents; item is not null; item = item.NextContent)
        {
            spawned |= item.Prototype.Vnum == 3004;
        }

        Assert.True(spawned);
    }

    [Fact]
    public void CommandsListsTheAreaRows()
    {
        Fixture f = new();

        f.Run("commands");

        Assert.Contains("filename", f.Output, StringComparison.Ordinal);
        Assert.Contains("security", f.Output, StringComparison.Ordinal);
        Assert.Contains("credits", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void AListPrintsTheAreaTable()
    {
        Fixture f = new();

        f.Character.Security = 9;
        new Interpreter().Execute(f.Context, "alist");

        string text = f.Output;
        Assert.Contains("[Num] [Area Name", text, StringComparison.Ordinal);
        Assert.Contains("[  0]", text, StringComparison.Ordinal);
        Assert.Contains("Test", text, StringComparison.Ordinal);
        Assert.Contains("test.are", text, StringComparison.Ordinal);
        Assert.Contains("[9]", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ResetsWithNoResetSaysSo()
    {
        Fixture f = new();

        f.Command("resets");

        Assert.Equal("No resets in this room.\n\r", f.Output);
    }

    [Fact]
    public void ResetsListsTheRoomTable()
    {
        Fixture f = new();
        f.Room.Prototype.Resets.Add(new ResetData('M', 3003, 2, 3001, 1));

        f.Command("resets");

        string text = f.Output;
        Assert.Contains("Resets: M = mobile, R = room, O = object, P = pet, S = shopkeeper\n\r", text, StringComparison.Ordinal);
        Assert.Contains("[ 1] M[ 3003] a test mobile in room             R[ 3001]  2- 1 The Test Room  \n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ResetsDeleteRemovesTheNumberedRow()
    {
        Fixture f = new();
        f.Room.Prototype.Resets.Add(new ResetData('O', 3004, 0, 3001, 0));

        f.Command("resets 1 delete");

        Assert.Empty(f.Room.Prototype.Resets);
        Assert.Equal("Reset deleted.\n\r", f.Output);
        Assert.True(f.Area.Changed);
    }

    [Fact]
    public void ResetsDeleteRefusesAMissingRow()
    {
        Fixture f = new();
        f.Room.Prototype.Resets.Add(new ResetData('O', 3004, 0, 3001, 0));

        f.Command("resets 5 delete");

        Assert.Equal("Reset not found.\n\r", f.Output);
        Assert.Single(f.Room.Prototype.Resets);
    }

    [Fact]
    public void ResetsAddsAMobileReset()
    {
        Fixture f = new();

        f.Command("resets 1 mob 3003 3 2");

        ResetData reset = Assert.Single(f.Room.Prototype.Resets);
        Assert.Equal('M', reset.Command);
        Assert.Equal(3003, reset.Arg1);
        Assert.Equal(3, reset.Arg2);
        Assert.Equal(3001, reset.Arg3);
        Assert.Equal(2, reset.Arg4);
        Assert.Equal("Reset added.\n\r", f.Output);
    }

    [Fact]
    public void ResetsAddsAnObjectIntoTheRoom()
    {
        Fixture f = new();

        f.Command("resets 1 obj 3004 room");

        ResetData reset = Assert.Single(f.Room.Prototype.Resets);
        Assert.Equal('O', reset.Command);
        Assert.Equal(3004, reset.Arg1);
        Assert.Equal(3001, reset.Arg3);
    }

    [Fact]
    public void ResetsAddsAnObjectIntoAContainer()
    {
        Fixture f = new();

        f.Command("resets 1 obj 3004 inside 3005 2 3");

        ResetData reset = Assert.Single(f.Room.Prototype.Resets);
        Assert.Equal('P', reset.Command);
        Assert.Equal(3004, reset.Arg1);
        Assert.Equal(2, reset.Arg2);
        Assert.Equal(3005, reset.Arg3);
        Assert.Equal(3, reset.Arg4);
    }

    [Fact]
    public void ResetsRefusesANonContainer()
    {
        Fixture f = new();

        f.Command("resets 1 obj 3004 inside 3004");

        Assert.Equal("The second object is not a container.\n\r", f.Output);
        Assert.Empty(f.Room.Prototype.Resets);
    }

    [Fact]
    public void ResetsAddsAGiveOrEquipReset()
    {
        Fixture f = new();

        f.Command("resets 1 obj 3004 lfinger");

        ResetData reset = Assert.Single(f.Room.Prototype.Resets);
        Assert.Equal('E', reset.Command);
        Assert.NotEqual(0, reset.Arg3);

        f.Room.Prototype.Resets.Clear();
        f.Sink.Reset();
        f.Command("resets 1 obj 3004 none");

        ResetData given = Assert.Single(f.Room.Prototype.Resets);
        Assert.Equal('G', given.Command);
    }

    [Fact]
    public void ResetsAddsARandomExitReset()
    {
        Fixture f = new();

        f.Command("resets 1 random 4");

        ResetData reset = Assert.Single(f.Room.Prototype.Resets);
        Assert.Equal('R', reset.Command);
        Assert.Equal(4, reset.Arg2);

        f.Room.Prototype.Resets.Clear();
        f.Sink.Reset();
        f.Command("resets 1 random 9");
        Assert.Equal("Invalid argument.\n\r", f.Output);
    }

    [Fact]
    public void ResetsWithoutAKnownVerbPrintsTheSyntaxBlock()
    {
        Fixture f = new();

        f.Command("resets 1 nonsense 3004");

        Assert.Contains("Syntax: RESET <number> OBJ <vnum> <wear_loc>\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("        RESET <number> DELETE\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ResetsRefusesABuilderWithoutSecurity()
    {
        Fixture f = new();
        f.Character.Security = 0;

        f.Command("resets");

        Assert.Equal("Resets: Invalid security for editing this area.\n\r", f.Output);
    }

    /// <summary>An area with one room, one mobile, and two objects: a weapon and a container.</summary>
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
                Builders = "None",
            })
            {
                Rooms = [CommandFixtures.CreateRoomData(3001, "The Test Room")],
                Mobiles = [Mobile()],
                Objects = [Sword(), Box()],
            };

            World = new MudWorld();
            World.AddArea(Area);
            World.AddArea(new Area(new AreaHeader
            {
                FileName = "other.are",
                Name = "Other",
                MinVnum = 4000,
                MaxVnum = 4999,
                Builders = "None",
            })
            {
                Rooms = [CommandFixtures.CreateRoomData(4001, "The Other Room")],
            });

            Character = CommandFixtures.CreatePlayer(
                World, "Tester", World.GetRoom(3001)!, Levels.Immortal);
            Character.Security = 9;

            Context = new CommandContext(Character, World, Sink, editor: Session);
        }

        public Area Area { get; }

        public MudWorld World { get; }

        public Character Character { get; }

        public RecordingSink Sink { get; } = new();

        public OlcSession Session { get; } = new();

        public CommandContext Context { get; }

        public Room Room => Character.InRoom!;

        public string Output => string.Concat(Sink.Writes
            .Where(write => ReferenceEquals(write.Target, Character))
            .Select(write => write.Line ? write.Text + "\n\r" : write.Text));

        public OlcOutcome Run(string line)
        {
            if (!Session.IsEditing)
            {
                Session.Open(OlcState.Area, Area.Vnum);
            }

            return ModalInterpreters.Run(Session, Context, line);
        }

        /// <summary>Feeds a line to the game interpreter rather than the editor.</summary>
        /// <param name="line">Command line.</param>
        public void Command(string line) => new Interpreter().Execute(Context, line);

        private static MobileData Mobile() => new()
        {
            Vnum = 3003,
            PlayerName = "guard test",
            ShortDescription = "a test mobile",
            LongDescription = "A test mobile stands here.\n\r",
            Description = "It looks like a test.\n\r",
        };

        private static ObjectData Sword() => new()
        {
            Vnum = 3004,
            Name = "sword long",
            ShortDescription = "a long sword",
            Description = "A long sword lies here.\n\r",
            ItemType = ItemTypes.Weapon,
        };

        private static ObjectData Box() => new()
        {
            Vnum = 3005,
            Name = "box wooden",
            ShortDescription = "a wooden box",
            Description = "A plain wooden box.\n\r",
            ItemType = ItemTypes.Container,
        };
    }
}
