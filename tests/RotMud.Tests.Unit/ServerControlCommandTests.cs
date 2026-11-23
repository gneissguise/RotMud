using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// The six rows that lock or stop the server, driven through a recording control surface.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ServerControlCommandTests
{
    private static (MudWorld World, Room Room) OneRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(new RoomData
        {
            Vnum = 3001,
            Name = "A room",
            Description = "It is plain.",
        });

        return (world, world.Rooms[0]);
    }

    private static RecordingSink Run(MudWorld world, Character ch, IServerControl control, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink, serverControl: control), line);
        return sink;
    }

    [Fact]
    public void WizLockTogglesBothWays()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        FakeServerControl control = new();

        Assert.Contains("Game wizlocked.", Run(world, staff, control, "wizlock").Text, StringComparison.Ordinal);
        Assert.True(control.WizardLock);

        Assert.Contains("Game un-wizlocked.", Run(world, staff, control, "wizlock").Text, StringComparison.Ordinal);
        Assert.False(control.WizardLock);
    }

    [Fact]
    public void NewLockTogglesBothWays()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        FakeServerControl control = new();

        Assert.Contains(
            "New characters have been locked out.",
            Run(world, staff, control, "newlock").Text,
            StringComparison.Ordinal);
        Assert.True(control.NewPlayerLock);

        Assert.Contains("Newlock removed.", Run(world, staff, control, "newlock").Text, StringComparison.Ordinal);
        Assert.False(control.NewPlayerLock);
    }

    [Fact]
    public void TheAbbreviatedRowsDemandTheFullSpelling()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        FakeServerControl control = new();

        Assert.Contains(
            "If you want to REBOOT, spell it out.",
            Run(world, staff, control, "reboo").Text,
            StringComparison.Ordinal);
        Assert.Contains(
            "If you want to SHUTDOWN, spell it out.",
            Run(world, staff, control, "shutdow").Text,
            StringComparison.Ordinal);

        Assert.Empty(control.Halts);
    }

    [Fact]
    public void RebootWithNoArgumentPrintsItsUsage()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);

        string text = Run(world, staff, new FakeServerControl(), "reboot").Text;

        Assert.Contains("Usage: reboot now", text, StringComparison.Ordinal);
        Assert.Contains("Usage: reboot <ticks to reboot>", text, StringComparison.Ordinal);
        Assert.Contains("Usage: reboot cancel", text, StringComparison.Ordinal);
        Assert.Contains("Usage: reboot status", text, StringComparison.Ordinal);
    }

    [Fact]
    public void RebootReportsCancelsAndSetsTheCountdown()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        FakeServerControl control = new();

        Assert.Contains(
            "Rot will reboot in 60 ticks.",
            Run(world, staff, control, "reboot 60").Text,
            StringComparison.Ordinal);
        Assert.Equal(60, control.RebootCounter);

        Assert.Contains(
            "Reboot in 60 minutes.",
            Run(world, staff, control, "reboot status").Text,
            StringComparison.Ordinal);

        Assert.Contains("Reboot canceled.", Run(world, staff, control, "reboot cancel").Text, StringComparison.Ordinal);
        Assert.Equal(-1, control.RebootCounter);

        Assert.Contains(
            "Automatic rebooting is inactive.",
            Run(world, staff, control, "reboot status").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void RebootNowHaltsForAReboot()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        FakeServerControl control = new();

        _ = Run(world, staff, control, "reboot now");

        (ServerHalt halt, string message) = Assert.Single(control.Halts);
        Assert.Equal(ServerHalt.Reboot, halt);
        Assert.Equal("Realms of Darkness is going down for rebooting NOW!", message);
    }

    [Fact]
    public void ShutdownFromAnInvisibleStaffMemberHaltsWithoutAnnouncingThem()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        FakeServerControl control = new();

        _ = Run(world, staff, control, "shutdown");

        (ServerHalt halt, string message) = Assert.Single(control.Halts);
        Assert.Equal(ServerHalt.Shutdown, halt);
        Assert.Equal("", message);
    }

    [Fact]
    public void ShutdownFromAVisibleStaffMemberAnnouncesThemAndFilesTheLine()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 100);
        FakeServerControl control = new();

        RecordingSink sink = new();
        ServerControlCommands.Shutdown(new CommandContext(staff, world, sink, serverControl: control), "");

        (ServerHalt halt, string message) = Assert.Single(control.Halts);
        Assert.Equal(ServerHalt.Shutdown, halt);
        Assert.Equal("Shutdown by Builder.", message);

        (string channel, string author, string text) = Assert.Single(sink.Reports);
        Assert.Equal("shutdown", channel);
        Assert.Equal("Builder", author);
        Assert.Equal("Shutdown by Builder.", text);
    }

    [Fact]
    public void AVenueWithoutAControlSurfaceSaysSoInsteadOfPretending()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);

        string text = Run(world, staff, new FakeServerControl(), "wizlock").Text;

        Assert.DoesNotContain("not available here", text, StringComparison.Ordinal);

        RecordingSink bare = new();
        ServerControlCommands.WizLock(new CommandContext(staff, world, bare), "");

        Assert.Contains("not available here", bare.Text, StringComparison.Ordinal);
    }
}
