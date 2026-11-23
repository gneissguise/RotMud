using RotMud.Commands.Interp;
using RotMud.Commands.MobCmds;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for the mob-only command interpreter, the <c>do_mob</c> and
/// <c>mob_interpret</c> ports.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobCommandTests
{
    [Fact]
    public void TheStatementTableIsTheSourcesTwentyNineRows()
    {
        string[] expected =
        [
            "asound", "gecho", "zecho", "kill", "assist", "junk", "echo", "echoaround",
            "echoat", "mload", "oload", "purge", "goto", "at", "transfer", "gtransfer",
            "otransfer", "force", "gforce", "vforce", "cast", "damage", "remember",
            "forget", "delay", "cancel", "call", "flee", "remove",
        ];

        Assert.Equal(expected, MobInterpreter.Names.ToArray());
    }

    [Fact]
    public void APlayerBelowTheTopOfTheLadderIsRefusedSilently()
    {
        (MudWorld world, Room room, RecordingSink sink) = Fixtures();

        Character player = CommandFixtures.CreatePlayer(world, "tester", room);

        MobInterpreter.Execute(new CommandContext(player, world, sink), "echo hi");

        Assert.Equal("", sink.Text);
    }

    [Fact]
    public void AMobileRunsTheStatementAndTheRoomHearsIt()
    {
        (MudWorld world, Room room, RecordingSink sink) = Fixtures();

        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink), "echo hi");

        Assert.Contains("hi", sink.TextFor(player), StringComparison.Ordinal);
        Assert.Equal("", sink.TextFor(mobile));
    }

    [Fact]
    public void AStatementWordMatchesOnItsFirstCharacterThenItsPrefix()
    {
        (MudWorld world, Room room, RecordingSink sink) = Fixtures();

        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        CommandContext context = new(mobile, world, sink);

        MobInterpreter.Execute(context, "ec first");
        MobInterpreter.Execute(context, "ek second");

        Assert.Equal("first\n\r", sink.TextFor(player));
    }

    [Fact]
    public void AnUnknownStatementDoesNothing()
    {
        (MudWorld world, Room room, RecordingSink sink) = Fixtures();

        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink), "nosuchstatement hi");

        Assert.Equal("", sink.Text);
    }

    [Fact]
    public void TheMobRowIsATierTwoRow() =>
        Assert.True(CommandTable.TryResolve("mob", Levels.MaxLevel, 0, Levels.MaxLevel, out CommandDef row)
            && row.Tier == 2);

    private static (MudWorld World, Room Room, RecordingSink Sink) Fixtures()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        return (world, room, new RecordingSink());
    }
}
