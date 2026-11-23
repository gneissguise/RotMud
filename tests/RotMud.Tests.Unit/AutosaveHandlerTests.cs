using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Loop;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AutosaveHandlerTests
{
    private static (MudWorld World, CharacterSaver Saver) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        return (world, new CharacterSaver(TimeProvider.System));
    }

    [Fact]
    public void Phase_IsTheTick()
    {
        (MudWorld world, CharacterSaver saver) = Setup();

        Assert.Equal(PulsePhase.Tick, new AutosaveHandler(world, saver).Phase);
    }

    [Fact]
    public void Execute_SnapshotsEveryPlayer()
    {
        (MudWorld world, CharacterSaver saver) = Setup();
        Room room = world.GetRoom(3001)!;
        CommandFixtures.CreatePlayer(world, "Ameroth", room);
        CommandFixtures.CreatePlayer(world, "Watcher", room);

        new AutosaveHandler(world, saver).Execute();

        Assert.Equal(2, saver.PendingCount);
    }

    [Fact]
    public void Execute_SkipsMobiles()
    {
        (MudWorld world, CharacterSaver saver) = Setup();
        Room room = world.GetRoom(3001)!;
        CommandFixtures.CreateMobile(world, "guard city", "the city guard", room);

        new AutosaveHandler(world, saver).Execute();

        Assert.Equal(0, saver.PendingCount);
    }

    [Fact]
    public void Execute_DoesNothingInAnEmptyWorld()
    {
        MudWorld world = new();
        CharacterSaver saver = new(TimeProvider.System);

        AutosaveHandler handler = new(world, saver);
        handler.Execute();

        Assert.Equal(0, saver.PendingCount);
    }
}
