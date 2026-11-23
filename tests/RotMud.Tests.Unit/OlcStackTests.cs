using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

/// <summary>
/// The OLC modal stack: the editor a descriptor has open, the interpreter that runs it, and
/// the multi-line string editor behind a description.
/// </summary>
/// <remarks>
/// The fixtures stand a builder in an area whose security and builder list accept them, then
/// drive <see cref="ModalInterpreters.Run"/> directly. The routing that puts the stack in
/// front of the game interpreter is <c>DescriptorRouter</c>'s, and the table probes cover it.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class OlcStackTests
{
    [Fact]
    public void NoEditorLeavesTheLineToTheGameInterpreter()
    {
        Fixture f = new();

        Assert.Equal(OlcOutcome.NotEditing, f.Run("look"));
    }

    [Fact]
    public void DonePopsAndNeverReachesTheGameInterpreter()
    {
        Fixture f = new();
        f.Open(OlcState.Room);

        Assert.Equal(OlcOutcome.Consumed, f.Run("done"));
        Assert.False(f.Session.IsEditing);
        Assert.Equal("", f.Sink.TextFor(f.Character));
    }

    [Fact]
    public void AnEditorWordIsConsumed()
    {
        Fixture f = new();
        f.Open(OlcState.Room);

        Assert.Equal(OlcOutcome.Consumed, f.Run("commands"));
        Assert.Contains("commands", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
        Assert.True(f.Session.IsEditing);
    }

    [Fact]
    public void AnUnknownWordFallsThroughAndKeepsTheEditor()
    {
        Fixture f = new();
        f.Open(OlcState.Room);

        Assert.Equal(OlcOutcome.FallThrough, f.Run("flee"));
        Assert.True(f.Session.IsEditing);
        Assert.Equal("", f.Sink.TextFor(f.Character));
    }

    [Fact]
    public void AnEmptyLineInTheObjectEditorPrintsTheRecord()
    {
        Fixture f = new();
        f.World.AddObject(f.World.Areas[0], new ObjectData
        {
            Vnum = 3004,
            Name = "sword long",
            ShortDescription = "a long sword",
            Description = "A long sword lies here.\n\r",
        });
        f.Session.Open(OlcState.Object, 3004);

        Assert.Equal(OlcOutcome.Consumed, f.Run(""));
        Assert.StartsWith("Name:        [sword long]", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
        Assert.True(f.Session.IsEditing);
    }

    [Fact]
    public void AnEmptyLineInTheAreaEditorPrintsTheRecord()
    {
        Fixture f = new();
        f.Open(f.AreaVnum);

        Assert.Equal(OlcOutcome.Consumed, f.Run(""));
        Assert.StartsWith("Name:     [", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
        Assert.True(f.Session.IsEditing);
    }

    [Fact]
    public void AnEmptyLineInTheRoomEditorPrintsTheRecord()
    {
        Fixture f = new();
        f.Open(OlcState.Room);

        Assert.Equal(OlcOutcome.Consumed, f.Run(""));
        Assert.StartsWith("Description:\n\r", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
        Assert.True(f.Session.IsEditing);
    }

    [Fact]
    public void VersionPrintsTheSourceBanner()
    {
        Fixture f = new();
        f.Open(f.AreaVnum);

        Assert.Equal(OlcOutcome.Consumed, f.Run("version"));

        string text = f.Sink.TextFor(f.Character);
        Assert.StartsWith("ILAB Online Creation", text, StringComparison.Ordinal);
        Assert.Contains("Jason(jdinkel@mines.colorado.edu)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpWithNoWordListsTheTables()
    {
        Fixture f = new();
        f.Open(OlcState.Room);

        Assert.Equal(OlcOutcome.Consumed, f.Run("?"));

        string text = f.Sink.TextFor(f.Character);
        Assert.Contains("Syntax:  ? [command]", text, StringComparison.Ordinal);
        Assert.Contains("-Area attributes.", text, StringComparison.Ordinal);
        Assert.Contains("-MobProgram flags.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpOnAFlagTableListsItsSettableNames()
    {
        Fixture f = new();
        f.Open(OlcState.Room);

        Assert.Equal(OlcOutcome.Consumed, f.Run("? room"));

        Assert.Contains("dark", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
    }

    [Fact]
    public void HelpOnTheSpecTableStripsTheFunctionPrefix()
    {
        Fixture f = new();
        f.Open(OlcState.Mobile);

        Assert.Equal(OlcOutcome.Consumed, f.Run("? spec"));

        Assert.Contains("breath_any", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
    }

    [Fact]
    public void ACaptureLineReachesNoInterpreter()
    {
        Fixture f = new();
        string stored = "";

        StringEditorCommands.Edit(f.Session, f.Context, text => stored = text);
        Assert.True(f.Session.IsEditingText);

        StringEditorCommands.Add(f.Session, f.Context, "A low room.");
        StringEditorCommands.Add(f.Session, f.Context, "It smells of dust.");

        Assert.Equal("A low room.\n\rIt smells of dust.\n\r", stored);
        Assert.DoesNotContain("Huh?", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
        Assert.Contains("Entering EDIT Mode", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
    }

    [Fact]
    public void EnteringAStringEditClearsTheField()
    {
        Fixture f = new();
        string stored = "old text";

        StringEditorCommands.Edit(f.Session, f.Context, text => stored = text);

        Assert.Equal("", stored);
    }

    [Fact]
    public void OnlyTheAtSignEndsACapture()
    {
        Fixture f = new();
        string stored = "";
        StringEditorCommands.Edit(f.Session, f.Context, text => stored = text);
        StringEditorCommands.Add(f.Session, f.Context, "text");

        // The source smashes tildes before it tests for one, so the tilde terminator it
        // advertises can never fire. The port keeps that and the banner that advertises it.
        StringEditorCommands.Add(f.Session, f.Context, "~");
        Assert.True(f.Session.IsEditingText);
        Assert.Equal("text\n\r-\n\r", stored);

        StringEditorCommands.Add(f.Session, f.Context, "@");
        Assert.False(f.Session.IsEditingText);
    }

    [Fact]
    public void ATildeInsideALineIsSmashed()
    {
        Fixture f = new();
        string stored = "";
        StringEditorCommands.Edit(f.Session, f.Context, text => stored = text);

        StringEditorCommands.Add(f.Session, f.Context, "a ~ b");

        Assert.Equal("a - b\n\r", stored);
    }

    [Fact]
    public void DotClearEmptiesTheString()
    {
        Fixture f = new();
        string stored = "";
        StringEditorCommands.Edit(f.Session, f.Context, text => stored = text);
        StringEditorCommands.Add(f.Session, f.Context, "text");

        StringEditorCommands.Add(f.Session, f.Context, ".c");

        Assert.Equal("", stored);
        Assert.Contains("String cleared.", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
    }

    [Fact]
    public void DotShowPrintsTheTextSoFar()
    {
        Fixture f = new();
        StringEditorCommands.Edit(f.Session, f.Context, _ => { });
        StringEditorCommands.Add(f.Session, f.Context, "hello");

        StringEditorCommands.Add(f.Session, f.Context, ".s");

        Assert.Contains("String so far:", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
        Assert.Contains("hello", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
    }

    [Fact]
    public void DotReplaceSubstitutesTheFirstMatch()
    {
        Fixture f = new();
        string stored = "";
        StringEditorCommands.Edit(f.Session, f.Context, text => stored = text);
        StringEditorCommands.Add(f.Session, f.Context, "the red door");

        StringEditorCommands.Add(f.Session, f.Context, ".r \"red\" \"blue\"");

        Assert.Equal("the blue door\n\r", stored);
    }

    [Fact]
    public void DotReplaceWithoutAnArgumentPrintsTheUsageLine()
    {
        Fixture f = new();
        StringEditorCommands.Edit(f.Session, f.Context, _ => { });

        StringEditorCommands.Add(f.Session, f.Context, ".r");

        Assert.Contains(
            "usage:  .r \"old string\" \"new string\"",
            f.Sink.TextFor(f.Character),
            StringComparison.Ordinal);
    }

    [Fact]
    public void DotFormatWrapsAndCapitalises()
    {
        Fixture f = new();
        string stored = "";
        StringEditorCommands.Edit(f.Session, f.Context, text => stored = text);
        StringEditorCommands.Add(f.Session, f.Context, "a short sentence.");
        StringEditorCommands.Add(f.Session, f.Context, "another one.");

        StringEditorCommands.Add(f.Session, f.Context, ".f");

        // The source pads two spaces after a full stop and never trims the tail, so the
        // text ends with the spaces its own punctuation wrote.
        Assert.Equal("A short sentence.  Another one.  \n\r", stored);
    }

    [Fact]
    public void AnUnknownDotCommandIsRefused()
    {
        Fixture f = new();
        StringEditorCommands.Edit(f.Session, f.Context, _ => { });

        StringEditorCommands.Add(f.Session, f.Context, ".z");

        Assert.Contains("SEdit:  Invalid dot command.", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
    }

    [Fact]
    public void TooLongALineEndsTheCapture()
    {
        Fixture f = new();
        StringEditorCommands.Edit(f.Session, f.Context, _ => { });

        StringEditorCommands.Add(f.Session, f.Context, new string('x', OlcText.MaxStringLength));

        Assert.False(f.Session.IsEditingText);
        Assert.Contains(
            "String too long, last line skipped.",
            f.Sink.TextFor(f.Character),
            StringComparison.Ordinal);
    }

    [Fact]
    public void AppendKeepsTheExistingText()
    {
        Fixture f = new();
        string stored = "existing";

        StringEditorCommands.Append(f.Session, f.Context, "existing", text => stored = text);
        StringEditorCommands.Add(f.Session, f.Context, "more");

        Assert.Equal("existingmore\n\r", stored);
    }

    [Fact]
    public void ACharacterWhoMayNotBuildIsEjected()
    {
        Fixture f = new(security: 1);
        f.Open(OlcState.Room);

        Assert.Equal(OlcOutcome.Consumed, f.Run("commands"));
        Assert.False(f.Session.IsEditing);
        Assert.Contains("Insufficient security", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
    }

    [Fact]
    public void TheBuilderListIsASubstringTest()
    {
        Fixture f = new(security: 1, builders: "Tester the Great");

        f.Command("redit");

        Assert.Equal(OlcState.Room, f.Session.State);
    }

    [Fact]
    public void TheLiteralAllOpensTheAreaToAnyBuilder()
    {
        Fixture f = new(security: 1, builders: "All");

        f.Command("redit");

        Assert.Equal(OlcState.Room, f.Session.State);
    }

    [Fact]
    public void EditRoomOpensTheEditorOnTheCurrentRoom()
    {
        Fixture f = new();

        f.Command("edit room");

        Assert.Equal(OlcState.Room, f.Session.State);
        Assert.Equal(3001, f.Session.TargetVnum);
    }

    [Fact]
    public void EditWithNoArgumentOpensNoEditor()
    {
        Fixture f = new();

        f.Command("edit");

        Assert.False(f.Session.IsEditing);
    }

    [Fact]
    public void EditObjectWithoutAVnumRefuses()
    {
        Fixture f = new();

        f.Command("edit object");

        Assert.Contains(
            "OEdit:  There is no default object to edit.",
            f.Sink.TextFor(f.Character),
            StringComparison.Ordinal);
    }

    [Fact]
    public void EditMpcodeOpensTheProgramEditor()
    {
        Fixture f = new();

        f.World.Areas[0].MobProgs.Add(new MobProgData { Vnum = 3500, Source = "say hi" });

        f.Command("edit mpcode 3500");

        Assert.Equal(OlcState.MpCode, f.Session.State);
        Assert.Equal(3500, f.Session.TargetVnum);
    }

    [Fact]
    public void EditWithoutASessionRefusesInsteadOfFaulting()
    {
        Fixture f = new();
        CommandContext bare = new(f.Character, f.World, f.Sink);

        new Interpreter().Execute(bare, "edit room");

        Assert.Contains("There is no editor to open here.", f.Sink.TextFor(f.Character), StringComparison.Ordinal);
    }

    [Fact]
    public void TheEditorSlotSurvivesTheContextRebuild()
    {
        Fixture f = new();

        Assert.Same(f.Session, f.Context.For(f.Character).Editor);
    }

    [Fact]
    public void AFreshConnectionStartsWithNoEditor()
    {
        // The editor slot hangs off the descriptor, which is why a dropped session leaves no
        // modal state for the next login to inherit.
        using DescriptorData session = new(1, new ConnectionChannel(), new OutboundBuffer(), "test");

        Assert.False(session.Olc.IsEditing);
        Assert.False(session.Olc.IsEditingText);
    }

    private sealed class Fixture
    {
        public Fixture(int security = 9, string builders = "None")
        {
            Area area = new(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 3000,
                MaxVnum = 3999,
                Builders = builders,
            })
            {
                Rooms = [CommandFixtures.CreateRoomData(3001, "The Test Room")],
            };

            World = new MudWorld();
            World.AddArea(area);

            Character = CommandFixtures.CreatePlayer(
                World, "Tester", World.GetRoom(3001)!, Levels.Immortal);
            Character.Security = security;

            Context = new CommandContext(Character, World, Sink, editor: Session);
        }

        public MudWorld World { get; }

        public Character Character { get; }

        public RecordingSink Sink { get; } = new();

        public OlcSession Session { get; } = new();

        public CommandContext Context { get; }

        public int AreaVnum => World.Areas[0].Vnum;

        public void Open(OlcState state) => Session.Open(state, 3001);

        public void Open(int areaVnum) => Session.Open(OlcState.Area, areaVnum);

        public OlcOutcome Run(string line) => ModalInterpreters.Run(Session, Context, line);

        public void Command(string line) => new Interpreter().Execute(Context, line);
    }
}
