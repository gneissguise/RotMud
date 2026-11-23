using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The immortality toggles: the three hide commands, <c>holylight</c>, <c>protect</c>, and the
/// five penalty bits with <c>notitle</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class StaffToggleCommandTests
{
    [Fact]
    public void Ghost_WithNoArgument_HidesAtTheSpeakersTrustAndClearsIncognito()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);
        staff.IncogLevel = 104;

        RecordingSink sink = fixture.Run(staff, "ghost");

        Assert.Equal(104, staff.GhostLevel);
        Assert.Equal(0, staff.IncogLevel);
        Assert.Contains("You vanish into a mist.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Ghost_ASecondTime_StepsBackOutOfTheMist()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);

        fixture.Run(staff, "ghost");
        RecordingSink sink = fixture.Run(staff, "ghost");

        Assert.Equal(0, staff.GhostLevel);
        Assert.Contains("You step out from the mist.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Ghost_WithALevel_RefusesOneOutsideTheWindow()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);

        Assert.Contains(
            StaffToggleCommands.GhostLevelLine,
            fixture.Run(staff, "ghost 1").Text,
            StringComparison.Ordinal);
        Assert.Contains(
            StaffToggleCommands.GhostLevelLine,
            fixture.Run(staff, "ghost 105").Text,
            StringComparison.Ordinal);
        Assert.Contains(
            StaffToggleCommands.GhostLevelLine,
            fixture.Run(staff, "ghost nonsense").Text,
            StringComparison.Ordinal);

        Assert.Equal(0, staff.GhostLevel);
    }

    [Fact]
    public void Ghost_WithALevel_SetsItAndDropsThePendingReply()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);
        Character other = fixture.Mortal("Novice");

        staff.Reply = other;
        staff.IncogLevel = 104;

        fixture.Run(staff, "ghost 40");

        Assert.Equal(40, staff.GhostLevel);
        Assert.Equal(0, staff.IncogLevel);
        Assert.Null(staff.Reply);
    }

    [Fact]
    public void Ghost_AnnouncesToTheRoom()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);
        Character watcher = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "ghost");

        Assert.Contains(
            "Staffer vanishes into a mist.",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Incognito_HidesAtTheSpeakersTrustAndClearsGhost()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);
        staff.GhostLevel = 104;

        RecordingSink sink = fixture.Run(staff, "incognito");

        Assert.Equal(104, staff.IncogLevel);
        Assert.Equal(0, staff.GhostLevel);
        Assert.Contains("You cloak your presence.", sink.Text, StringComparison.Ordinal);

        Assert.Contains(
            "You are no longer cloaked.",
            fixture.Run(staff, "incognito").Text,
            StringComparison.Ordinal);
        Assert.Equal(0, staff.IncogLevel);
    }

    [Fact]
    public void Invis_BelowImplementor_UsesTheQuietLine()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 109);
        Character watcher = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "invis");

        Assert.True(staff.InvisLevel > 0);
        Assert.Contains(
            "Staffer slowly fades into thin air.",
            sink.TextFor(watcher),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Invis_AtImplementor_UsesTheFlashLine()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: Levels.Implementor);
        Character watcher = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "invis");

        Assert.Contains("envelops Staffer", sink.TextFor(watcher), StringComparison.Ordinal);
    }

    [Fact]
    public void Invis_TogglesBackIntoExistence()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 105);

        fixture.Run(staff, "invis");
        RecordingSink sink = fixture.Run(staff, "invis");

        Assert.Equal(0, staff.InvisLevel);
        Assert.Contains("You slowly fade back into existence.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Wizinvis_IsTheSameHandlerAsInvis()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 105);

        fixture.Run(staff, "wizinvis");

        Assert.Equal(105, staff.InvisLevel);
    }

    [Fact]
    public void Holylight_TogglesTheFlagBothWays()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 102);

        Assert.Contains(
            "Holy light mode on.",
            fixture.Run(staff, "holylight").Text,
            StringComparison.Ordinal);
        Assert.True((staff.Act & (ActFlags)(ulong)PlayerFlags.HolyLight) != 0);

        Assert.Contains(
            "Holy light mode off.",
            fixture.Run(staff, "holylight").Text,
            StringComparison.Ordinal);
        Assert.True((staff.Act & (ActFlags)(ulong)PlayerFlags.HolyLight) == 0);
    }

    [Fact]
    public void Protect_TogglesSnoopProofAndTellsTheVictim()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 109);
        Character target = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "protect Novice");

        Assert.True((target.Comm & CommFlags.SnoopProof) != 0);
        Assert.Contains("You are now immune to snooping.", sink.Text, StringComparison.Ordinal);
        Assert.Contains("Novice is now snoop-proof.", sink.Text, StringComparison.Ordinal);

        Assert.Contains(
            "Your snoop-proofing was just removed.",
            fixture.Run(staff, "protect Novice").Text,
            StringComparison.Ordinal);
        Assert.True((target.Comm & CommFlags.SnoopProof) == 0);
    }

    [Fact]
    public void Protect_WithNoArgument_AsksWhoAndWithAStrangerCannotFindThem()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 109);

        Assert.Contains(
            StaffToggleCommands.ProtectWhomLine,
            fixture.Run(staff, "protect").Text,
            StringComparison.Ordinal);
        Assert.Contains(
            StaffToggleCommands.ProtectNotFoundLine,
            fixture.Run(staff, "protect Nobody").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void NoChannels_RefusesATargetWhoseLevelMerelyEqualsTheSpeakers()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);
        Character peer = fixture.Immortal("Peer", level: 104);

        Assert.Contains(
            StaffToggleCommands.FailedLine,
            fixture.Run(staff, "nochannels Peer").Text,
            StringComparison.Ordinal);
        Assert.True((peer.Comm & CommFlags.NoChannels) == 0);
    }

    [Fact]
    public void NoChannels_SetsTheBitInvitesTheVictimAndBroadcasts()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);
        Character reader = fixture.Immortal("Reader", level: 104);
        reader.Wiznet = WiznetFlags.On | WiznetFlags.Penalties;

        Character target = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "nochannels Novice");

        Assert.True((target.Comm & CommFlags.NoChannels) != 0);
        Assert.Contains("NOCHANNELS set.", sink.Text, StringComparison.Ordinal);
        Assert.Contains(
            "The gods have revoked your channel priviliges.",
            sink.TextFor(target),
            StringComparison.Ordinal);
        Assert.Contains(
            "Staffer revokes Novice's channels.",
            sink.TextFor(reader),
            StringComparison.Ordinal);
    }

    [Fact]
    public void NoEmote_RefusesATargetThatOutranksTheSpeaker()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 108);
        Character senior = fixture.Immortal("Senior", level: 109);

        Assert.Contains(
            StaffToggleCommands.FailedLine,
            fixture.Run(staff, "noemote Senior").Text,
            StringComparison.Ordinal);
        Assert.True((senior.Comm & CommFlags.NoEmote) == 0);
    }

    [Fact]
    public void NoShout_RefusesAMobile()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);
        Character mobile = fixture.Mobile("guard");

        Assert.Contains(
            StaffToggleCommands.NotOnNpcsLine,
            fixture.Run(staff, "noshout guard").Text,
            StringComparison.Ordinal);
        Assert.True((mobile.Comm & CommFlags.NoShout) == 0);
    }

    [Fact]
    public void NoTell_SetsAndClearsTheBitOnAPlayer()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 105);
        Character target = fixture.Mortal("Novice");

        fixture.Run(staff, "notell Novice");

        Assert.True((target.Comm & CommFlags.NoTell) != 0);

        fixture.Run(staff, "notell Novice");

        Assert.True((target.Comm & CommFlags.NoTell) == 0);
    }

    [Fact]
    public void NoRestore_SavesTheVictimSilently()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 108);
        Character target = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "norestore Novice");

        Assert.True((target.Act & (ActFlags)(ulong)PlayerFlags.NoRestore) != 0);
        Assert.Contains("NORESTORE set.", sink.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Novice", sink.TextFor(target), StringComparison.Ordinal);
        Assert.Contains(target, sink.SavedCharacters);
    }

    [Fact]
    public void NoTitle_SavesTheVictim()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 108);
        Character target = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "notitle Novice");

        Assert.True((target.Act & (ActFlags)(ulong)PlayerFlags.NoTitle) != 0);
        Assert.Contains(target, sink.SavedCharacters);
    }

    [Theory]
    [InlineData("nochannels", StaffToggleCommands.NoChannelWhomLine)]
    [InlineData("noemote", StaffToggleCommands.NoEmoteWhomLine)]
    [InlineData("norestore", StaffToggleCommands.NoRestoreWhomLine)]
    [InlineData("noshout", StaffToggleCommands.NoShoutWhomLine)]
    [InlineData("notell", StaffToggleCommands.NoTellWhomLine)]
    [InlineData("notitle", StaffToggleCommands.NoTitleWhomLine)]
    public void ABarePenaltyCommand_AsksForATarget(string line, string expected)
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 109);

        Assert.Contains(expected, fixture.Run(staff, line).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AGhost_CannotBeNamedByARoomLookBelowItsLevel()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Staffer", level: 104);
        Character novice = fixture.Mortal("Novice");

        fixture.Run(staff, "ghost 40");

        CommandContext context = new(novice, fixture.World, new RecordingSink());

        Assert.Null(RoomSearch.FindCharacter(context, fixture.Room, "Staffer"));

        Character senior = fixture.Immortal("Senior", level: 104);
        CommandContext seniorContext = new(senior, fixture.World, new RecordingSink());

        Assert.Same(staff, RoomSearch.FindCharacter(seniorContext, fixture.Room, "Staffer"));

        // get_char_world's own sweep has no ghost gate in the source, so a staff command can
        // still reach a ghost by name. That is what makes ghosting reversible.
        Assert.Same(staff, WorldSearch.FindCharacter(context, "Staffer"));
    }

    private sealed class Fixture
    {
        public Fixture()
        {
            World = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
            Room = World.Rooms[0];
        }

        public MudWorld World { get; }

        public Room Room { get; }

        public Character Immortal(string name, int level) =>
            CommandFixtures.CreatePlayer(World, name, Room, level);

        public Character Mortal(string name) =>
            CommandFixtures.CreatePlayer(World, name, Room, level: 5);

        public Character Mobile(string name) =>
            CommandFixtures.CreateMobile(World, name, "the " + name, Room);

        public RecordingSink Run(Character character, string line)
        {
            RecordingSink sink = new();
            new Interpreter().Execute(new CommandContext(character, World, sink), line);
            return sink;
        }
    }
}
