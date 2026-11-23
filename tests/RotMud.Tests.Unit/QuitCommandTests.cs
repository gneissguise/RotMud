using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class QuitCommandTests
{
    private static (MudWorld World, Character Character, RecordingSink Sink) Setup(int position = Positions.Standing)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character character = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);
        character.Position = position;
        RecordingSink sink = new();

        return (world, character, sink);
    }

    [Fact]
    public void QuitSaysFarewellAndClosesTheSession()
    {
        (MudWorld world, Character character, RecordingSink sink) = Setup();

        new Interpreter().Execute(new CommandContext(character, world, sink), "quit");

        Assert.Contains("Reality is attacking you!", sink.TextFor(character), StringComparison.Ordinal);
        Assert.Contains("You hit Reality hard!", sink.TextFor(character), StringComparison.Ordinal);
        Assert.Contains("UNSPEAKABLE things to you!", sink.TextFor(character), StringComparison.Ordinal);
        Assert.Equal([character], sink.ClosedSessions);
    }

    [Fact]
    public void QuitAnnouncesTheDepartureToTheRoom()
    {
        (MudWorld world, Character character, RecordingSink sink) = Setup();
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", character.InRoom!);

        new Interpreter().Execute(new CommandContext(character, world, sink), "quit");

        Assert.Contains("Tester has left the game.", sink.TextFor(watcher), StringComparison.Ordinal);
        Assert.DoesNotContain("has left the game", sink.TextFor(character), StringComparison.Ordinal);
    }

    [Fact]
    public void FightingCharacterCannotQuit()
    {
        (MudWorld world, Character character, RecordingSink sink) = Setup(Positions.Fighting);

        new Interpreter().Execute(new CommandContext(character, world, sink), "quit");

        Assert.Contains("No way! You are fighting.", sink.TextFor(character), StringComparison.Ordinal);
        Assert.Empty(sink.ClosedSessions);
    }

    [Theory]
    [InlineData(Positions.Dead)]
    [InlineData(Positions.Mortal)]
    [InlineData(Positions.Incap)]
    public void DyingCharacterCannotQuit(int position)
    {
        (MudWorld world, Character character, RecordingSink sink) = Setup(position);

        new Interpreter().Execute(new CommandContext(character, world, sink), "quit");

        Assert.Contains("You're not DEAD yet.", sink.TextFor(character), StringComparison.Ordinal);
        Assert.Empty(sink.ClosedSessions);
    }

    [Fact]
    public void MobileQuitIsSilent()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character mobile = CommandFixtures.CreateMobile(world, "guard city", "the city guard", world.GetRoom(3001)!);
        RecordingSink sink = new();

        new Interpreter().Execute(new CommandContext(mobile, world, sink), "quit");

        Assert.Empty(sink.Writes);
        Assert.Empty(sink.ClosedSessions);
    }

    [Fact]
    public void QuitIsPositionGatedByTheTableOnlyAtDead()
    {
        // The table row is POS_DEAD, so every living position reaches do_quit and
        // the refusals come from the handler itself.
        (MudWorld world, Character character, RecordingSink sink) = Setup(Positions.Sleeping);

        new Interpreter().Execute(new CommandContext(character, world, sink), "quit");

        Assert.Equal([character], sink.ClosedSessions);
    }
}
