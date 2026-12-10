using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Serialization;

namespace RotMud.Tests.Unit;

/// <summary>
/// The record verbs of milestone 2.67: <c>trust</c>, <c>squire</c>, <c>knight</c>,
/// <c>dupe</c>, <c>finger</c>, <c>wizlist</c>, and <c>randclan</c>.
/// </summary>
/// <remarks>
/// The four rows that sit at level 110 need a level 110 speaker, because the interpreter
/// answers <c>Huh?</c> below the row's gate. <c>squire</c> and <c>knight</c> also need
/// <c>PLR_KEY</c>, which is the switch the source uses instead of a trust check.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class StaffRecordCommandTests
{
    private static readonly string[] SingleSecondDupe = ["Second"];
    private static readonly string[] SingleVictimQuery = ["victim"];

    // ----------------------------------------------------------------- trust

    [Fact]
    public void Trust_ParksTheValueOnTheTarget()
    {
        Fixture f = Setup();
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);

        string output = f.Run("trust Victim 108");

        Assert.Equal(108, victim.Trust);
        Assert.Equal("", output);
    }

    [Fact]
    public void Trust_ResetsToZero()
    {
        Fixture f = Setup();
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);
        victim.Trust = 95;

        Assert.Equal("", f.Run("trust Victim 0"));
        Assert.Equal(0, victim.Trust);
    }

    [Fact]
    public void Trust_RefusesAMalformedLevel()
    {
        Fixture f = Setup();

        Assert.Equal(StaffRecordCommands.TrustSyntaxLine, f.Run("trust Actor twelve").Trim());
        Assert.Equal(StaffRecordCommands.TrustSyntaxLine, f.Run("trust Actor 12x").Trim());
        Assert.Equal(StaffRecordCommands.TrustSyntaxLine, f.Run("trust").Trim());
    }

    [Fact]
    public void Trust_RefusesAnUnknownNameAndAnOutOfRangeLevel()
    {
        Fixture f = Setup();

        Assert.Equal(StaffRecordCommands.TheyArentHereLine, f.Run("trust Nobody 50").Trim());
        Assert.Equal(StaffRecordCommands.TrustRangeLine, f.Run("trust Actor 111").Trim());
        Assert.Equal(StaffRecordCommands.TrustRangeLine, f.Run("trust Actor -1").Trim());
    }

    [Fact]
    public void Trust_RefusesMoreThanTheSpeakersOwnTrust()
    {
        // The row itself sits at level 110, so this refusal is unreachable through the
        // table: a 110 speaker always outranks the 110 maximum. The handler is called
        // directly, which is the only way the branch can run.
        Fixture f = Setup(level: 105);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);
        CommandContext context = f.Context();

        StaffRecordCommands.Trust(context, "Victim 108");

        Assert.Equal(0, victim.Trust);
        Assert.Contains(StaffRecordCommands.TrustCeilingLine, f.Sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Trust_AcceptsAMobileTarget()
    {
        // do_trust has no NPC refusal, unlike the rest of the ladder.
        Fixture f = Setup();
        Character mobile = CommandFixtures.CreateMobile(f.World, "guard", "A guard stands here.", f.Room);

        f.Run("trust guard 60");

        Assert.Equal(60, mobile.Trust);
    }

    // -------------------------------------------------------- squire, knight

    [Fact]
    public void Squire_RefusesWithoutTheKeyBit()
    {
        Fixture f = Setup();
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);

        Assert.Equal(StaffRecordCommands.KeyRequiredLine, f.Run("squire Victim").Trim());
        Assert.Equal(10, victim.Level);
    }

    [Fact]
    public void Squire_RaisesToTheImmortalLevel()
    {
        Fixture f = Setup();
        f.GiveKey();

        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 100);

        string output = f.Run("squire Victim");

        Assert.Equal(Levels.Immortal, victim.Level);
        Assert.Equal(0, victim.Trust);
        Assert.Equal(2, CountOf(f.Sink.TextFor(victim), StaffRecordCommands.RaiseLine));
        Assert.Contains("Squire's Faith", output, StringComparison.Ordinal);
        Assert.Contains(victim, f.Sink.SavedCharacters);
        Assert.Equal(Levels.Immortal, Assert.Single(f.World.Wizards.Entries).Level);
    }

    [Fact]
    public void Knight_RaisesToTheKnightLevel()
    {
        Fixture f = Setup();
        f.GiveKey();

        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 100);

        f.Run("knight Victim");

        Assert.Equal(Levels.Knight, victim.Level);
        Assert.Equal(Levels.Knight, Assert.Single(f.World.Wizards.Entries).Level);
    }

    [Fact]
    public void Squire_IsSilentForATargetAlreadyAtTheLevel()
    {
        Fixture f = Setup();
        f.GiveKey();

        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: Levels.Immortal);

        Assert.Equal("", f.Run("squire Victim"));
        Assert.Equal(Levels.Immortal, victim.Level);
        Assert.Empty(f.World.Wizards.Entries);
    }

    [Fact]
    public void Squire_RefusesAMobileAndACrossRoomTarget()
    {
        Fixture f = Setup();
        f.GiveKey();

        CommandFixtures.CreateMobile(f.World, "guard", "A guard stands here.", f.Room);

        Assert.Equal(StaffRecordCommands.NotOnNpcsLine, f.Run("squire guard").Trim());

        Room elsewhere = f.World.GetRoom(3502)!;
        Character far = CommandFixtures.CreatePlayer(f.World, "Far", elsewhere, level: 10);

        Assert.Equal(StaffRecordCommands.TheyArentHereLine, f.Run("squire Far").Trim());
        Assert.Equal(10, far.Level);
    }

    [Fact]
    public void Squire_RefusesABareArgument()
    {
        Fixture f = Setup();
        f.GiveKey();

        Assert.Equal(StaffRecordCommands.SquireSyntaxLine, f.Run("squire").Trim());
        Assert.Equal(StaffRecordCommands.KnightSyntaxLine, f.Run("knight").Trim());
    }

    // ------------------------------------------------------------------ dupe

    [Fact]
    public void Dupe_AddsListsAndRemoves()
    {
        Fixture f = Setup();
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);

        Assert.Equal(StaffRecordCommands.DupeNoneLine, f.Run("dupe Victim").Trim());

        f.Run("dupe Victim Second");

        Assert.Equal(SingleSecondDupe, victim.Dupes);
        Assert.Contains("Victim now has the dupe Second set.", f.Sink.Text, StringComparison.Ordinal);

        Assert.Contains(StaffRecordCommands.DupeListHeaderLine, f.Run("dupe Victim"), StringComparison.Ordinal);
        Assert.Contains("    Second", f.Sink.Text, StringComparison.Ordinal);

        Assert.Contains(StaffRecordCommands.DupeRemovedLine, f.Run("dupe Victim second"), StringComparison.Ordinal);
        Assert.Empty(victim.Dupes);
    }

    [Fact]
    public void Dupe_RefusesAFullList()
    {
        Fixture f = Setup();
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);

        for (int index = 0; index < PlayerLimits.MaxDupes; index++)
        {
            victim.Dupes.Add("Alt" + index);
        }

        Assert.Equal(StaffRecordCommands.DupeLimitLine, f.Run("dupe Victim One").Trim());
        Assert.Equal(PlayerLimits.MaxDupes, victim.Dupes.Count);
    }

    [Fact]
    public void Dupe_RefusesAPeerTheWayTheLadderDoes()
    {
        Fixture f = Setup(level: 109);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 109);

        Assert.Equal(StaffRecordCommands.FailedLine, f.Run("dupe Victim Second").Trim());
        Assert.Empty(victim.Dupes);
    }

    [Fact]
    public void Dupe_RefusesAMobileAndAnEmptyArgument()
    {
        Fixture f = Setup();
        CommandFixtures.CreateMobile(f.World, "guard", "A guard stands here.", f.Room);

        Assert.Equal(StaffRecordCommands.DupeWhomLine, f.Run("dupe").Trim());
        Assert.Equal(StaffRecordCommands.NotOnNpcsLine, f.Run("dupe guard Second").Trim());
        Assert.Equal(StaffRecordCommands.DupeArentHereLine, f.Run("dupe Nobody Second").Trim());
    }

    // ---------------------------------------------------------------- finger

    [Fact]
    public void Finger_ReportsAPlayerWhoIsConnected()
    {
        Fixture f = Setup();
        CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);

        Assert.Equal("Victim is on right now!", f.Run("finger Victim").Trim());
    }

    [Fact]
    public void Finger_ReportsTheStoredRecord()
    {
        Fixture f = Setup();
        f.Archive.Records["victim"] = new PlayerRecord(
            42,
            new DateTimeOffset(2026, 10, 30, 12, 34, 56, TimeSpan.Zero));

        string output = f.Run("finger Victim");

        Assert.Equal("Victim last logged off on Fri Oct 30 12:34:56 2026", output.Trim());
        Assert.Equal(SingleVictimQuery, f.Archive.Queries);
    }

    [Fact]
    public void Finger_RefusesAnUnknownName()
    {
        Fixture f = Setup();

        Assert.Equal(StaffRecordCommands.FingerMissingLine, f.Run("finger Nobody").Trim());
        Assert.Equal(StaffRecordCommands.FingerWhomLine, f.Run("finger").Trim());
    }

    [Fact]
    public void Finger_RefusesARecordThatOutranksTheReader()
    {
        Fixture f = Setup(level: 50);
        f.Archive.Records["victim"] = new PlayerRecord(
            105,
            new DateTimeOffset(2026, 10, 30, 12, 34, 56, TimeSpan.Zero));

        Assert.Equal(StaffRecordCommands.FingerRankLine, f.Run("finger Victim").Trim());
    }

    [Fact]
    public void Finger_AnswersAsIfTheStoreWereEmptyWithoutAnArchive()
    {
        // The REPL and every other context built without a store land here.
        Fixture f = Setup();
        CommandContext bare = new(f.Actor, f.World, f.Sink);

        StaffRecordCommands.Finger(bare, "Victim");

        Assert.Contains(StaffRecordCommands.FingerMissingLine, f.Sink.Text, StringComparison.Ordinal);
    }

    // --------------------------------------------------------------- wizlist

    [Fact]
    public void WizList_ReportsAnEmptyRoster()
    {
        Fixture f = Setup();

        Assert.Equal(StaffRecordCommands.WizListEmptyLine, f.Run("wizlist").Trim());
    }

    [Fact]
    public void WizList_PrintsTheBanner()
    {
        Fixture f = Setup();
        f.World.Wizards.Add("Zephyr", 108);

        string output = f.Run("wizlist");

        Assert.Contains(StaffRecordCommands.WizListTitle, output, StringComparison.Ordinal);
        Assert.Contains("[108]", output, StringComparison.Ordinal);
        Assert.Contains(WizList.TitleOf(108), output, StringComparison.Ordinal);
        Assert.Contains("Zephyr", output, StringComparison.Ordinal);
    }

    [Fact]
    public void WizList_AddsAndRemovesAtTheTopLevel()
    {
        Fixture f = Setup();

        // A successful add says nothing, the way change_wizlist returns silently.
        Assert.Equal("", f.Run("wizlist add 108 Zephyr"));
        Assert.Equal(new WizEntry("Zephyr", 108), Assert.Single(f.World.Wizards.Entries));
        Assert.Equal(1, f.Sink.WizardSaves);
    }

    [Fact]
    public void WizList_DeleteRemovesAndQueuesTheWrite()
    {
        Fixture f = Setup();
        f.World.Wizards.Add("Zephyr", 108);

        f.Run("wizlist delete Zephyr");

        Assert.Empty(f.World.Wizards.Entries);
        Assert.Equal(1, f.Sink.WizardSaves);
    }

    [Fact]
    public void WizList_RefusesABadLevelAndAnUnknownVerb()
    {
        Fixture f = Setup();

        Assert.Contains(StaffRecordCommands.WizListSyntaxLine, f.Run("wizlist add 101 Low"), StringComparison.Ordinal);
        Assert.Contains(StaffRecordCommands.WizListAddUsageLine, f.Sink.Text, StringComparison.Ordinal);
        Assert.Contains(StaffRecordCommands.WizListDeleteSyntaxLine, f.Run("wizlist delete"), StringComparison.Ordinal);
        Assert.Contains(StaffRecordCommands.WizListDeleteUsageLine, f.Run("wizlist nonsense"), StringComparison.Ordinal);
    }

    [Fact]
    public void WizList_GatesTheEditorsOnARawLevelOfMaxLevel()
    {
        Fixture f = Setup(level: 109);
        f.World.Wizards.Add("Zephyr", 108);

        // Below 110 the argument is ignored and the banner prints instead.
        string output = f.Run("wizlist add 108 Newcomer");

        Assert.Contains(StaffRecordCommands.WizListTitle, output, StringComparison.Ordinal);
        Assert.Equal("Zephyr", Assert.Single(f.World.Wizards.Entries).Name);
    }

    // -------------------------------------------------------------- randclan

    [Fact]
    public void RandClan_ReportsThatTheEntrancesMoved()
    {
        Fixture f = Setup();

        Assert.Equal(StaffRecordCommands.RandClanLine, f.Run("randclan").Trim());
    }

    [Fact]
    public void RandClan_HasNothingToMoveInTheShippedClanTable()
    {
        // randomize_entrances skips every row whose entrance is the altar, and all fifteen
        // rows of clan_table are the altar. If this ever fails, the portal shuffle has to be
        // written before randclan can be called faithful.
        for (int clan = 0; clan < ClanTable.Count; clan++)
        {
            Assert.Equal(ClanTable.AltarVnum, ClanTable.At(clan).Entrance);
        }
    }

    [Fact]
    public void WizList_TitlesCoverEveryLevelInTheBanner()
    {
        for (int level = WizList.LowestLevel; level <= Levels.Implementor; level++)
        {
            Assert.NotEmpty(WizList.TitleOf(level));
        }

        Assert.Equal("", WizList.TitleOf(Levels.Hero));
        Assert.Equal("", WizList.TitleOf(Levels.Implementor + 1));
    }

    private static int CountOf(string text, string needle)
    {
        int count = 0;
        int index = text.IndexOf(needle, StringComparison.Ordinal);

        while (index >= 0)
        {
            count++;
            index = text.IndexOf(needle, index + needle.Length, StringComparison.Ordinal);
        }

        return count;
    }

    private static Fixture Setup(int level = 110)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3501),
            CommandFixtures.CreateRoomData(3502));

        Character actor = CommandFixtures.CreatePlayer(world, "Actor", world.GetRoom(3501)!, level);

        return new Fixture(world, actor, world.GetRoom(3501)!);
    }

    private sealed class FakeArchive : ICharacterArchive
    {
        public Dictionary<string, PlayerRecord> Records { get; } = new(StringComparer.Ordinal);

        public List<string> Queries { get; } = [];

        public void LoadRecord(ReadOnlySpan<char> nameNormalized, Action<PlayerRecord?> reply)
        {
            string key = nameNormalized.ToString();

            Queries.Add(key);
            reply(Records.TryGetValue(key, out PlayerRecord record) ? record : null);
        }
    }

    // ----------------------------------------------------------------- wedpost

    [Fact]
    public void Wedpost_GivesTheRightToPost()
    {
        Fixture f = Setup();
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);

        string output = f.Run("wedpost Victim");

        Assert.True(victim.Wedpost);
        Assert.Equal("They are now allowed to post wedding announcements.", output.Trim());
    }

    [Fact]
    public void Wedpost_TakesTheRightAwayAgain()
    {
        Fixture f = Setup();
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);
        victim.Wedpost = true;

        string output = f.Run("wedpost Victim");

        Assert.False(victim.Wedpost);
        Assert.Equal("They are no longer allowed to post wedding announcements.", output.Trim());
    }

    [Fact]
    public void Wedpost_WithoutAName_ShowsSyntax()
    {
        Fixture f = Setup();

        Assert.Equal("Syntax: wedpost <char>", f.Run("wedpost").Trim());
    }

    [Fact]
    public void Wedpost_ForAnAbsentPlayer_SaysSo()
    {
        Fixture f = Setup();

        Assert.Equal("They aren't playing.", f.Run("wedpost Nobody").Trim());
    }

    [Fact]
    public void Wedpost_IsNotPersisted()
    {
        Fixture f = Setup();
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Room, level: 10);
        victim.Wedpost = true;

        Character copy = new(victim.Id + 1, victim.Name);
        CharacterSaveData.FromCharacter(victim, DateTimeOffset.UnixEpoch).ApplyTo(copy);

        // fwrite_char never writes wedpost, so the right lapses on the next login.
        Assert.False(copy.Wedpost);
    }

    private sealed class Fixture(MudWorld world, Character actor, Room room)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Room Room { get; } = room;

        public RecordingSink Sink { get; } = new();

        public FakeArchive Archive { get; } = new();

        public void GiveKey() => Actor.Act |= (ActFlags)PlayerFlags.Key;

        public CommandContext Context() =>
            new(Actor, World, Sink, new Random(11), archive: Archive);

        public string Run(string line)
        {
            int before = Sink.Writes.Count;

            new Interpreter().Execute(Context(), line);

            return string.Concat(Sink.Writes
                .Skip(before)
                .Where(write => ReferenceEquals(write.Target, Actor))
                .Select(write => write.Line ? write.Text + "\n" : write.Text));
        }
    }
}
