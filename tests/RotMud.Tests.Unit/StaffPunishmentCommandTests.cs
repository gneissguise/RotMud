using RotMud.Commands.Interp;
using RotMud.Commands.World;
using RotMud.Core.Affects;
using RotMud.Core.Dice;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The punishment ladder and the two peace verbs: <c>freeze</c>, <c>twit</c>, <c>pardon</c>,
/// <c>slay</c> and <c>sla</c>, <c>wizslap</c>, <c>immkiss</c>, <c>recover</c>, <c>violate</c>,
/// <c>corner</c>, <c>peace</c>, and <c>allpeace</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class StaffPunishmentCommandTests
{
    [Fact]
    public void Freeze_SetsAndClearsTheBitAndSaves()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "freeze Novice");

        Assert.True((victim.Act & (ActFlags)(ulong)PlayerFlags.Freeze) != 0);
        Assert.Contains("FREEZE set.", sink.Text, StringComparison.Ordinal);
        Assert.Contains("You can't do ANYthing!", sink.TextFor(victim), StringComparison.Ordinal);
        Assert.Contains(victim, sink.SavedCharacters);

        sink = fixture.Run(staff, "freeze Novice");

        Assert.True((victim.Act & (ActFlags)(ulong)PlayerFlags.Freeze) == 0);
        Assert.Contains("FREEZE removed.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Freeze_RefusesAMobileAndAPEer()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 106);
        fixture.Mobile("guard");
        fixture.Immortal("Peer", level: 106);

        Assert.Contains(
            StaffPunishmentCommands.NotOnNpcsLine,
            fixture.Run(staff, "freeze guard").Text,
            StringComparison.Ordinal);
        Assert.Contains(
            StaffPunishmentCommands.FailedLine,
            fixture.Run(staff, "freeze Peer").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Twit_BackfiresOnAnEqualLevelTarget()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 104);
        Character peer = fixture.Immortal("Peer", level: 104);

        string text = fixture.Run(staff, "twit Peer").Text;

        Assert.Contains("Your command backfires!", text, StringComparison.Ordinal);
        Assert.True((staff.Act & (ActFlags)(ulong)PlayerFlags.Twit) != 0);
        Assert.True((peer.Act & (ActFlags)(ulong)PlayerFlags.Twit) == 0);
    }

    [Fact]
    public void Twit_MarksALowerPlayerOnce()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "twit Novice");

        Assert.True((victim.Act & (ActFlags)(ulong)PlayerFlags.Twit) != 0);
        Assert.Contains("Twit flag set.", sink.Text, StringComparison.Ordinal);
        Assert.Contains(
            "You are now considered a TWIT.",
            sink.TextFor(victim),
            StringComparison.Ordinal);

        Assert.Contains(
            "Someone beat you to it.",
            fixture.Run(staff, "twit Novice").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Pardon_LiftsTheFlag()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        victim.Act |= (ActFlags)(ulong)PlayerFlags.Twit;

        RecordingSink sink = fixture.Run(staff, "pardon Novice");

        Assert.True((victim.Act & (ActFlags)(ulong)PlayerFlags.Twit) == 0);
        Assert.Contains("Twit flag removed.", sink.Text, StringComparison.Ordinal);
        Assert.Contains(
            "You are no longer a TWIT.",
            sink.TextFor(victim),
            StringComparison.Ordinal);
    }

    [Fact]
    public void SlayShort_OnlyDemandsTheSpelling()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(
            StaffPunishmentCommands.SlaySpelledLine,
            fixture.Run(staff, "sla Novice").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Slay_KillsAMobile()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character mobile = fixture.Mobile("guard");

        RecordingSink sink = fixture.Run(staff, "slay guard");

        Assert.DoesNotContain(mobile, fixture.World.Characters);
        Assert.Contains("cold blood", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Slay_RefusesTheSpeakerAndAStrongerPlayer()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 107);
        fixture.Immortal("Senior", level: 108);

        Assert.Contains(
            StaffPunishmentCommands.SlaySelfLine,
            fixture.Run(staff, "slay Builder").Text,
            StringComparison.Ordinal);
        Assert.Contains(
            "{hYou failed.{c",
            fixture.Run(staff, "slay Senior").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Slay_BelowCreator_TurnsTheSwordOnTheSpeaker()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 107);
        Character victim = fixture.Mortal("Novice");
        victim.Vitals.Hit = 100;

        RecordingSink sink = fixture.Run(staff, "slay Novice");

        Assert.Contains("GodSlayer", sink.Text, StringComparison.Ordinal);
        Assert.Contains("You are DEAD!!!", sink.Text, StringComparison.Ordinal);
        Assert.Equal(100, victim.Vitals.Hit);
    }

    [Fact]
    public void WizSlap_MovesTheVictimAndWeakensThem()
    {
        // The destination is a random vnum, so the fixture plants a plain room at the vnum the
        // seeded draw will pick. The seed search only skips seeds that land on one of the
        // fixture's own rooms, which keeps the expectation exact without weakening it.
        int seed = 1;
        int destination = DrawnVnum(seed);

        while (destination is 3100 or 3101 or RoomVnums.Corner or RoomVnums.Temple)
        {
            destination = DrawnVnum(++seed);
        }

        Fixture fixture = new(destination);
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "wizslap Novice", seed);

        Assert.Equal(destination, victim.InRoom?.Vnum);
        Assert.True((victim.AffectedBy & AffectedBy.Weaken) != 0);
        Assert.Contains(
            "You feel your strength slip away.",
            sink.TextFor(victim),
            StringComparison.Ordinal);
    }

    [Fact]
    public void WizSlap_RefusesAPEer()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 105);
        fixture.Immortal("Peer", level: 105);

        Assert.Contains(
            StaffPunishmentCommands.FailedLine,
            fixture.Run(staff, "wizslap Peer").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ImmKiss_CuresAndRefills()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 106);
        Character victim = fixture.Mortal("Novice");
        victim.Vitals.Hit = 1;
        victim.Vitals.Mana = 0;
        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SkillTable.Lookup("blindness"),
            Level = 10,
            Duration = 10,
            BitVector = (ulong)AffectedBy.Blind,
        });

        RecordingSink sink = fixture.Run(staff, "immkiss Novice");

        Assert.Equal(victim.Vitals.MaxHit, victim.Vitals.Hit);
        Assert.Equal(victim.Vitals.MaxMana, victim.Vitals.Mana);
        Assert.True((victim.AffectedBy & AffectedBy.Blind) == 0);
        Assert.Contains("You feel MUCH better now!", sink.TextFor(victim), StringComparison.Ordinal);
        Assert.Contains("They feel MUCH better now!", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ImmKiss_CannotReachAcrossRooms()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 106);
        Character victim = fixture.Mortal("Novice");
        fixture.SecondRoom.AddCharacter(victim);

        Assert.Contains(
            StaffPunishmentCommands.ImmKissReachLine,
            fixture.Run(staff, "immkiss Novice").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Recover_RefusesSomebodyWhoIsFine()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 102);
        fixture.Mortal("Novice");

        Assert.Contains(
            "does not need recovering",
            fixture.Run(staff, "recover Novice").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Recover_PullsACursedPlayerHome()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 102);
        Character victim = fixture.Mortal("Novice");
        victim.AffectedBy |= AffectedBy.Curse;

        RecordingSink sink = fixture.Run(staff, "recover Novice");

        Assert.Equal(RoomVnums.Temple, victim.InRoom?.Vnum);
        Assert.Contains("disappears in a flash", sink.Text, StringComparison.Ordinal);
        Assert.Contains("has been recovered.", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Recover_RefusesAMobileThatIsNotAPet()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 102);
        fixture.Mobile("guard");

        Assert.Contains(
            StaffPunishmentCommands.RecoverNpcLine,
            fixture.Run(staff, "recover guard").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Violate_RefusesAPublicRoomAndEntersAPrivateOne()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(
            StaffPunishmentCommands.NotPrivateLine,
            fixture.Run(staff, "violate 3100").Text,
            StringComparison.Ordinal);

        fixture.Mortal("Onlooker");
        fixture.World.Rooms[1].AddCharacter(fixture.Mortal("Denizen"));

        fixture.Run(staff, "violate 3101");

        Assert.Equal(fixture.SecondRoom, staff.InRoom);
    }

    [Fact]
    public void Corner_SendsTheVictimToTheCornerRoom()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 102);
        Character victim = fixture.Mortal("Novice");

        RecordingSink sink = fixture.Run(staff, "corner Novice");

        Assert.Equal(RoomVnums.Corner, victim.InRoom?.Vnum);
        Assert.Contains(StaffPunishmentCommands.TransferLeaveLine.Replace("$n", "Novice"), sink.Text, StringComparison.Ordinal);
        Assert.Contains(StaffPunishmentCommands.OkLine, sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Corner_RefusesAnOutrankingPlayer()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 102);
        fixture.Immortal("Senior", level: 103);

        Assert.Contains(
            StaffPunishmentCommands.FailedBangLine,
            fixture.Run(staff, "corner Senior").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Peace_StopsTheFightAndCalmsTheRoom()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 104);
        Character first = fixture.Mortal("Novice");
        Character second = fixture.Mortal("Brawler");
        Character mobile = fixture.Mobile("guard");
        mobile.Act |= ActFlags.Aggressive;
        first.StartFighting(second);
        second.StartFighting(first);

        RecordingSink sink = fixture.Run(staff, "peace");

        Assert.Null(first.Fighting);
        Assert.Null(second.Fighting);
        Assert.True((mobile.Act & ActFlags.Aggressive) == 0);
        Assert.Contains(StaffPunishmentCommands.OkLine, sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AllPeace_ReachesAnotherRoom()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 109);
        Character far = fixture.Mortal("Novice");
        Character mobile = fixture.Mobile("guard");
        fixture.SecondRoom.AddCharacter(far);
        fixture.SecondRoom.AddCharacter(mobile);
        far.StartFighting(mobile);
        mobile.StartFighting(far);

        fixture.Run(staff, "allpeace");

        Assert.Null(far.Fighting);
        Assert.Null(mobile.Fighting);
    }

    [Theory]
    [InlineData("freeze", StaffPunishmentCommands.FreezeWhomLine)]
    [InlineData("twit", StaffPunishmentCommands.TwitUsageLine)]
    [InlineData("pardon", StaffPunishmentCommands.PardonUsageLine)]
    [InlineData("slay", StaffPunishmentCommands.SlayWhomLine)]
    [InlineData("wizslap", StaffPunishmentCommands.WizSlapWhomLine)]
    [InlineData("immkiss", StaffPunishmentCommands.ImmKissWhomLine)]
    [InlineData("recover", StaffPunishmentCommands.RecoverWhomLine)]
    [InlineData("corner", StaffPunishmentCommands.CornerWhomLine)]
    public void ABareVerb_AsksForATarget(string line, string expected)
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(expected, fixture.Run(staff, line).Text, StringComparison.Ordinal);
    }

    private static int DrawnVnum(int seed) =>
        Roll.Range(new Random(seed), 0, RandomRooms.MaximumVnum);

    private sealed class Fixture
    {
        public Fixture(int? extraRoomVnum = null)
        {
            // The origin is deliberately not a temple vnum, so recover has somewhere to go.
            World = CommandFixtures.CreateWorld(
                CommandFixtures.CreateRoomData(3100),
                CommandFixtures.CreateRoomData(
                    3101,
                    flags: RoomFlags.Private | RoomFlags.Solitary),
                CommandFixtures.CreateRoomData(RoomVnums.Corner),
                CommandFixtures.CreateRoomData(RoomVnums.Temple));

            Room = World.Rooms[0];
            SecondRoom = World.Rooms[1];

            if (extraRoomVnum is int vnum && World.GetRoom(vnum) is null)
            {
                World.AddArea(new Area(new AreaHeader
                {
                    FileName = "draw.are",
                    Name = "Draw",
                    MinVnum = 0,
                    MaxVnum = 65535,
                })
                {
                    Rooms = [CommandFixtures.CreateRoomData(vnum)],
                });
            }
        }

        public MudWorld World { get; }

        public Room Room { get; }

        public Room SecondRoom { get; }

        public Character Immortal(string name, int level) =>
            CommandFixtures.CreatePlayer(World, name, Room, level);

        public Character Mortal(string name) =>
            CommandFixtures.CreatePlayer(World, name, Room, level: 5);

        public Character Mobile(string name) =>
            CommandFixtures.CreateMobile(World, name, "the " + name, Room);

        public RecordingSink Run(Character character, string line, int? seed = null)
        {
            RecordingSink sink = new();
            CommandContext context = seed is int value
                ? new CommandContext(character, World, sink, new Random(value))
                : new CommandContext(character, World, sink);

            new Interpreter().Execute(context, line);
            return sink;
        }
    }
}
