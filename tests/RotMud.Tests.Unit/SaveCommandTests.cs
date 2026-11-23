using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SaveCommandTests
{
    private static (MudWorld World, Character Actor, RecordingSink Sink) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);

        return (world, actor, new RecordingSink());
    }

    [Fact]
    public void Execute_QueuesASaveAndConfirmsIt()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        SaveCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Equal([actor], sink.SavedCharacters);
        Assert.Equal("Saving. Remember that ROT has automatic saving.\n", sink.TextFor(actor));
    }

    [Fact]
    public void Execute_ChargesFourRoundsOfLag()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        SaveCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Equal(4 * PulseConstants.PulseViolence, actor.Wait);
    }

    [Fact]
    public void Execute_IgnoresAMobile()
    {
        (MudWorld world, _, RecordingSink sink) = Setup();
        Room room = world.GetRoom(3001)!;
        Character mobile = CommandFixtures.CreateMobile(world, "guard city", "the city guard", room);

        SaveCommand.Execute(new CommandContext(mobile, world, sink), "");

        Assert.Empty(sink.SavedCharacters);
        Assert.Empty(sink.Writes);
    }

    [Fact]
    public void InterpreterDispatchesSaveToTheCommandAndNotToHuh()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        RecordingSink sink = new();

        new Interpreter().Execute(new CommandContext(actor, world, sink), "save");

        Assert.Equal([actor], sink.SavedCharacters);
    }
}
