using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The four punctuation rows that repeat an existing verb, the quest channel they sit
/// beside, and the arrival announcement.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class QuestChannelAndAliasTests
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

    private static RecordingSink Run(MudWorld world, Character ch, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink), line);
        return sink;
    }

    [Theory]
    [InlineData(". hello", "gossip hello")]
    [InlineData(", waves", "emote waves")]
    [InlineData("; regroup", "gtell regroup")]
    [InlineData(": quiet", "immtalk quiet")]
    public void APunctuationRowRepeatsTheVerbItStandsFor(string aliasLine, string canonicalLine)
    {
        (MudWorld aliasWorld, Room aliasRoom) = OneRoom();
        Character throughAlias = CommandFixtures.CreatePlayer(aliasWorld, "Hero", aliasRoom, level: 20);

        (MudWorld canonicalWorld, Room canonicalRoom) = OneRoom();
        Character throughVerb = CommandFixtures.CreatePlayer(canonicalWorld, "Hero", canonicalRoom, level: 20);

        string aliasText = Run(aliasWorld, throughAlias, aliasLine).Text;
        string verbText = Run(canonicalWorld, throughVerb, canonicalLine).Text;

        Assert.Equal(verbText, aliasText);
        Assert.DoesNotContain("not available", aliasText, StringComparison.Ordinal);
    }

    [Fact]
    public void TheQuestionChannelRefusesACharacterWhoIsNotOnAQuest()
    {
        (MudWorld world, Room room) = OneRoom();
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", room, level: 20);

        Assert.Contains(ChannelCommands.QuestRefusal, Run(world, ch, "qgossip hi").TextFor(ch));

        // do_qgossip tests the quest before the toggle, so even the bare word is refused.
        Assert.Contains(ChannelCommands.QuestRefusal, Run(world, ch, "qgossip").TextFor(ch));
        Assert.Equal(0UL, (ulong)(ch.Comm & CommFlags.NoQGossip));
    }

    [Fact]
    public void TheQuestionChannelReachesOnlyQuestersAndImmortals()
    {
        (MudWorld world, Room room) = OneRoom();
        Character speaker = CommandFixtures.CreatePlayer(world, "Hero", room, level: 20);
        Character quester = CommandFixtures.CreatePlayer(world, "Seeker", room, level: 20);
        Character bystander = CommandFixtures.CreatePlayer(world, "Idler", room, level: 20);

        speaker.OnQuest = true;
        quester.OnQuest = true;

        RecordingSink sink = Run(world, speaker, "qgossip anything down there");

        Assert.Contains("You qgossip '{lanything down there{x'", sink.TextFor(speaker));
        Assert.Contains("Hero qgossips '{lanything down there{x'", sink.TextFor(quester));
        Assert.DoesNotContain("qgossips", sink.TextFor(bystander), StringComparison.Ordinal);
    }

    [Fact]
    public void TheQuestionChannelTogglesAndHonoursQuietMode()
    {
        (MudWorld world, Room room) = OneRoom();
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", room, level: 20);
        ch.OnQuest = true;

        Assert.Contains("Quest gossip channel is now OFF.", Run(world, ch, "qgossip").TextFor(ch));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.NoQGossip));

        Assert.Contains("Quest gossip channel is now ON.", Run(world, ch, "qgossip").TextFor(ch));
        Assert.Equal(0UL, (ulong)(ch.Comm & CommFlags.NoQGossip));

        ch.Comm |= CommFlags.Quiet;

        Assert.Contains(
            "You must turn off quiet mode first.",
            Run(world, ch, "qgossip hello").TextFor(ch));
    }

    [Fact]
    public void TheQuestionChannelScreensProfanityForMortals()
    {
        (MudWorld world, Room room) = OneRoom();
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", room, level: 20);
        ch.OnQuest = true;

        Assert.Contains("Don't let the IMM's catch you", Run(world, ch, "qgossip fuck").TextFor(ch));
    }

    [Fact]
    public void TheDashRowRunsTheQuestionChannel()
    {
        (MudWorld world, Room room) = OneRoom();
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", room, level: 20);
        ch.OnQuest = true;

        Assert.Contains("You qgossip '{lpsst{x'", Run(world, ch, "- psst").TextFor(ch));
    }

    [Fact]
    public void TheArrivalAnnouncementReachesEveryListenerWhoAllowsIt()
    {
        (MudWorld world, Room room) = OneRoom();
        Character arriver = CommandFixtures.CreatePlayer(world, "Hero", room, level: 20);
        Character listener = CommandFixtures.CreatePlayer(world, "Keeper", room, level: 20);
        Character silenced = CommandFixtures.CreatePlayer(world, "Hermit", room, level: 20);

        silenced.Comm |= CommFlags.NoAnnounce;

        RecordingSink sink = new();
        Announce.EnteredWorld(new CommandContext(arriver, world, sink));

        // The sink receives the ROT brace tokens; PromptWriter resolves them per recipient.
        Assert.Contains("Hero {Lhas entered the realm.", sink.TextFor(arriver));
        Assert.Contains("Hero {Lhas entered the realm.", sink.TextFor(listener));
        Assert.DoesNotContain("has entered the realm.", sink.TextFor(silenced), StringComparison.Ordinal);
    }

    [Fact]
    public void AnnouncingClearsTheSpeakersOwnSilence()
    {
        (MudWorld world, Room room) = OneRoom();
        Character arriver = CommandFixtures.CreatePlayer(world, "Hero", room, level: 20);
        arriver.Comm |= CommFlags.NoAnnounce;

        Announce.Broadcast(new CommandContext(arriver, world, new RecordingSink()), "waves.");

        Assert.Equal(0UL, (ulong)(arriver.Comm & CommFlags.NoAnnounce));
    }
}
