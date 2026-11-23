using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The communication verbs: the private channel with every way it can be held, the three
/// range-limited spoken verbs, the public channels, and the switches that silence them.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CommCommandTests
{
    [Fact]
    public void Tell_ReachesTheRecipientAndMarksTheReplyAddress()
    {
        (MudWorld world, Character speaker, Character listener) = Room();

        RecordingSink sink = Run(world, speaker, "tell Keeper hello there");

        Assert.Contains("You tell Keeper '{Whello there{x'", sink.TextFor(speaker));
        Assert.Contains("Hero tells you '{Whello there{x'", sink.TextFor(listener));
        Assert.Same(speaker, listener.Reply);
        Assert.Equal(CommWait(speaker), speaker.Wait);
    }

    [Fact]
    public void Tell_ReachesAPlayerInAnotherRoom()
    {
        MudWorld world = TwoRooms(out Room near, out Room far);
        Character speaker = CommandFixtures.CreatePlayer(world, "Hero", near, level: 5);
        Character listener = CommandFixtures.CreatePlayer(world, "Keeper", far, level: 5);

        RecordingSink sink = Run(world, speaker, "tell Keeper psst");

        Assert.Contains("psst", sink.TextFor(listener));
    }

    [Fact]
    public void Tell_RefusesAMobileOutOfSight()
    {
        MudWorld world = TwoRooms(out Room near, out Room far);
        Character speaker = CommandFixtures.CreatePlayer(world, "Hero", near, level: 5);
        CommandFixtures.CreateMobile(world, "guard", "the guard", far);

        RecordingSink sink = Run(world, speaker, "tell guard hi");

        Assert.Contains("They aren't here.", sink.TextFor(speaker));
    }

    [Fact]
    public void Tell_WithoutATargetOrAMessageAsksForBoth()
    {
        (MudWorld world, Character speaker, _) = Room();

        Assert.Contains("Tell whom what?", Run(world, speaker, "tell").TextFor(speaker));
        Assert.Contains("Tell whom what?", Run(world, speaker, "tell Keeper").TextFor(speaker));
    }

    [Fact]
    public void Tell_HoldsForAnAfkPlayerUntilReplay()
    {
        (MudWorld world, Character speaker, Character listener) = Room();

        listener.Comm |= CommFlags.Afk;
        RecordingSink held = Run(world, speaker, "tell Keeper wake up");

        Assert.Contains("AFK, but your tell will go through", held.TextFor(speaker));
        Assert.Empty(held.TextFor(listener).Trim());
        Assert.Equal(1, listener.Tells);

        RecordingSink replay = Run(world, listener, "replay");
        Assert.Contains("Hero tells you '{Uwake up{x'", replay.TextFor(listener));
        Assert.Equal(0, listener.Tells);

        Assert.Contains("You have no tells to replay.", Run(world, listener, "replay").TextFor(listener));
    }

    [Fact]
    public void Tell_RefusesADeafRecipientAndADeafSpeaker()
    {
        (MudWorld world, Character speaker, Character listener) = Room();

        listener.Comm |= CommFlags.Deaf;
        Assert.Contains("is not receiving tells", Run(world, speaker, "tell Keeper hi").TextFor(speaker));

        listener.Comm = CommFlags.None;
        speaker.Comm |= CommFlags.Deaf;
        Assert.Contains("Your message didn't get through.", Run(world, speaker, "tell Keeper hi").TextFor(speaker));
    }

    [Fact]
    public void Reply_AnswersTheLastSpeaker()
    {
        (MudWorld world, Character speaker, Character listener) = Room();

        Run(world, speaker, "tell Keeper hello");
        RecordingSink sink = Run(world, listener, "reply hello yourself");

        Assert.Contains("You reply to Hero '{Whello yourself{x'", sink.TextFor(listener));
        Assert.Contains("Keeper replys to you '{Whello yourself{x'", sink.TextFor(speaker));
        Assert.Same(listener, speaker.Reply);
    }

    [Fact]
    public void Reply_WithoutAPriorTellSaysTheyAreNotHere()
    {
        (MudWorld world, Character speaker, _) = Room();

        Assert.Contains("They aren't here.", Run(world, speaker, "reply hi").TextFor(speaker));
    }

    [Fact]
    public void Gossip_ReachesEveryListeningPlayerButNobodyElse()
    {
        (MudWorld world, Character speaker, Character listener) = Room();
        Character silent = CommandFixtures.CreatePlayer(world, "Silent", speaker.InRoom!, level: 5);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", speaker.InRoom!);

        silent.Comm |= CommFlags.NoGossip;

        RecordingSink sink = Run(world, speaker, "gossip news");

        Assert.Contains("You {bgo{Bs{Ws{Bi{bp '{mnews{x'", sink.TextFor(speaker));
        Assert.Contains("news", sink.TextFor(listener));
        Assert.Empty(sink.TextFor(silent).Trim());
        Assert.Empty(sink.TextFor(mobile).Trim());
    }

    [Fact]
    public void Gossip_TogglesTheChannelAndStillCostsLag()
    {
        (MudWorld world, Character speaker, _) = Room();

        RecordingSink off = Run(world, speaker, "gossip");
        Assert.Contains("Gossip channel is now OFF.", off.TextFor(speaker));
        Assert.True((speaker.Comm & CommFlags.NoGossip) != 0);
        Assert.Equal(CommWait(speaker), speaker.Wait);

        RecordingSink on = Run(world, speaker, "gossip");
        Assert.Contains("Gossip channel is now ON.", on.TextFor(speaker));
        Assert.True((speaker.Comm & CommFlags.NoGossip) == 0);
    }

    [Fact]
    public void Gossip_TurnsItselfBackOnWhenTheMessageGoesOut()
    {
        (MudWorld world, Character speaker, _) = Room();

        speaker.Comm |= CommFlags.NoGossip;

        Run(world, speaker, "gossip hello");

        Assert.True((speaker.Comm & CommFlags.NoGossip) == 0);
    }

    [Fact]
    public void Gossip_ScreensAMortalAndLetsAnImmortalThrough()
    {
        (MudWorld world, Character speaker, _) = Room();

        Assert.Contains(
            "Don't let the IMM's catch you talking like that!",
            Run(world, speaker, "gossip well fuck this").TextFor(speaker));

        speaker.Level = Levels.Immortal;
        Assert.Contains("fuck this", Run(world, speaker, "gossip fuck this").TextFor(speaker));
    }

    [Fact]
    public void Channels_RefuseAQuietSpeaker()
    {
        (MudWorld world, Character speaker, _) = Room();

        speaker.Comm |= CommFlags.Quiet;

        Assert.Contains(
            "You must turn off quiet mode first.",
            Run(world, speaker, "gossip hello").TextFor(speaker));
    }

    [Fact]
    public void Yell_ReachesTheAreaAndNotBeyondIt()
    {
        MudWorld world = TwoRooms(out Room here, out Room nextDoor);
        Character speaker = CommandFixtures.CreatePlayer(world, "Hero", here, level: 5);
        Character neighbour = CommandFixtures.CreatePlayer(world, "Neighbour", nextDoor, level: 5);

        Room far = SecondAreaRoom(world, 4001);
        Character distant = CommandFixtures.CreatePlayer(world, "Distant", far, level: 5);

        RecordingSink sink = Run(world, speaker, "yell oi");

        Assert.Contains("You yell '{Toi{x'", sink.TextFor(speaker));
        Assert.Contains("Hero yells '{Toi{x'", sink.TextFor(neighbour));
        Assert.Empty(sink.TextFor(distant).Trim());
    }

    [Fact]
    public void Shout_ReachesTheWorldAndCostsACombatRound()
    {
        MudWorld world = TwoRooms(out Room here, out Room nextDoor);
        Character speaker = CommandFixtures.CreatePlayer(world, "Hero", here, level: 5);
        Character distant = CommandFixtures.CreatePlayer(world, "Distant", SecondAreaRoom(world, 4001), level: 5);

        RecordingSink sink = Run(world, speaker, "shout listen");

        Assert.Contains("Hero shouts '{Tlisten{x'", sink.TextFor(distant));
        Assert.Equal(FightPulses, speaker.Wait);
        _ = nextDoor;
    }

    [Fact]
    public void Shout_TogglesHearingThem()
    {
        (MudWorld world, Character speaker, _) = Room();

        Assert.Contains("You will no longer hear shouts.", Run(world, speaker, "shout").TextFor(speaker));
        Assert.True((speaker.Comm & CommFlags.ShoutsOff) != 0);

        Assert.Contains("You can hear shouts again.", Run(world, speaker, "shout").TextFor(speaker));
        Assert.True((speaker.Comm & CommFlags.ShoutsOff) == 0);
    }

    [Fact]
    public void Emote_ShowsToTheRoomAndToTheActor()
    {
        (MudWorld world, Character speaker, Character listener) = Room();

        RecordingSink sink = Run(world, speaker, "emote waves slowly");

        Assert.Contains("Hero waves slowly", sink.TextFor(listener));
        Assert.Contains("Hero waves slowly", sink.TextFor(speaker));
    }

    [Fact]
    public void Emote_RefusesWhenEmotionsAreOff()
    {
        (MudWorld world, Character speaker, _) = Room();

        speaker.Comm |= CommFlags.NoEmote;

        Assert.Contains("You can't show your emotions.", Run(world, speaker, "emote waves").TextFor(speaker));
    }

    [Fact]
    public void GroupTell_ReachesTheGroupAndNobodyElse()
    {
        (MudWorld world, Character speaker, Character listener) = Room();
        Character outsider = CommandFixtures.CreatePlayer(world, "Outsider", speaker.InRoom!, level: 5);

        listener.Leader = speaker;
        speaker.Leader = speaker;

        RecordingSink sink = Run(world, speaker, "gtell regroup");

        Assert.Contains("Hero tells the group '{Kregroup{x'", sink.TextFor(speaker));
        Assert.Contains("Hero tells the group '{Kregroup{x'", sink.TextFor(listener));
        Assert.Empty(sink.TextFor(outsider).Trim());
    }

    [Fact]
    public void ImmTalk_ReachesOnlyTheImmortals()
    {
        (MudWorld world, Character speaker, Character mortal) = Room();
        Character peer = CommandFixtures.CreatePlayer(world, "Peer", speaker.InRoom!, level: Levels.Immortal);

        speaker.Level = Levels.Immortal;

        RecordingSink sink = Run(world, speaker, "immtalk a word");

        Assert.Contains("a word", sink.TextFor(speaker));
        Assert.Contains("a word", sink.TextFor(peer));
        Assert.Empty(sink.TextFor(mortal).Trim());
    }

    [Fact]
    public void Corner_SilencesAMortalButNotAnImmortal()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(RoomVnums.Corner));
        Character mortal = CommandFixtures.CreatePlayer(world, "Hero", world.GetRoom(RoomVnums.Corner)!, level: 5);

        Assert.Contains(
            Comm.CornerRefusal,
            Run(world, mortal, "gossip hello").TextFor(mortal));

        mortal.Level = Levels.Immortal;
        Assert.Contains("hello", Run(world, mortal, "gossip hello").TextFor(mortal));
    }

    [Fact]
    public void Quiet_TogglesAndListsItsState()
    {
        (MudWorld world, Character speaker, _) = Room();

        Assert.Contains("From now on, you will only hear says and emotes.", Run(world, speaker, "quiet").TextFor(speaker));
        Assert.Contains("quiet mode     ON", Run(world, speaker, "channels").TextFor(speaker));

        Assert.Contains("Quiet mode removed.", Run(world, speaker, "quiet").TextFor(speaker));
    }

    [Fact]
    public void Channels_ListsTheDefaults()
    {
        (MudWorld world, Character speaker, _) = Room();

        string text = Run(world, speaker, "channels").TextFor(speaker);

        Assert.Contains("   channel     status", text);
        Assert.Contains("gossip         ON", text);
        Assert.Contains("tells          ON", text);
        Assert.Contains("quiet mode     OFF", text);
    }

    [Fact]
    public void Afk_TogglesAndReportsWaitingTells()
    {
        (MudWorld world, Character speaker, Character listener) = Room();

        Assert.Contains("You are now in AFK mode.", Run(world, speaker, "afk").TextFor(speaker));

        Run(world, listener, "tell Hero wake up");
        RecordingSink off = Run(world, speaker, "afk");

        Assert.Contains("You have {R1{x tells waiting.", off.TextFor(speaker));
        Assert.Contains("Type 'replay' to see tells.", off.TextFor(speaker));
    }

    private static int CommWait(Character ch) => Math.Max(2, 9 - ch.Level);

    private const int FightPulses = PulseConstants.PulseViolence;

    [Fact]
    public void Tell_ToAPlayerWhoForgotTheSpeaker_IsRefused()
    {
        (MudWorld world, Character speaker, Character listener) = Room();

        listener.Forgotten.Add("Hero");

        string text = Run(world, speaker, "tell Keeper hello").TextFor(speaker);

        Assert.Contains("doesn't seem to be listening to you.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("hello", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Channels_ReportsTheSnoopProofAndTheScrollLength()
    {
        (MudWorld world, Character speaker, _) = Room();

        speaker.Comm |= CommFlags.SnoopProof;
        speaker.Lines = 40;

        string text = Run(world, speaker, "channels").TextFor(speaker);

        Assert.Contains("You are immune to snooping.", text, StringComparison.Ordinal);
        Assert.Contains("You display 42 lines of scroll.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Channels_WithScrollBufferingOff_SaysSo()
    {
        (MudWorld world, Character speaker, _) = Room();

        speaker.Lines = 0;

        Assert.Contains(
            "Scroll buffering is off.",
            Run(world, speaker, "channels").TextFor(speaker),
            StringComparison.Ordinal);
    }

    private static (MudWorld World, Character Speaker, Character Listener) Room()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character speaker = CommandFixtures.CreatePlayer(world, "Hero", room, level: 5);
        Character listener = CommandFixtures.CreatePlayer(world, "Keeper", room, level: 5);

        return (world, speaker, listener);
    }

    private static MudWorld TwoRooms(out Room near, out Room far)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));

        near = world.GetRoom(3001)!;
        far = world.GetRoom(3002)!;

        return world;
    }

    private static Room SecondAreaRoom(MudWorld world, int vnum)
    {
        Area area = new(new AreaHeader
        {
            FileName = "elsewhere.are",
            Name = "Elsewhere",
            MinVnum = 4000,
            MaxVnum = 4099,
        })
        {
            Rooms = [CommandFixtures.CreateRoomData(vnum)],
        };

        world.AddArea(area);

        return world.GetRoom(vnum)!;
    }

    private static RecordingSink Run(MudWorld world, Character ch, string line)
    {
        RecordingSink sink = new();
        CommandContext context = new(ch, world, sink, new ScriptedRandom(0));
        new Interpreter().Execute(context, line);

        return sink;
    }
}
