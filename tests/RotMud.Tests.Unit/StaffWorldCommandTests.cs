using System.Globalization;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// The world manipulation verbs of milestone 2.68: <c>load</c>, <c>purge</c>, <c>clone</c>,
/// <c>restore</c>, <c>vnum</c>, <c>pack</c>, <c>wipe</c>, <c>transfer</c>, <c>teleport</c>,
/// <c>gset</c>, <c>poofin</c>, and <c>poofout</c>.
/// </summary>
/// <remarks>
/// Each row carries its own level gate, so the speaker is built at the level the row asks
/// for: 104 for <c>load</c>, <c>clone</c>, and the two transports, 102 for <c>purge</c>,
/// <c>vnum</c>, <c>gset</c>, and the poofs, 106 for <c>restore</c>, 109 for <c>wipe</c>, and
/// 101 for <c>pack</c>, which needs a hero level to clear its tier.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class StaffWorldCommandTests
{
    private const int Here = 3501;
    private const int Elsewhere = 3502;
    private const int Solitary = 3503;
    private const int GuardVnum = 3601;
    private const int WardenVnum = 3602;
    private const int SwordVnum = 3620;
    private const int BoulderVnum = 3621;
    private const int ExitVnum = 3622;
    private const int PouchVnum = 3623;
    private const int GemVnum = 3624;
    private const int BuiltSwordVnum = 3625;

    // ------------------------------------------------------------------ load

    [Fact]
    public void Load_MobSpawnsThePrototype()
    {
        Fixture f = Setup(level: 104);

        Assert.Equal(StaffWorldCommands.OkLine, f.Run("load mob 3601").Trim());

        Character spawned = Assert.Single(Occupants(f.Here), person => person.IsNpc);
        Assert.Equal("a town guard", spawned.ShortDescription);
        Assert.Contains(spawned, f.World.Characters);
    }

    [Fact]
    public void Load_MobRefusesAnUnknownVnumAndANonNumber()
    {
        Fixture f = Setup(level: 104);

        Assert.Equal("No mob has that vnum.", f.Run("load mob 9999").Trim());
        Assert.Equal("Syntax: load mob <vnum>.", f.Run("load mob guard").Trim());
    }

    [Fact]
    public void Load_ObjCarriesTheTakeableAndDropsTheRest()
    {
        Fixture f = Setup(level: 104);

        f.Run("load obj 3620");
        f.Run("load obj 3621");

        Assert.Contains(Carried(f.Actor), item => item.Vnum == SwordVnum);
        Assert.Contains(Contents(f.Here), item => item.Vnum == BoulderVnum);
        Assert.DoesNotContain(Carried(f.Actor), item => item.Vnum == BoulderVnum);
    }

    [Fact]
    public void Load_ObjRefusesAnExitObject()
    {
        Fixture f = Setup(level: 104);

        Assert.Equal("You cannot load an exit object.", f.Run("load obj 3622").Trim());
        Assert.Empty(Contents(f.Here));
    }

    [Fact]
    public void Load_ObjRefusesALevelAboveTheSpeakersTrust()
    {
        Fixture f = Setup(level: 104);

        Assert.Equal(
            "Level must be be between 0 and your level.",
            f.Run("load obj 3620 200").Trim());

        Assert.Empty(Carried(f.Actor));
    }

    [Fact]
    public void Load_ObjIgnoresTheLevelForACopiedPrototype()
    {
        // create_object keeps a new-format prototype's own level (db.c:2335-2338), which is
        // what every record in a shipped area file is.
        Fixture f = Setup(level: 104);

        f.Run("load obj 3620 42");

        GameObject sword = Assert.Single(Carried(f.Actor), item => item.Vnum == SwordVnum);
        Assert.Equal(0, sword.Level);
    }

    [Fact]
    public void Load_ObjHonoursTheLevelForABuilderMadePrototype()
    {
        // oedit_create never sets new_format (olc_act.c:3160-3207), so a builder-made object
        // takes the level typed after the vnum.
        Fixture f = Setup(level: 104);

        f.Run("load obj 3625 42");

        GameObject sword = Assert.Single(Carried(f.Actor), item => item.Vnum == BuiltSwordVnum);
        Assert.Equal(42, sword.Level);
    }

    [Fact]
    public void Load_SyntaxListsVoodooOnlyAtCreator()
    {
        Fixture club = Setup(level: 104);
        Assert.DoesNotContain("voodoo", club.Run("load"), StringComparison.Ordinal);

        Fixture top = Setup(level: 110);
        Assert.Contains("load voodoo <player>", top.Run("load"), StringComparison.Ordinal);
    }

    [Fact]
    public void Load_VoodooNamesTheDollAfterThePlayer()
    {
        Fixture f = Setup(level: 110);
        CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);

        Assert.Equal(StaffWorldCommands.OkLine, f.Run("load voodoo Vict").Trim());

        GameObject doll = Assert.Single(
            Carried(f.Actor),
            item => item.Vnum == ObjectVnums.Voodoo);

        Assert.Equal("a voodoo doll of Victim", doll.ShortDescription);
        Assert.Equal("doll voodoo Victim", doll.Keywords);
    }

    [Fact]
    public void Load_VoodooRefusesAnUnknownPlayer()
    {
        Fixture f = Setup(level: 110);

        Assert.Equal("No one of that name is playing.", f.Run("load voodoo Nobody").Trim());
    }

    // ----------------------------------------------------------------- purge

    [Fact]
    public void Purge_EmptiesTheRoomOfMobilesAndObjects()
    {
        Fixture f = Setup(level: 102);
        f.SpawnMobile(GuardVnum);
        f.Place(Item(PouchVnum, "pouch", "a leather pouch"));

        Assert.Equal(StaffWorldCommands.OkLine, f.Run("purge").Trim());

        Assert.DoesNotContain(Occupants(f.Here), person => person.IsNpc);
        Assert.Empty(Contents(f.Here));
    }

    [Fact]
    public void Purge_KeepsTheFlaggedEntries()
    {
        Fixture f = Setup(level: 102);
        f.SpawnMobile(GuardVnum).Act |= ActFlags.NoPurge;
        f.Place(Item(PouchVnum, "pouch", "a leather pouch")).ExtraFlags |= ExtraFlags.NoPurge;

        f.Run("purge");

        Assert.Single(Occupants(f.Here), person => person.IsNpc);
        Assert.Single(Contents(f.Here));
    }

    [Fact]
    public void Purge_RefusesTheSpeaker()
    {
        Fixture f = Setup(level: 102);

        Assert.Equal(StaffWorldCommands.PurgeSelfLine, f.Run("purge Actor").Trim());
        Assert.Contains(f.Actor, f.World.Characters);
    }

    [Fact]
    public void Purge_RefusesAnOutrankingPlayer()
    {
        Fixture f = Setup(level: 102);
        Character boss = CommandFixtures.CreatePlayer(f.World, "Boss", f.Here, level: 110);

        Assert.Equal(StaffWorldCommands.PurgeRankLine, f.Run("purge Boss").Trim());
        Assert.Equal("Actor tried to purge you!", f.Sink.TextFor(boss).Trim());
        Assert.NotNull(boss.InRoom);
    }

    [Fact]
    public void Purge_RefusesPlayersBelowDeity()
    {
        Fixture f = Setup(level: 106);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);

        Assert.Equal(StaffWorldCommands.PurgePlayerLine, f.Run("purge Victim").Trim());
        Assert.NotNull(victim.InRoom);
    }

    [Fact]
    public void Purge_RemovesAPlayerAtDeity()
    {
        Fixture f = Setup(level: 110);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);
        f.Directory.Sessions.Add(victim);

        f.Run("purge Victim");

        Assert.Null(victim.InRoom);
        Assert.DoesNotContain(victim, f.World.Characters);
        Assert.Contains(victim, f.Sink.SavedCharacters);
        Assert.Contains(victim, f.Sink.ClosedSessions);
    }

    [Fact]
    public void Purge_ReportsAnAbsentVictim()
    {
        Fixture f = Setup(level: 102);

        Assert.Equal(StaffWorldCommands.PurgeArentHereLine, f.Run("purge Nobody").Trim());
    }

    // ----------------------------------------------------------------- clone

    [Fact]
    public void Clone_CopiesAnObjectDownThroughItsContents()
    {
        Fixture f = Setup(level: 104);
        GameObject pouch = f.Carry(Item(PouchVnum, "pouch", "a leather pouch"));
        f.Insert(pouch, Item(GemVnum, "gem red", "a red gem"));

        f.Run("clone object pouch");

        GameObject copy = Assert.Single(
            Carried(f.Actor),
            item => !ReferenceEquals(item, pouch) && item.Vnum == PouchVnum);

        Assert.Single(Contents(copy), item => item.Vnum == GemVnum);
        Assert.Single(Contents(pouch), item => item.Vnum == GemVnum);
    }

    [Fact]
    public void Clone_FindsAnObjectWithoutTheKindWord()
    {
        Fixture f = Setup(level: 104);
        f.Carry(Item(PouchVnum, "pouch", "a leather pouch"));

        f.Run("clone pouch");

        Assert.Equal(2, Carried(f.Actor).Count(item => item.Vnum == PouchVnum));
    }

    [Fact]
    public void Clone_RefusesAnObjectBeyondTheSpeakersRank()
    {
        Fixture f = Setup(level: 104);
        f.Carry(Item(PouchVnum, "pouch", "a leather pouch", level: 106));

        Assert.Equal(
            StaffWorldCommands.NotPowerfulLine,
            f.Run("clone pouch").Trim());

        Assert.Single(Carried(f.Actor));
    }

    [Fact]
    public void Clone_RefusesAnExitObject()
    {
        Fixture f = Setup(level: 104);

        // get_obj_here reaches an exit through the room list; can_see_obj refuses exits, so
        // the carried list never returns one.
        f.Place(Item(ExitVnum, "gate", "a gate", take: false, itemType: ItemTypes.Exit));

        Assert.Equal(StaffWorldCommands.CloneExitLine, f.Run("clone gate").Trim());
    }

    [Fact]
    public void Clone_CopiesAMobile()
    {
        Fixture f = Setup(level: 104);
        f.SpawnMobile(GuardVnum);

        f.Run("clone guard");

        Assert.Equal(2, Occupants(f.Here).Count(person => person.IsNpc));
    }

    [Fact]
    public void Clone_RefusesAMobileBeyondTheLadder()
    {
        Fixture f = Setup(level: 104);
        f.SpawnMobile(WardenVnum);

        Assert.Equal(
            StaffWorldCommands.NotPowerfulLine,
            f.Run("clone warden").Trim());

        Assert.Single(Occupants(f.Here), person => person.IsNpc);
    }

    [Fact]
    public void Clone_RefusesAPlayerSource()
    {
        Fixture f = Setup(level: 104);
        CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);

        Assert.Equal(StaffWorldCommands.CloneMobileOnlyLine, f.Run("clone Victim").Trim());
    }

    [Fact]
    public void Clone_ReportsWhatIsMissingAndWhatIsBare()
    {
        Fixture f = Setup(level: 104);

        Assert.Equal(StaffWorldCommands.CloneWhatLine, f.Run("clone").Trim());
        Assert.Equal(StaffWorldCommands.CloneNotHereLine, f.Run("clone dragon").Trim());
    }

    // --------------------------------------------------------------- restore

    [Fact]
    public void Restore_RefillsThePoolsAndStripsTheAffects()
    {
        Fixture f = Setup(level: 106);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);
        victim.Vitals.MaxHit = 100;
        victim.Vitals.Hit = 5;
        victim.Vitals.MaxMana = 60;
        victim.Vitals.Mana = 0;
        victim.Vitals.MaxMove = 40;
        victim.Vitals.Move = 0;

        int poison = SkillTable.Lookup("poison");
        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = poison,
            Level = 20,
            Duration = 10,
            Location = ApplyLocations.None,
            Modifier = 0,
        });

        Assert.Equal(StaffWorldCommands.OkLine, f.Run("restore Victim").Trim());

        Assert.Equal(100, victim.Vitals.Hit);
        Assert.Equal(60, victim.Vitals.Mana);
        Assert.Equal(40, victim.Vitals.Move);
        Assert.DoesNotContain(victim.Affects, affect => affect.Type == poison);
        Assert.Contains("has restored you", f.Sink.TextFor(victim), StringComparison.Ordinal);
    }

    [Fact]
    public void Restore_RespectsTheNoRestoreFlag()
    {
        Fixture f = Setup(level: 106);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);
        victim.Vitals.MaxHit = 100;
        victim.Vitals.Hit = 5;
        victim.Act |= (ActFlags)PlayerFlags.NoRestore;

        Assert.Equal(StaffWorldCommands.RestoreFailedLine, f.Run("restore Victim").Trim());
        Assert.Equal(5, victim.Vitals.Hit);
        Assert.Contains(
            "attempts to restore you, but fails",
            f.Sink.TextFor(victim),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Restore_RoomHealsEverybody()
    {
        Fixture f = Setup(level: 106);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);

        foreach (Character person in Occupants(f.Here))
        {
            person.Vitals.MaxHit = 100;
            person.Vitals.Hit = 1;
        }

        Assert.Equal(StaffWorldCommands.RoomRestoredLine, f.Run("restore room").Trim());
        Assert.Equal(100, victim.Vitals.Hit);
        Assert.Equal(100, f.Actor.Vitals.Hit);
    }

    [Fact]
    public void Restore_AllNeedsSupreme()
    {
        Fixture club = Setup(level: 106);
        CommandFixtures.CreatePlayer(club.World, "Victim", club.Here, level: 10);

        Assert.Equal(
            StaffWorldCommands.RestoreArentHereLine,
            club.Run("restore all").Trim());

        Fixture top = Setup(level: 110);
        Character patient = CommandFixtures.CreatePlayer(top.World, "Patient", top.Here, level: 10);
        patient.Vitals.MaxHit = 100;
        patient.Vitals.Hit = 1;

        Assert.Equal(StaffWorldCommands.AllRestoredLine, top.Run("restore all").Trim());
        Assert.Equal(100, patient.Vitals.Hit);
    }

    [Fact]
    public void Restore_ReportsAnAbsentVictim()
    {
        Fixture f = Setup(level: 106);

        Assert.Equal(
            StaffWorldCommands.RestoreArentHereLine,
            f.Run("restore Nobody").Trim());
    }

    // ------------------------------------------------------------------ vnum

    [Fact]
    public void Vnum_FindsPrototypesByKeyword()
    {
        Fixture f = Setup();

        Assert.Contains("3601", f.Run("vnum mob guard"), StringComparison.Ordinal);
        Assert.Contains("3620", f.Run("vnum obj sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Vnum_SkillPrintsTheRowAndTheSlot()
    {
        Fixture f = Setup();
        int skill = SkillTable.Lookup("fireball");

        string output = f.Run("vnum skill fireball");

        Assert.Contains(
            skill.ToString(CultureInfo.InvariantCulture),
            output,
            StringComparison.Ordinal);
        Assert.Contains(
            SkillTable.SlotOf(skill).ToString(CultureInfo.InvariantCulture),
            output,
            StringComparison.Ordinal);
        Assert.Contains("'fireball'", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Vnum_AreasListsTheRange()
    {
        Fixture f = Setup();

        string output = f.Run("vnum areas");

        Assert.Contains("Test", output, StringComparison.Ordinal);
        Assert.Contains("3500", output, StringComparison.Ordinal);
        Assert.Contains("3699", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Vnum_ReportsTheMisses()
    {
        Fixture f = Setup();

        Assert.Equal(StaffWorldCommands.NoMobilesLine, f.Run("vnum mob dragon").Trim());
        Assert.Equal(StaffWorldCommands.NoObjectsLine, f.Run("vnum obj dragon").Trim());
        Assert.Equal(StaffWorldCommands.NoSuchSkillLine, f.Run("vnum skill bogus").Trim());
    }

    // ------------------------------------------------------------------ pack

    [Fact]
    public void Pack_HandsOverTheSurvivalKit()
    {
        Fixture f = Setup(level: 101);
        Character newbie = CommandFixtures.CreatePlayer(f.World, "Newbie", f.Here, level: 5);

        Assert.Equal(StaffWorldCommands.OkLine, f.Run("pack Newbie").Trim());

        Assert.Contains(
            Carried(newbie),
            item => item.Vnum == NewbieEquipment.SurvivalPackVnum);
        Assert.Contains(
            "suddenly appears in your inventory",
            f.Sink.TextFor(newbie),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Pack_RefusesSomebodyAtTenthLevel()
    {
        Fixture f = Setup(level: 101);
        CommandFixtures.CreatePlayer(f.World, "Veteran", f.Here, level: 12);

        Assert.Equal(StaffWorldCommands.PackLevelLine, f.Run("pack Veteran").Trim());
    }

    [Fact]
    public void Pack_RefusesASecondPack()
    {
        Fixture f = Setup(level: 101);
        Character newbie = CommandFixtures.CreatePlayer(f.World, "Newbie", f.Here, level: 5);
        f.Give(newbie, NewbieEquipment.SurvivalPackVnum);

        Assert.Equal(StaffWorldCommands.PackHasOneLine, f.Run("pack Newbie").Trim());
    }

    [Fact]
    public void Pack_AsksForAName()
    {
        Fixture f = Setup(level: 101);

        Assert.Equal(StaffWorldCommands.PackWhomLine, f.Run("pack").Trim());
    }

    // ------------------------------------------------------------------ wipe

    [Fact]
    public void Wipe_FlagsTheAccountAndDropsTheSession()
    {
        Fixture f = Setup(level: 109);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);
        f.Directory.Sessions.Add(victim);

        Assert.Contains(StaffWorldCommands.WipeOkLine, f.Run("wipe Victim"), StringComparison.Ordinal);

        Assert.True((victim.Comm & CommFlags.Wiped) != 0);
        Assert.Contains(victim, f.Sink.SavedCharacters);
        Assert.Contains(victim, f.Sink.ClosedSessions);
    }

    [Fact]
    public void Wipe_RefusesAnEqualRank()
    {
        Fixture f = Setup(level: 109);
        Character peer = CommandFixtures.CreatePlayer(f.World, "Peer", f.Here, level: 109);

        Assert.Equal(StaffWorldCommands.WipeFailedLine, f.Run("wipe Peer").Trim());
        Assert.True((peer.Comm & CommFlags.Wiped) == 0);
    }

    [Fact]
    public void Wipe_RefusesAMobileAndABareName()
    {
        Fixture f = Setup(level: 109);
        f.SpawnMobile(GuardVnum);

        Assert.Equal(StaffWorldCommands.WipeWhomLine, f.Run("wipe").Trim());
        Assert.Equal(StaffPunishmentCommands.NotOnNpcsLine, f.Run("wipe guard").Trim());
    }

    // --------------------------------------------------- transfer, teleport

    [Fact]
    public void Transfer_MovesTheVictimToTheNamedRoom()
    {
        Fixture f = Setup(level: 104);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);

        string output = f.Run("transfer Victim 3502");

        Assert.Contains(StaffPunishmentCommands.OkLine, output, StringComparison.Ordinal);
        Assert.Contains("Victim disappears in a mushroom cloud.", output, StringComparison.Ordinal);
        Assert.Same(f.Elsewhere, victim.InRoom);
        Assert.Contains("has transferred you", f.Sink.TextFor(victim), StringComparison.Ordinal);
    }

    [Fact]
    public void Teleport_IsTheSameRowAsTransfer()
    {
        Fixture f = Setup(level: 104);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);

        f.Run("teleport Victim 3502");

        Assert.Same(f.Elsewhere, victim.InRoom);
        Assert.Equal(Handler("transfer"), Handler("teleport"));
    }

    [Fact]
    public void Transfer_WithNoDestinationPullsToTheSpeaker()
    {
        Fixture f = Setup(level: 104);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);
        f.MoveTo(f.Actor, f.Elsewhere);

        f.Run("transfer Victim");

        Assert.Same(f.Elsewhere, victim.InRoom);
    }

    [Fact]
    public void Transfer_RefusesAPrivateRoom()
    {
        Fixture f = Setup(level: 104);
        Character victim = CommandFixtures.CreatePlayer(f.World, "Victim", f.Here, level: 10);
        CommandFixtures.CreatePlayer(f.World, "Hermit", f.Solitary, level: 10);

        Assert.Equal(
            ImmortalTravelCommands.PrivateRoomLine,
            f.Run("transfer Victim 3503").Trim());

        Assert.Same(f.Here, victim.InRoom);
    }

    [Fact]
    public void Transfer_ReportsAnAbsentVictimAndRoom()
    {
        Fixture f = Setup(level: 104);

        Assert.Equal(
            ImmortalTravelCommands.TransferArentHereLine,
            f.Run("transfer Nobody").Trim());
        Assert.Equal(
            ImmortalTravelCommands.NoSuchLocationLine,
            f.Run("transfer Actor 9999").Trim());
    }

    [Fact]
    public void Transfer_AllNeedsCreator()
    {
        Fixture club = Setup(level: 104);
        CommandFixtures.CreatePlayer(club.World, "Victim", club.Here, level: 10);

        Assert.Equal(
            ImmortalTravelCommands.TransferArentHereLine,
            club.Run("transfer all 3502").Trim());

        Fixture top = Setup(level: 109);
        Character one = CommandFixtures.CreatePlayer(top.World, "One", top.Here, level: 10);
        Character two = CommandFixtures.CreatePlayer(top.World, "Two", top.Here, level: 10);

        top.Run("transfer all 3502");

        Assert.Same(top.Elsewhere, one.InRoom);
        Assert.Same(top.Elsewhere, two.InRoom);
    }

    // ------------------------------------------------------ gset, goto, poof

    [Fact]
    public void GSet_RecordsAndClearsThePoint()
    {
        Fixture f = Setup(level: 102);

        Assert.Equal(ImmortalTravelCommands.OkLine, f.Run("gset 3502").Trim());
        Assert.Equal(Elsewhere, f.Actor.GotoPoint);

        Assert.Equal(ImmortalTravelCommands.GotoClearedLine, f.Run("gset").Trim());
        Assert.Equal(0, f.Actor.GotoPoint);
    }

    [Fact]
    public void Goto_WithNoArgumentFallsBackToTheGotoPoint()
    {
        Fixture f = Setup(level: 102);
        f.Run("gset 3502");

        f.Run("goto");

        Assert.Same(f.Elsewhere, f.Actor.InRoom);
    }

    [Fact]
    public void FindObject_CountsTheNewestMatchFirst()
    {
        Fixture f = Setup(level: 104);
        f.World.AddObjectPrototype(Item(3631, "sword long", "a long sword"));

        GameObject older = GameObject.FromPrototype(f.World.GetObjectPrototype(3631)!);
        f.World.AddGameObject(older);
        older.MoveToRoom(f.Elsewhere);

        GameObject newer = GameObject.FromPrototype(f.World.GetObjectPrototype(3631)!);
        f.World.AddGameObject(newer);
        newer.MoveToRoom(f.Solitary);

        CommandContext context = f.Context();

        // object_list is head-linked in the source (db.c:2459), so the newest match is 1.sword.
        Assert.Same(newer, WorldSearch.FindObject(context, "sword"));
        Assert.Same(older, WorldSearch.FindObject(context, "2.sword"));
    }

    [Fact]
    public void FindCharacter_CountsTheNewestMatchFirst()
    {
        Fixture f = Setup(level: 104);
        Character older = CommandFixtures.CreatePlayer(f.World, "guard", f.Elsewhere, level: 1);
        Character newer = CommandFixtures.CreatePlayer(f.World, "guard", f.Solitary, level: 1);

        CommandContext context = f.Context();

        // char_list is head-linked in the source (db.c:2228), so the newest match is 1.guard.
        Assert.Same(newer, WorldSearch.FindCharacter(context, "guard"));
        Assert.Same(older, WorldSearch.FindCharacter(context, "2.guard"));
    }

    [Fact]
    public void FindLocation_CountsTheSecondCharacter()
    {
        Fixture f = Setup(level: 104);
        CommandFixtures.CreatePlayer(f.World, "guard", f.Elsewhere, level: 1);
        CommandFixtures.CreatePlayer(f.World, "guard", f.Solitary, level: 1);
        CommandContext context = f.Context();

        Room? first = ImmortalTravelCommands.FindLocation(context, "guard");
        Room? second = ImmortalTravelCommands.FindLocation(context, "2.guard");

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotSame(first, second);
        Assert.Contains(Occupants(second), person => person.Name == "guard");
    }

    [Fact]
    public void FindLocation_CountsTheSecondObject()
    {
        Fixture f = Setup(level: 104);
        f.World.AddObjectPrototype(new ObjectData
        {
            Vnum = 3630,
            Name = "gate portal",
            ShortDescription = "a shimmering gate",
            Description = "",
            ItemType = ItemTypes.Portal,
            Value = new int[ObjectData.ValueCount],
        });

        foreach (Room room in (Room[])[f.Elsewhere, f.Solitary])
        {
            GameObject gate = GameObject.FromPrototype(f.World.GetObjectPrototype(3630)!);
            f.World.AddGameObject(gate);
            gate.MoveToRoom(room);
        }

        CommandContext context = f.Context();

        Room? first = ImmortalTravelCommands.FindLocation(context, "gate");
        Room? second = ImmortalTravelCommands.FindLocation(context, "2.gate");

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotSame(first, second);
        Assert.Contains(Contents(second), item => item.Vnum == 3630);
    }

    [Fact]
    public void Goto_WithNoPointAsksWhere()
    {
        Fixture f = Setup(level: 102);

        Assert.Equal(ImmortalTravelCommands.GotoWhereLine, f.Run("goto").Trim());
    }

    [Fact]
    public void Goto_PrintsTheDefaultMistLines()
    {
        Fixture f = Setup(level: 102);
        Character stayer = CommandFixtures.CreatePlayer(f.World, "Stayer", f.Here, level: 10);
        Character watcher = CommandFixtures.CreatePlayer(f.World, "Watcher", f.Elsewhere, level: 10);

        f.Run("goto 3502");

        Assert.Contains("Actor leaves in a swirling mist.", f.Sink.TextFor(stayer), StringComparison.Ordinal);
        Assert.Contains("Actor appears in a swirling mist.", f.Sink.TextFor(watcher), StringComparison.Ordinal);
    }

    [Fact]
    public void Goto_PrintsTheCustomPoofLines()
    {
        Fixture f = Setup(level: 102);
        Character stayer = CommandFixtures.CreatePlayer(f.World, "Stayer", f.Here, level: 10);
        Character watcher = CommandFixtures.CreatePlayer(f.World, "Watcher", f.Elsewhere, level: 10);

        f.Run("poofin Actor appears in a shower of sparks.");
        f.Run("poofout Actor vanishes in a puff of smoke.");
        f.Run("goto 3502");

        Assert.Contains(
            "Actor vanishes in a puff of smoke.",
            f.Sink.TextFor(stayer),
            StringComparison.Ordinal);
        Assert.Contains(
            "Actor appears in a shower of sparks.",
            f.Sink.TextFor(watcher),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Goto_HidesThePoofFromSomebodyWhoCannotSeeTheTraveller()
    {
        Fixture f = Setup(level: 102);
        Character watcher = CommandFixtures.CreatePlayer(f.World, "Watcher", f.Elsewhere, level: 10);
        f.Actor.InvisLevel = 60;

        f.Run("goto 3502");

        Assert.DoesNotContain("swirling mist", f.Sink.TextFor(watcher), StringComparison.Ordinal);
    }

    [Fact]
    public void PoofOut_ReadsBackWhenNoArgument()
    {
        Fixture f = Setup(level: 102);

        f.Run("poofout Actor vanishes in a puff of smoke.");

        Assert.Equal(
            "Your poofout is Actor vanishes in a puff of smoke.",
            f.Run("poofout").Trim());
    }

    [Fact]
    public void PoofIn_RequiresTheNameInTheLine()
    {
        Fixture f = Setup(level: 102);

        Assert.Equal(
            ImmortalTravelCommands.PoofNeedsNameLine,
            f.Run("poofin appears in a shower of sparks.").Trim());

        Assert.Equal("", f.Actor.BamfIn);
    }

    // -------------------------------------------------------------- fixture

    private static CommandHandler? Handler(string name)
    {
        foreach (CommandDef entry in CommandTable.Entries)
        {
            if (string.Equals(entry.Name, name, StringComparison.Ordinal))
            {
                return entry.Handler;
            }
        }

        return null;
    }

    private static List<Character> Occupants(Room room)
    {
        List<Character> people = [];

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            people.Add(person);
        }

        return people;
    }

    private static List<GameObject> Contents(Room room)
    {
        List<GameObject> items = [];

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            items.Add(item);
        }

        return items;
    }

    private static List<GameObject> Contents(GameObject container)
    {
        List<GameObject> items = [];

        for (GameObject? item = container.Contains; item is not null; item = item.NextContent)
        {
            items.Add(item);
        }

        return items;
    }

    private static List<GameObject> Carried(Character character)
    {
        List<GameObject> items = [];

        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            items.Add(item);
        }

        return items;
    }

    private static ObjectData Item(
        int vnum,
        string keywords,
        string shortDescription,
        bool take = true,
        int level = 0,
        int itemType = 0,
        bool newFormat = true) =>
        new()
        {
            Vnum = vnum,
            Name = keywords,
            ShortDescription = shortDescription,
            Description = "",
            ItemType = itemType,
            Level = level,
            NewFormat = newFormat,
            WearFlags = take ? WearFlags.Take : WearFlags.None,
        };

    private static MobileData Mobile(int vnum, string keywords, string shortDescription, int level) =>
        new()
        {
            Vnum = vnum,
            PlayerName = keywords,
            ShortDescription = shortDescription,
            LongDescription = shortDescription + " stands here.",
            Description = "",
            Level = level,
            Act = ActFlags.IsNpc,
        };

    private static Fixture Setup(int level = 110)
    {
        MudWorld world = new();

        world.AddArea(new Area(new AreaHeader
        {
            FileName = "test.are",
            Name = "Test",
            MinVnum = 3500,
            MaxVnum = 3699,
        })
        {
            Rooms =
            [
                CommandFixtures.CreateRoomData(Here),
                CommandFixtures.CreateRoomData(Elsewhere),
                CommandFixtures.CreateRoomData(Solitary, flags: RoomFlags.Solitary),
            ],
            Mobiles =
            [
                Mobile(GuardVnum, "guard town", "a town guard", level: 0),
                Mobile(WardenVnum, "warden", "the warden", level: 101),
            ],
            Objects =
            [
                Item(SwordVnum, "sword long", "a long sword"),
                Item(BoulderVnum, "boulder rock", "a boulder", take: false),
                Item(ExitVnum, "gate", "a gate", take: false, itemType: ItemTypes.Exit),
                Item(BuiltSwordVnum, "sword built", "a built sword", newFormat: false),
                Item(ObjectVnums.Voodoo, "doll voodoo %s", "a voodoo doll of %s"),
                Item(NewbieEquipment.SurvivalPackVnum, "pack survival", "a survival pack"),
            ],
        });

        Character actor = CommandFixtures.CreatePlayer(world, "Actor", world.GetRoom(Here)!, level);

        return new Fixture(world, actor, world.GetRoom(Here)!);
    }

    private sealed class FakeDirectory : IConnectionDirectory
    {
        public HashSet<Character> Sessions { get; } = [];

        public bool HasSession(Character character) => Sessions.Contains(character);

        public bool Disconnect(long sessionId) => false;

        public IReadOnlyList<SessionInfo> Snapshot() => [];

        public SnoopResult Snoop(Character watcher, Character target) => SnoopResult.Started;

        public void ClearSnoops(Character watcher)
        {
        }

        public bool SwitchInto(Character staff, Character mobile) => false;

        public bool ReturnToBody(Character body) => false;
    }

    private sealed class Fixture(MudWorld world, Character actor, Room here)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Room Here { get; } = here;

        public RecordingSink Sink { get; } = new();

        public FakeDirectory Directory { get; } = new();

        public Room Elsewhere => World.GetRoom(StaffWorldCommandTests.Elsewhere)!;

        public Room Solitary => World.GetRoom(StaffWorldCommandTests.Solitary)!;

        public CommandContext Context() =>
            new(Actor, World, Sink, new Random(11), connections: Directory);

        public string Run(string line)
        {
            int before = Sink.Writes.Count;

            new Interpreter().Execute(Context(), line);

            return string.Concat(Sink.Writes
                .Skip(before)
                .Where(write => ReferenceEquals(write.Target, Actor))
                .Select(write => write.Line ? write.Text + "\n" : write.Text));
        }

        public Character SpawnMobile(int vnum)
        {
            Character character = Character.FromPrototype(
                World.GetMobilePrototype(vnum)!,
                World.NewCharacterId(),
                new Random(7));

            World.AddCharacter(character);
            Here.AddCharacter(character);

            return character;
        }

        public GameObject Carry(ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            Actor.AddCarried(item);

            return item;
        }

        public GameObject Place(ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            Here.AddObject(item);

            return item;
        }

        public GameObject Insert(GameObject container, ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            container.AddContent(item);

            return item;
        }

        public void Give(Character target, int vnum)
        {
            GameObject item = new(World.GetObjectPrototype(vnum)!);

            World.AddGameObject(item);
            target.AddCarried(item);
        }

        public void MoveTo(Character character, Room room)
        {
            character.LeaveRoom();
            room.AddCharacter(character);
        }
    }
}
