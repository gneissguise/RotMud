using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The clan verbs of <c>clans.c</c>: the two channels and the four pieces of administration.
/// </summary>
/// <remarks>
/// Row 2 of <see cref="ClanTable"/> is the only clan that is neither independent nor the
/// clanless row, so it is the clan every membership test uses. Row 1 is the loner, which the
/// talk channel refuses and the leader command refuses to promote.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ClanCommandTests
{
    private const int TestClan = 2;
    private const int LonerClan = 1;

    [Fact]
    public void ClanTalk_RefusesAClanlessCharacter()
    {
        MudWorld world = World(out Character ch, out _);

        Assert.Contains("You aren't in a clan.", Run(world, ch, "clan hello"));
    }

    [Fact]
    public void ClanTalk_RefusesALoner()
    {
        MudWorld world = World(out Character ch, out _);

        ch.Clan = LonerClan;

        Assert.Contains("You aren't in a clan.", Run(world, ch, "clan hello"));
    }

    [Fact]
    public void ClanTalk_TogglesTheChannel()
    {
        MudWorld world = World(out Character ch, out _);

        ch.Clan = TestClan;

        Assert.Contains("Clan channel is now OFF.", Run(world, ch, "clan"));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.NoClan));

        Assert.Contains("Clan channel is now ON.", Run(world, ch, "clan"));
        Assert.Equal(0UL, (ulong)(ch.Comm & CommFlags.NoClan));
    }

    [Fact]
    public void ClanTalk_ReachesClanmatesAndNobodyElse()
    {
        MudWorld world = World(out Character ch, out Character mate);
        Character outsider = Player(world, "Outsider");

        ch.Clan = TestClan;
        mate.Clan = TestClan;
        outsider.Clan = 3;

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink), "clan rally at the gate");

        Assert.Contains("You clan '{Frally at the gate{x'", sink.TextFor(ch));
        Assert.Contains("clans '{Frally at the gate{x'", sink.TextFor(mate));
        Assert.Equal(string.Empty, sink.TextFor(outsider));
    }

    [Fact]
    public void ClanTalk_SkipsASilencedClanmate()
    {
        MudWorld world = World(out Character ch, out Character mate);

        ch.Clan = TestClan;
        mate.Clan = TestClan;
        mate.Comm |= CommFlags.NoClan;

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink), "clan hello");

        Assert.Equal(string.Empty, sink.TextFor(mate));
    }

    [Fact]
    public void ClanTalk_RefusesARevokedChannel()
    {
        MudWorld world = World(out Character ch, out _);

        ch.Clan = TestClan;
        ch.Comm |= CommFlags.NoChannels;

        Assert.Contains(
            "The gods have revoked your channel priviliges.",
            Run(world, ch, "clan hello"));
    }

    [Fact]
    public void ClanTalk_ListPrintsTheFrameAndNothingElse()
    {
        MudWorld world = World(out Character ch, out _);

        ch.Clan = TestClan;

        string text = Run(world, ch, "clan list");

        // Every row of the source's clan_table has an extended name of "Unused", and
        // do_clanlist skips a row on exactly that string, so the list is the frame alone.
        Assert.Contains("* = Pkill Clans    {M = Non-Pkill Clans", text);
        Assert.Contains("-----", text);
        Assert.DoesNotContain("Members:", text);
    }

    [Fact]
    public void ClanGossip_RefusesAClanlessMortal()
    {
        MudWorld world = World(out Character ch, out _);

        Assert.Contains("You are not in a clan!", Run(world, ch, "cgossip hello"));
    }

    [Fact]
    public void ClanGossip_ReachesClanmatesAndImmortals()
    {
        MudWorld world = World(out Character ch, out Character mate);
        Character immortal = CommandFixtures.CreatePlayer(world, "Wizard", RoomOf(world), level: 110);
        Character clanless = Player(world, "Outsider");

        ch.Clan = TestClan;
        mate.Clan = 3;

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink), "cgossip the hall is open");

        // The gossip channel is for every clan at once, so a member of another clan hears it
        // and only a clanless mortal does not.
        Assert.Contains("You cgossip '{Ethe hall is open{x'", sink.TextFor(ch));
        Assert.Contains("cgossips '{Ethe hall is open{x'", sink.TextFor(mate));
        Assert.Contains("cgossips '{Ethe hall is open{x'", sink.TextFor(immortal));
        Assert.Equal(string.Empty, sink.TextFor(clanless));
    }

    [Fact]
    public void ClanGossip_TogglesTheChannelAndCostsLag()
    {
        MudWorld world = World(out Character ch, out _);

        ch.Clan = TestClan;

        Assert.Contains("Clan gossip channel is now OFF.", Run(world, ch, "cgossip"));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.NoCGossip));
        Assert.Equal(Comm.ChannelWait(ch.Level), ch.Wait);
    }

    [Fact]
    public void ClanGossip_ScreensTheTwoWords()
    {
        MudWorld world = World(out Character ch, out _);

        ch.Clan = TestClan;

        Assert.Contains(
            "Don't let the IMM's catch you talking like that!",
            Run(world, ch, "cgossip that is shit"));
    }

    [Fact]
    public void ClanGossip_RefusesAQuietSpeaker()
    {
        MudWorld world = World(out Character ch, out _);

        ch.Clan = TestClan;
        ch.Comm |= CommFlags.Quiet;

        Assert.Contains("You must turn off quiet mode first.", Run(world, ch, "cgossip hello"));
    }

    [Fact]
    public void ClanLead_PromotesAndDemotes()
    {
        MudWorld world = World(out Character immortal, out Character mate);

        immortal.Level = 110;
        mate.Clan = TestClan;

        Assert.Contains("They are now leader of clan Example.", Run(world, immortal, "clead Tester"));
        Assert.Equal(TestClan, mate.Clead);

        Assert.Contains("They are no longer leader of clan Example.", Run(world, immortal, "clead Tester"));
        Assert.Equal(0, mate.Clead);
    }

    [Fact]
    public void ClanLead_RefusesAClanlessCharacter()
    {
        MudWorld world = World(out Character immortal, out _);

        immortal.Level = 110;

        Assert.Contains("This person is not in a clan.", Run(world, immortal, "clead Tester"));
    }

    [Fact]
    public void ClanLead_RefusesALoner()
    {
        MudWorld world = World(out Character immortal, out Character mate);

        immortal.Level = 110;
        mate.Clan = LonerClan;

        Assert.Contains("This person is a loner.", Run(world, immortal, "clead Tester"));
    }

    [Fact]
    public void Guild_SetsAndClearsMembership()
    {
        MudWorld world = World(out Character immortal, out Character mate);

        immortal.Level = 110;

        Assert.Contains("They are now a member of clan Example.", Run(world, immortal, "guild Tester example"));
        Assert.Equal(TestClan, mate.Clan);

        Assert.Contains("They are now clanless.", Run(world, immortal, "guild Tester none"));
        Assert.Equal(0, mate.Clan);
        Assert.Equal(0, mate.Clead);
    }

    [Fact]
    public void Guild_RefusesAnUnknownClan()
    {
        MudWorld world = World(out Character immortal, out _);

        immortal.Level = 110;

        Assert.Contains("No such clan exists.", Run(world, immortal, "guild Tester nowhere"));
    }

    [Fact]
    public void Guild_RefusesABannedPlayerForAPkillClan()
    {
        MudWorld world = World(out Character immortal, out Character mate);

        immortal.Level = 110;
        mate.Act |= (ActFlags)PlayerFlags.NoClan;

        Assert.Contains(
            "This player is banned from pkill clans.",
            Run(world, immortal, "guild Tester loner"));
    }

    [Fact]
    public void Member_InvitesAndThePlayerAccepts()
    {
        MudWorld world = World(out Character leader, out Character recruit);

        leader.Clan = TestClan;
        leader.Clead = TestClan;
        recruit.Level = 30;

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(leader, world, sink), "member Tester");

        Assert.Equal(TestClan, recruit.Invited);
        Assert.Contains("has been invited to join your clan.", sink.TextFor(leader));
        Assert.Contains("You have been invited to join clan", sink.TextFor(recruit));

        new Interpreter().Execute(new CommandContext(recruit, world, sink), "member accept");

        Assert.Equal(TestClan, recruit.Clan);
        Assert.Equal(0, recruit.Invited);
    }

    [Fact]
    public void Member_DenyDropsTheInvitation()
    {
        MudWorld world = World(out Character recruit, out _);

        recruit.Invited = TestClan;

        Assert.Contains("You turn down the invitation.", Run(world, recruit, "member deny"));
        Assert.Equal(0, recruit.Invited);
        Assert.Equal(0, recruit.Clan);
    }

    [Fact]
    public void Member_RefusesAnInvitationBelowTheLevelFloor()
    {
        MudWorld world = World(out Character leader, out Character recruit);

        leader.Clan = TestClan;
        leader.Clead = TestClan;
        recruit.Level = 20;
        recruit.Class = 0;

        Assert.Contains("They must be between levels 25 -> 70.", Run(world, leader, "member Tester"));
    }

    [Fact]
    public void Member_UsesTheLowerFloorForTheHigherTierClasses()
    {
        MudWorld world = World(out Character leader, out Character recruit);

        leader.Clan = TestClan;
        leader.Clead = TestClan;
        recruit.Level = 10;
        recruit.Class = Levels.TierClassMinimum;

        Assert.Contains("They must be between levels 15 -> 70.", Run(world, leader, "member Tester"));
    }

    [Fact]
    public void Member_ExpelsAMemberButNotALeader()
    {
        MudWorld world = World(out Character leader, out Character mate);

        leader.Clan = TestClan;
        leader.Clead = TestClan;
        mate.Clan = TestClan;

        Assert.Contains("They are now clanless.", Run(world, leader, "member Tester"));
        Assert.Equal(0, mate.Clan);

        mate.Clan = TestClan;
        mate.Clead = TestClan;

        Assert.Contains("You can't kick out another clan leader.", Run(world, leader, "member Tester"));
        Assert.Equal(TestClan, mate.Clan);
    }

    [Fact]
    public void Member_RefusesAMemberOfAnotherClan()
    {
        MudWorld world = World(out Character leader, out Character mate);

        leader.Clan = TestClan;
        leader.Clead = TestClan;
        mate.Clan = 3;

        Assert.Contains("They are in another clan already.", Run(world, leader, "member Tester"));
    }

    [Fact]
    public void Member_RefusesAClanMemberWhoDoesNotLead()
    {
        MudWorld world = World(out Character mate, out _);

        mate.Clan = TestClan;

        Assert.Contains("You are not a clan leader.", Run(world, mate, "member Tester"));
    }

    [Fact]
    public void Member_RefusesACharacterWithNoInvitation()
    {
        MudWorld world = World(out Character ch, out _);

        Assert.Contains("You have not been invited to join a clan.", Run(world, ch, "member accept"));
    }

    [Fact]
    public void NoClan_BansAndUnbansAndSaves()
    {
        MudWorld world = World(out Character immortal, out Character mate);

        immortal.Level = 110;
        mate.Clan = TestClan;
        mate.Clead = TestClan;

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(immortal, world, sink), "noclan Tester");

        Assert.NotEqual(0UL, (ulong)(mate.Act & (ActFlags)PlayerFlags.NoClan));
        Assert.Equal(0, mate.Clan);
        Assert.Equal(0, mate.Clead);
        Assert.Contains(mate, sink.SavedCharacters);

        new Interpreter().Execute(new CommandContext(immortal, world, sink), "noclan Tester");

        Assert.Equal(0UL, (ulong)(mate.Act & (ActFlags)PlayerFlags.NoClan));
        Assert.Contains("NOCLAN removed.", sink.TextFor(immortal));
    }

    [Fact]
    public void NoClan_RefusesAnEqualTrust()
    {
        MudWorld world = World(out Character ch, out Character mate);

        ch.Level = 110;
        mate.Level = 110;

        Assert.Contains("You failed.", Run(world, ch, "noclan Tester"));
        Assert.Equal(0UL, (ulong)(mate.Act & (ActFlags)PlayerFlags.NoClan));
    }

    [Fact]
    public void Wear_ZapsAClanPieceForAnOutsider()
    {
        MudWorld world = World(out Character ch, out _);
        GameObject relic = Item(world, clan: TestClan);

        ch.Clan = 3;
        ch.AddCarried(relic);

        string text = Run(world, ch, "wear relic");

        Assert.Contains("zapped", text);
        Assert.Equal(WearSlots.None, relic.WearLoc);
        Assert.Same(RoomOf(world), relic.InRoom);
    }

    [Fact]
    public void Wear_AllowsAClanPieceForAMember()
    {
        MudWorld world = World(out Character ch, out _);
        GameObject relic = Item(world, clan: TestClan);

        ch.Clan = TestClan;
        ch.AddCarried(relic);

        CommandFixtures.Run(world, ch, "wear relic");

        Assert.Equal(WearSlots.Body, relic.WearLoc);
    }

    [Fact]
    public void Wear_ZapsAPieceThatHatesTheWearersAlignment()
    {
        MudWorld world = World(out Character ch, out _);
        GameObject relic = Item(world, clan: 0);

        relic.ExtraFlags |= ExtraFlags.AntiGood;
        ch.Alignment = 1000;
        ch.AddCarried(relic);

        Assert.Contains("zapped", Run(world, ch, "wear relic"));
        Assert.Equal(WearSlots.None, relic.WearLoc);
    }

    [Fact]
    public void Wear_LetsAnImmortalWearAnything()
    {
        MudWorld world = World(out Character ch, out _);
        GameObject relic = Item(world, clan: TestClan);

        ch.Level = 110;
        ch.Alignment = 1000;
        relic.ExtraFlags |= ExtraFlags.AntiGood;
        ch.AddCarried(relic);

        CommandFixtures.Run(world, ch, "wear relic");

        Assert.Equal(WearSlots.Body, relic.WearLoc);
    }

    [Fact]
    public void Save_RoundTripsTheClanFields()
    {
        MudWorld world = World(out Character ch, out _);

        ch.Clan = TestClan;
        ch.Clead = TestClan;
        ch.Invited = LonerClan;

        CharacterSaveData save = CharacterSaveData.FromCharacter(ch, DateTimeOffset.UnixEpoch);
        Character restored = new(99, "placeholder");

        save.ApplyTo(restored);

        Assert.Equal(TestClan, restored.Clan);
        Assert.Equal(TestClan, restored.Clead);
        Assert.Equal(LonerClan, restored.Invited);
    }

    [Fact]
    public void Who_FiltersByClanNameAndByMembership()
    {
        MudWorld world = World(out Character ch, out Character mate);
        Character loner = Player(world, "Loner");

        ch.Clan = TestClan;
        mate.Clan = 3;
        loner.Clan = LonerClan;

        string named = Run(world, ch, "who example");
        Assert.Contains("Caster", named);

        string members = Run(world, ch, "who clan");
        Assert.Contains("Caster", members);
        Assert.Contains("Tester", members);
        Assert.Contains("Loner", members);

        string clanless = Run(world, Player(world, "Nobody"), "who clan");
        Assert.DoesNotContain("Nobody", clanless);
    }

    private static MudWorld World(out Character ch, out Character mate)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        ch = CommandFixtures.CreatePlayer(world, "Caster", RoomOf(world));
        mate = CommandFixtures.CreatePlayer(world, "Tester", RoomOf(world));

        return world;
    }

    private static Room RoomOf(MudWorld world) => world.GetRoom(3001)!;

    private static Character Player(MudWorld world, string name) =>
        CommandFixtures.CreatePlayer(world, name, RoomOf(world));

    private static GameObject Item(MudWorld world, int clan)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 3400,
            Name = "relic",
            ShortDescription = "a clan relic",
            Description = "",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
            Level = 1,
            Clan = clan,
            Value = [1, 1, 1, 1, 0],
        })
        {
            Level = 1,
        };

        world.AddGameObject(item);
        return item;
    }

    private static string Run(MudWorld world, Character ch, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink), line);
        return sink.Text;
    }
}
