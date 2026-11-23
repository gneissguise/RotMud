using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for the <c>olc_mpcode.c</c> port: the entry point, the four rows, and the
/// single appended capture.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MpEditorTests
{
    [Fact]
    public void AProgramVnumOpensTheEditorOnIt()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        MpEditor.Execute(new CommandContext(builder, world, sink, editor: session), "3500");

        Assert.Equal(OlcState.MpCode, session.State);
        Assert.Equal(3500, session.TargetVnum);
        Assert.Equal("", sink.Text);
    }

    [Fact]
    public void AnUnknownVnumIsRefused()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        MpEditor.Execute(new CommandContext(builder, world, sink, editor: session), "3501");

        Assert.Equal(OlcState.None, session.State);
        Assert.Contains("MPEdit: That vnum does not exist.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ABuilderBelowSecuritySevenIsRefused()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        builder.Security = 6;

        MpEditor.Execute(new CommandContext(builder, world, sink, editor: session), "3500");

        Assert.Equal(OlcState.None, session.State);
        Assert.Contains(MpEditor.InsufficientSecurityLine, sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateAddsTheProgramToTheOwningAreaAndOpensIt()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        MpEditor.Execute(new CommandContext(builder, world, sink, editor: session), "create 3505");

        Area area = world.Areas[0];

        Assert.Contains(area.MobProgs, program => program.Vnum == 3505);
        Assert.Equal(OlcState.MpCode, session.State);
        Assert.Equal(3505, session.TargetVnum);
        Assert.Contains("MobProgram Code Created.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateRefusesAVnumNoAreaOwns()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        MpEditor.Execute(new CommandContext(builder, world, sink, editor: session), "create 9000");

        Assert.Contains("MPEdit: That vnum is not in any area.", sink.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(world.Areas[0].MobProgs, program => program.Vnum == 9000);
    }

    [Fact]
    public void CreateRefusesAVnumThatAlreadyExists()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        MpEditor.Execute(new CommandContext(builder, world, sink, editor: session), "create 3500");

        Assert.Contains("MPEdit: Code vnum already exists.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ShowPrintsTheVnumAndTheSource()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        session.Open(OlcState.MpCode, 3500);
        MpEditor.Show(new CommandContext(builder, world, sink, editor: session), session, "");

        Assert.Contains("Vnum:       [3500]", sink.Text, StringComparison.Ordinal);
        Assert.Contains("say hi", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void CodeCapturesTheAppendedTextAndReplacesTheSource()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        session.Open(OlcState.MpCode, 3500);
        CommandContext context = new(builder, world, sink, editor: session);

        Assert.Equal(OlcOutcome.Consumed, ModalInterpreters.Run(session, context, "code"));
        Assert.True(session.IsEditingText);

        // Once a capture is open the router hands every line to the string editor, which is the
        // order read_from_buffer applies, so the modal interpreter never sees these. The
        // terminator is @ rather than ~: string_add smashes the tilde before it tests for one.
        StringEditorCommands.Add(session, context, "mob echo more");
        StringEditorCommands.Add(session, context, "@");

        Assert.False(session.IsEditingText);

        MobProgData program = Assert.Single(world.Areas[0].MobProgs, entry => entry.Vnum == 3500);
        Assert.Contains("say hi", program.Source, StringComparison.Ordinal);
        Assert.Contains("mob echo more", program.Source, StringComparison.Ordinal);
        Assert.True(world.Areas[0].Changed);
    }

    [Fact]
    public void CodeWithAnArgumentOnlyPrintsTheSyntax()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        session.Open(OlcState.MpCode, 3500);

        Assert.False(MpEditor.Code(new CommandContext(builder, world, sink, editor: session), session, "now"));

        Assert.Contains(" Syntax: code", sink.Text, StringComparison.Ordinal);
        Assert.Null(session.Text);
    }

    [Fact]
    public void AnEmptyLineInTheEditorPrintsTheRecord()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        session.Open(OlcState.MpCode, 3500);

        Assert.Equal(OlcOutcome.Consumed, ModalInterpreters.Run(session, new CommandContext(builder, world, sink, editor: session), ""));

        Assert.Contains("Code:", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheEditorAnswersTheFourRowsOfItsTable()
    {
        Assert.Equal(
            ["commands", "create", "code", "show", "?"],
            OlcCommandTable.For(OlcState.MpCode).ToArray().Select(row => row.Name).ToArray());
    }

    [Fact]
    public void AddMprogBindsAProgramAndDelmprogRemovesTheHead()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        MobileData mobile = new()
        {
            Vnum = 3501,
            PlayerName = "guard",
            ShortDescription = "the guard",
            LongDescription = "A guard stands here.",
            Description = "He looks bored.",
        };

        world.AddMobile(world.Areas[0], mobile);

        session.Open(OlcState.Mobile, 3501);
        CommandContext context = new(builder, world, sink, editor: session);

        Assert.Equal(OlcOutcome.Consumed, ModalInterpreters.Run(session, context, "addmprog 3500 speech hello"));

        MobProgBinding binding = Assert.Single(mobile.MobProgs);
        Assert.Equal(MobProgTrigger.Speech, binding.Trigger);
        Assert.Equal(3500, binding.Vnum);
        Assert.Equal("hello", binding.Phrase);
        Assert.True((mobile.MobProgFlags & MobProgTrigger.Speech) != 0);

        Assert.Equal(OlcOutcome.Consumed, ModalInterpreters.Run(session, context, "delmprog 0"));

        Assert.Empty(mobile.MobProgs);
        Assert.Equal(MobProgTrigger.None, mobile.MobProgFlags);
    }

    [Fact]
    public void AddMprogRefusesAProgramNoAreaHolds()
    {
        (MudWorld world, Room room, RecordingSink sink, OlcSession session, Character builder) = Fixtures();

        MobileData mobile = new()
        {
            Vnum = 3501,
            PlayerName = "guard",
            ShortDescription = "the guard",
            LongDescription = "A guard stands here.",
            Description = "He looks bored.",
        };

        world.AddMobile(world.Areas[0], mobile);

        session.Open(OlcState.Mobile, 3501);

        Assert.False(MobileEditor.AddMobProg(
            new CommandContext(builder, world, sink, editor: session),
            session,
            "9999 speech hello"));

        Assert.Empty(mobile.MobProgs);
        Assert.Contains("No such MOBProgram.", sink.Text, StringComparison.Ordinal);
    }

    private static (MudWorld World, Room Room, RecordingSink Sink, OlcSession Session, Character Builder) Fixtures()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        world.Areas[0].MobProgs.Add(new MobProgData { Vnum = 3500, Source = "say hi" });

        Character builder = CommandFixtures.CreatePlayer(world, "builder", room, Levels.Immortal);
        builder.Security = 9;

        return (world, room, new RecordingSink(), new OlcSession(), builder);
    }
}
