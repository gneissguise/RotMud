using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SayCommandTests
{
    private static (MudWorld World, Character Speaker, Character Listener) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        Character speaker = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character listener = CommandFixtures.CreatePlayer(world, "Watcher", room);

        return (world, speaker, listener);
    }

    [Fact]
    public void SayWithoutTextAsksWhat()
    {
        (MudWorld world, Character speaker, _) = Setup();

        Assert.Equal("Say what?\n", CommandFixtures.Run(world, speaker, "say"));
    }

    [Fact]
    public void SayReachesTheSpeakerAndTheRoom()
    {
        (MudWorld world, Character speaker, Character listener) = Setup();

        RecordingSink sink = new();
        CommandContext context = new(speaker, world, sink);
        new Interpreter().Execute(context, "say hello world");

        Assert.Contains(
            "You {rs{Ra{ry '{Rhello world{x'",
            sink.TextFor(speaker),
            StringComparison.Ordinal);

        Assert.Contains(
            "({rs{Ra{ry) Tester '{Rhello world{x'",
            sink.TextFor(listener),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SayWritesTheActorLineWithoutDuplicatingIt()
    {
        (MudWorld world, Character speaker, _) = Setup();

        RecordingSink sink = new();
        CommandContext context = new(speaker, world, sink);
        new Interpreter().Execute(context, "say once");

        // One act call, one write: the line used to arrive as three pieces.
        Assert.Equal(1, sink.Writes.Count(write => ReferenceEquals(write.Target, speaker)));
        Assert.StartsWith("You {rs{Ra{ry '{Ronce{x'", sink.TextFor(speaker), StringComparison.Ordinal);
    }

    [Fact]
    public void SayUsesTheMobileShortDescription()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character guard = CommandFixtures.CreateMobile(world, "guard city", "the city guard", room);
        Character listener = CommandFixtures.CreatePlayer(world, "Watcher", room);

        RecordingSink sink = new();
        CommandContext context = new(guard, world, sink);
        new Interpreter().Execute(context, "say halt");

        Assert.Contains(
            "the city guard '{Rhalt{x'",
            sink.TextFor(listener),
            StringComparison.Ordinal);
    }
}
