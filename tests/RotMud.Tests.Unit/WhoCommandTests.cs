using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class WhoCommandTests
{
    private static (MudWorld World, Room Room, RecordingSink Sink) CreateWorld()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        return (world, world.GetRoom(3001)!, new RecordingSink());
    }

    private static Character CreatePlayer(MudWorld world, Room room, string name, int level, int classIndex = 3)
    {
        Character character = CommandFixtures.CreatePlayer(world, name, room);

        character.Race = RaceTable.Lookup("human")!.Index;
        character.Class = classIndex;
        character.Level = level;
        character.Sex = 1;
        character.Title = " the Tester";

        return character;
    }

    [Fact]
    public void Execute_ListsEveryVisiblePlayer()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        CreatePlayer(world, room, "Ameroth", 3);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        string text = sink.TextFor(viewer);

        Assert.Contains("Visible {GMortals{x:", text, StringComparison.Ordinal);
        Assert.Contains("Ameroth the Tester", text, StringComparison.Ordinal);
        Assert.Contains("Watcher the Tester", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsARaceAndClassColumnAndTheClassCode()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        CreatePlayer(world, room, "Ameroth", 3, classIndex: 0);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        string text = sink.TextFor(viewer);

        Assert.Contains("Human", text, StringComparison.Ordinal);
        // Mage is a first-tier class: bold red initial, dim red remainder.
        Assert.Contains("{RM{rag{x", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_SeparatesImmortalsFromMortals()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        CreatePlayer(world, room, "Deity", Levels.MaxLevel);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        string text = sink.TextFor(viewer);
        int immortals = text.IndexOf("Visible {GImmortals{x:", StringComparison.Ordinal);
        int mortals = text.IndexOf("Visible {GMortals{x:", StringComparison.Ordinal);

        Assert.True(immortals >= 0);
        Assert.True(mortals > immortals);

        // The top level is shown as the IMP badge rather than a number.
        Assert.Contains("{GIMP{x", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_OmitsTheImmortalSectionWhenNobodyMatches()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        Assert.DoesNotContain("Visible {GImmortals{x:", sink.TextFor(viewer), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_FiltersByLevelRange()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        CreatePlayer(world, room, "Lowbie", 2);
        CreatePlayer(world, room, "Veteran", 30);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "10 40");

        string text = sink.TextFor(viewer);

        Assert.Contains("Veteran", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Lowbie", text, StringComparison.Ordinal);
        Assert.Contains("Matches found:", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_FiltersByClassAndRace()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        CreatePlayer(world, room, "Spellbinder", 6, classIndex: 0);
        CreatePlayer(world, room, "Swordsman", 6, classIndex: 3);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "mage");

        string text = sink.TextFor(viewer);

        Assert.Contains("Spellbinder", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Swordsman", text, StringComparison.Ordinal);
        Assert.Contains("Matches found:", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_AcceptsTheImmortalsKeyword()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        CreatePlayer(world, room, "Deity", Levels.Immortal);
        CreatePlayer(world, room, "Ameroth", 3);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "immortals");

        string text = sink.TextFor(viewer);

        Assert.Contains("Deity", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Ameroth", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_RefusesMoreThanTwoLevelNumbers()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "1 2 3");

        Assert.Contains("Only two level numbers allowed.", sink.TextFor(viewer), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_RefusesAWordThatIsNotARaceOrClass()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "wombat");

        Assert.Contains("That's not a valid race, class, or clan.", sink.TextFor(viewer), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_HidesACharacterWhoCannotBeSeen()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        Character hidden = CreatePlayer(world, room, "Shadow", 40);
        hidden.ShieldedBy |= ShieldFlags.Invisible;

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        Assert.DoesNotContain("Shadow", sink.TextFor(viewer), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsTheAfkAndIncognitoFlags()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        Character away = CreatePlayer(world, room, "Ameroth", 6);

        away.Comm |= CommFlags.Afk;
        away.IncogLevel = Levels.Hero;

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        string text = sink.TextFor(viewer);

        Assert.Contains("[{yAFK{x]", text, StringComparison.Ordinal);
        Assert.Contains("(Incog)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ReportsThePlayerCountAndRaisesThePeak()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        CreatePlayer(world, room, "Ameroth", 3);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        Assert.Contains("Players found: {W2", sink.TextFor(viewer), StringComparison.Ordinal);
        Assert.Equal(2, world.PeakPlayers);
    }

    [Fact]
    public void Execute_MarksAPlayerWhoIsOnAQuest()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        Character questing = CreatePlayer(world, room, "Ameroth", 3);

        questing.OnQuest = true;

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        Assert.Contains("[{GQ{x] Ameroth the Tester", sink.TextFor(viewer), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_PlacesTheClanBracketAfterTheQuestMarker()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        Character questing = CreatePlayer(world, room, "Ameroth", 3);

        questing.OnQuest = true;
        questing.Clan = 2;

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        // Row 2 is a clan, so the bracket sits between the quest marker and the flags; the
        // colour itself depends on the row's independence and player-killing flags.
        string text = sink.TextFor(viewer);

        Assert.Contains("[{GQ{x] [{", text, StringComparison.Ordinal);
        Assert.Contains("Unused {x] Ameroth the Tester", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_GivesAClanlessPlayerNoClanColumn()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        CreatePlayer(world, room, "Ameroth", 3);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        // Row zero of the clan table holds blanks, so a clanless player must not inherit them.
        Assert.Contains("] Ameroth the Tester", sink.TextFor(viewer), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsTheWhoDescriptionInPlaceOfRaceAndClass()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        Character described = CreatePlayer(world, room, "Ameroth", 3, classIndex: 0);

        described.WhoDescription = "the shadow";

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        // The description stands where the race and class columns would be, so the whole
        // rendered prefix exists only if the swap happened.
        Assert.Contains("[  3 the shadow] Ameroth the Tester", sink.TextFor(viewer), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ReportsTheGlobalQuestFlag()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);

        world.GlobalQuest = true;

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        string text = sink.TextFor(viewer);

        Assert.Contains("{GThe global quest flag is on.{x", text, StringComparison.Ordinal);
        Assert.True(
            text.IndexOf("global quest", StringComparison.Ordinal)
                < text.IndexOf("Players found", StringComparison.Ordinal),
            "the flag line comes before the count line");
    }

    [Fact]
    public void Execute_LeavesMobilesOutOfTheCount()
    {
        (MudWorld world, Room room, RecordingSink sink) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);

        CommandFixtures.CreateMobile(world, "guard", "the city guard", room);

        WhoCommand.Execute(new CommandContext(viewer, world, sink), "");

        Assert.Contains("Players found: {W1", sink.TextFor(viewer), StringComparison.Ordinal);
        Assert.Equal(1, world.PeakPlayers);
    }

    [Fact]
    public void InterpreterDispatchesWho()
    {
        (MudWorld world, Room room, _) = CreateWorld();
        Character viewer = CreatePlayer(world, room, "Watcher", 5);
        RecordingSink sink = new();

        new Interpreter().Execute(new CommandContext(viewer, world, sink), "who");

        Assert.Contains("Visible {GMortals{x:", sink.TextFor(viewer), StringComparison.Ordinal);
    }
}
