using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class QuitCommandTests
{
    [Fact]
    public void Execute_WritesTheFarewellBeforeClosingTheSession()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);
        RecordingSink sink = new();

        QuitCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("Reality is attacking you!", text, StringComparison.Ordinal);
        Assert.Contains("You hit Reality hard!", text, StringComparison.Ordinal);
        Assert.Contains("Reality's truth does UNSPEAKABLE things to you!", text, StringComparison.Ordinal);
        Assert.Same(actor, Assert.Single(sink.ClosedSessions));
    }
}
