using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers <c>stat</c> with its three dumps, the two world searches, <c>memory</c>,
/// <c>dump</c>, and <c>string</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class StaffInspectionCommandTests
{
    [Fact]
    public void Stat_WithNoArgumentPrintsTheUsage()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        string output = f.Run(staff, "stat");

        Assert.Contains("Syntax:", output, StringComparison.Ordinal);
        Assert.Contains("stat room <number>", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Stat_RoomDumpsTheRoomItsOccupantsAndItsDoors()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        string output = f.Run(staff, "stat room 3001");

        Assert.Contains("Name: 'First'", output, StringComparison.Ordinal);
        Assert.Contains("Area: 'Test'", output, StringComparison.Ordinal);
        Assert.Contains("Vnum: 3001  Sector:", output, StringComparison.Ordinal);
        Assert.Contains("Room flags:", output, StringComparison.Ordinal);
        Assert.Contains("Characters: Staffer.", output, StringComparison.Ordinal);
        Assert.Contains("Door: 0.", output, StringComparison.Ordinal);
        Assert.Contains("Keyword: 'north'.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Stat_RoomReportsAMissingNumber()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("No such location.", f.Run(staff, "stat room 9999"), StringComparison.Ordinal);
    }

    [Fact]
    public void Stat_ObjectDumpsThePrototypeAndTheInstance()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        f.Sword();

        string output = f.Run(staff, "stat obj sword");

        Assert.Contains("Name(s): sword", output, StringComparison.Ordinal);
        Assert.Contains("Vnum: 4001  Format: new  Type:", output, StringComparison.Ordinal);
        Assert.Contains("Wear bits: take wield", output, StringComparison.Ordinal);
        Assert.Contains("Values: 1 3 5 1 0", output, StringComparison.Ordinal);
        Assert.Contains("Weapon type is sword", output, StringComparison.Ordinal);
        Assert.Contains("Damage is 3d5 (average 9)", output, StringComparison.Ordinal);
        Assert.Contains("Damage noun is slice.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Stat_ObjectReportsTheInstanceWearBitsNotThePrototypes()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        GameObject sword = f.Sword();

        sword.WearFlags &= ~WearFlags.Wield;

        string output = f.Run(staff, "stat obj sword");

        Assert.Contains("Wear bits: take", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Wear bits: take wield", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Stat_ObjectReportsAMissingWord()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("Stat what?", f.Run(staff, "stat obj"), StringComparison.Ordinal);
        Assert.Contains(
            "Nothing like that in hell, earth, or heaven.",
            f.Run(staff, "stat obj banana"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Stat_CharacterDumpsTheVitalsAndTheVitalsAndFlags()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character victim = f.Player("Victim", f.Room, 12);
        victim.HitRoll = 4;
        victim.DamRoll = 7;

        string output = f.Run(staff, "stat char victim");

        Assert.Contains("Name: Victim", output, StringComparison.Ordinal);
        Assert.Contains("Socket: (none)", output, StringComparison.Ordinal);
        Assert.Contains("Lv: 12", output, StringComparison.Ordinal);
        Assert.Contains("Hit: 4  Dam: 7", output, StringComparison.Ordinal);
        Assert.Contains("Act: player", output, StringComparison.Ordinal);
        Assert.Contains("Position: standing", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Stat_CharacterShowsTheAgePlayedHoursAndLastLevel()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character victim = f.Player("Victim", f.Room, 12);

        // Twelve banked hours plus twelve this session is twenty four played, which is one
        // whole year of age on top of the seventeen every character starts at.
        victim.Played = 43_200;
        victim.Logon = f.World.NowSeconds - 43_200;
        victim.LastLevel = 8;

        string output = f.Run(staff, "stat char victim");

        Assert.Contains("Age: 18  Played: 24  Last Level: 8  Timer: 0", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Stat_CharacterReportsAMobileAsOne()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character guard = f.Prototyped("guard", "the guard");

        string output = f.Run(staff, "stat mob guard");

        Assert.Contains("Socket: <mobile>", output, StringComparison.Ordinal);
        Assert.Contains("Vnum: 5001  Format: new", output, StringComparison.Ordinal);
        Assert.Contains("Class: mobile", output, StringComparison.Ordinal);
        Assert.Contains("Count: 1", output, StringComparison.Ordinal);
        Assert.Contains("Act: npc", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Stat_MobileReportsHowManyOfItsKindHaveDied()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character doomed = f.Prototyped("guard one", "the guard");

        // Both are clones of the same prototype, so one death leaves one alive.
        _ = f.Prototyped("guard two", "the guard");

        new Fight(f.World, f.Sink, new ScriptedRandom(4)).RawKill(doomed, staff);

        string output = f.Run(staff, "stat mob guard");

        Assert.Contains("Count: 1  Killed: 1", output, StringComparison.Ordinal);
    }

    [Fact]
    public void String_BindsASpecFunByPrefix()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character guard = f.Prototyped("guard", "the guard");

        // `spec_lookup` requires the first character to match, so a builder types the table name
        // or a prefix of it, never the bare tail. Table order decides the rest: fire precedes
        // frost, so `spec_breath_f` is a red dragon.
        f.Run(staff, "string mob guard spec spec_breath_f");

        Assert.Equal(SpecFun.BreathFire, guard.Prototype!.SpecFun);
    }

    [Fact]
    public void String_LeavesTheSpecFunAloneWhenTheNameMatchesNothing()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character guard = f.Prototyped("guard", "the guard");

        guard.Prototype!.SpecFun = SpecFun.Guard;

        string output = f.Run(staff, "string mob guard spec wombat");

        Assert.Contains("No such spec fun.", output, StringComparison.Ordinal);
        Assert.Equal(SpecFun.Guard, guard.Prototype.SpecFun);
    }

    [Fact]
    public void Stat_BareWordFallsBackThroughObjectThenCharacterThenRoom()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        f.Sword();
        f.Prototyped("guard", "the guard");

        Assert.Contains("Name(s): sword", f.Run(staff, "stat sword"), StringComparison.Ordinal);
        Assert.Contains("Name: guard", f.Run(staff, "stat guard"), StringComparison.Ordinal);
        Assert.Contains("Name: 'First'", f.Run(staff, "stat 3001"), StringComparison.Ordinal);
        Assert.Contains(
            "Nothing by that name found anywhere.",
            f.Run(staff, "stat banana"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Memory_ReportsTheLoadedCounts()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        f.Sword();
        f.Prototyped("guard", "the guard");

        string output = f.Run(staff, "memory");

        Assert.Contains("Areas   ", output, StringComparison.Ordinal);
        Assert.Contains("Mobs    ", output, StringComparison.Ordinal);
        Assert.Contains("Rooms   ", output, StringComparison.Ordinal);
        Assert.Contains("Heap    ", output, StringComparison.Ordinal);
        Assert.Contains("(in use)", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Dump_QueuesTheReportAndSaysNothing()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        string output = f.Run(staff, "dump");

        Assert.Equal("", output.Trim());
        Assert.Single(f.Sink.Reports);
        Assert.Equal("mem", f.Sink.Reports[0].Channel);
        Assert.Contains("MobProt", f.Sink.Reports[0].Text, StringComparison.Ordinal);
        Assert.Contains("Heap", f.Sink.Reports[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void MWhere_WithNoArgumentListsThePlayersOn()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        f.Player("Someone", f.Room, 5);

        string output = f.Run(staff, "mwhere");

        Assert.Contains(") SomeOne is in First [3001]", output.Replace("Someone", "SomeOne"), StringComparison.Ordinal);
        Assert.Contains("is in First [3001]", output, StringComparison.Ordinal);
    }

    [Fact]
    public void MWhere_ShowsThePuppeteerOfASwitchedBody()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character guard = f.Prototyped("guard", "the guard");
        guard.Original = staff;

        string output = f.Run(staff, "mwhere");

        Assert.Contains("Staffer (in the body of the guard)", output, StringComparison.Ordinal);
    }

    [Fact]
    public void MWhere_FindsANamedCharacterWithItsVnumAndRoom()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        f.Prototyped("guard", "the guard");

        string output = f.Run(staff, "mwhere guard");

        Assert.Contains("[ 5001] the guard", output, StringComparison.Ordinal);
        Assert.Contains("[ 3001] First", output, StringComparison.Ordinal);
    }

    [Fact]
    public void MWhere_ReportsAMissingName()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("You didn't find any banana.", f.Run(staff, "mwhere banana"), StringComparison.Ordinal);
    }

    [Fact]
    public void OWhere_ListsTheRoomAnObjectSitsIn()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        GameObject sword = f.Sword();

        f.Room.AddObject(sword);

        string output = f.Run(staff, "owhere sword");

        Assert.Contains(") a sword is in First [Room 3001]", output, StringComparison.Ordinal);
    }

    [Fact]
    public void OWhere_ListsWhoCarriesAnObject()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character holder = f.Player("Holder", f.Room, 5);
        GameObject sword = f.Sword();

        sword.MoveToCharacter(holder);

        string output = f.Run(staff, "owhere sword");

        Assert.Contains(") a sword is carried by Holder [Room 3001]", output, StringComparison.Ordinal);
    }

    [Fact]
    public void OWhere_RefusesAnEmptyWordAndReportsAMissingOne()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("Find what?", f.Run(staff, "owhere"), StringComparison.Ordinal);
        Assert.Contains(
            "Nothing like that in heaven or earth.",
            f.Run(staff, "owhere banana"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void String_SetsTheMobileFields()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character guard = f.Prototyped("guard", "the guard");

        f.Run(staff, "string mob guard short the tall guard");
        f.Run(staff, "string mob guard long A tall guard stands here.");

        Assert.Equal("the tall guard", guard.ShortDescription);
        Assert.Equal("A tall guard stands here.\n\r", guard.LongDescription);
    }

    [Fact]
    public void String_SetsThePlayerTitleAndWhoCard()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character victim = f.Player("Victim", f.Room, 5);

        f.Run(staff, "string char victim title the Bold");
        f.Run(staff, "string char victim who Hero");

        Assert.Equal(" the Bold", victim.Title);
        // Four visible characters, the reset token, then six spaces to fill the card.
        Assert.Equal("Hero{0      ", victim.WhoDescription);
    }

    [Fact]
    public void String_RefusesTheFieldsThatBelongToTheOtherKind()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character victim = f.Player("Victim", f.Room, 5);
        Character guard = f.Prototyped("guard", "the guard");

        Assert.Contains("Not on PC's.", f.Run(staff, "string mob victim name x"), StringComparison.Ordinal);
        Assert.Contains("Not on NPC's.", f.Run(staff, "string mob guard title x"), StringComparison.Ordinal);
        Assert.Contains("No such spec fun.", f.Run(staff, "string mob guard spec x"), StringComparison.Ordinal);
        _ = victim;
    }

    [Fact]
    public void String_RefusesATargetAtTheEditorsLevel()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer", Levels.MaxLevel - 2);
        Character peer = f.Player("Peer", f.Room, Levels.MaxLevel - 2);

        Assert.Contains(
            "That will not be done.",
            f.Run(staff, "string char peer short no"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void String_SetsTheObjectFieldsAndExtras()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        GameObject sword = f.Sword();

        f.Run(staff, "string obj sword short a rune sword");
        f.Run(staff, "string obj sword ed rune Runes cover the blade.");

        Assert.Equal("a rune sword", sword.ShortDescription);
        Assert.Contains(
            sword.Prototype.ExtraDescriptions,
            extra => extra.Keywords == "rune" && extra.Description.StartsWith("Runes", StringComparison.Ordinal));
    }

    [Fact]
    public void String_RefusesAnExitObject()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        f.Sword();

        GameObject portal = GameObject.FromPrototype(new ObjectData
        {
            Vnum = 4002,
            Name = "portal",
            ShortDescription = "a portal",
            Description = "",
            ItemType = ItemTypes.Exit,
        });

        f.Room.AddObject(portal);
        f.World.AddGameObject(portal);
        f.World.AddObjectPrototype(portal.Prototype);

        Assert.Contains(
            "You cannot modify exit objects.",
            f.Run(staff, "string obj portal short no"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void String_PrintsTheUsageWhenAFieldIsMissing()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        string output = f.Run(staff, "string char");

        Assert.Contains("Syntax:", output, StringComparison.Ordinal);
        Assert.Contains("string char <name> <field> <string>", output, StringComparison.Ordinal);
    }

    private sealed class Fixture
    {
        private readonly MudWorld _world = new();
        private readonly ObjectData _swordPrototype;
        private readonly MobileData _guardPrototype;

        public Fixture()
        {
            _swordPrototype = new ObjectData
            {
                Vnum = 4001,
                Name = "sword",
                ShortDescription = "a sword",
                Description = "A sword lies here.",
                ItemType = ItemTypes.Weapon,
                WearFlags = WearFlags.Take | WearFlags.Wield,
                Value = [WeaponTypes.Sword, 3, 5, AttackTableSlice, 0],
                NewFormat = true,
                Level = 3,
            };

            _guardPrototype = new MobileData
            {
                Vnum = 5001,
                PlayerName = "guard",
                ShortDescription = "the guard",
                LongDescription = "A guard stands here.",
                Description = "He looks bored.",
                NewFormat = true,
                Level = 5,
            };

            Area area = new(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 3000,
                MaxVnum = 3999,
            })
            {
                Rooms =
                [
                    new RoomData { Vnum = 3001, Name = "First", Description = "A room.\n\r" },
                    new RoomData { Vnum = 3002, Name = "Second", Description = "Another room.\n\r" },
                ],
                Mobiles = [_guardPrototype],
                Objects = [_swordPrototype],
            };

            _world.AddArea(area);
            _world.AddObjectPrototype(_swordPrototype);
            Room = _world.GetRoom(3001)!;
            CommandFixtures.Link(Room, 0, _world.GetRoom(3002)!, "north");
        }

        /// <summary>The <c>slice</c> attack row, which is what a sword uses.</summary>
        private const int AttackTableSlice = 1;

        public MudWorld World => _world;

        public RecordingSink Sink { get; } = new();

        public Room Room { get; }

        public Character Staff(string name, int level = Levels.MaxLevel) =>
            CommandFixtures.CreatePlayer(_world, name, Room, level);

        public Character Player(string name, Room room, int level) =>
            CommandFixtures.CreatePlayer(_world, name, room, level);

        /// <summary>Places a mobile that carries its prototype, as an area spawn does.</summary>
        public Character Prototyped(string name, string shortDescription)
        {
            Character guard = new(_world.NewCharacterId(), name)
            {
                Act = ActFlags.IsNpc,
                ShortDescription = shortDescription,
                Position = Positions.Standing,
                DefaultPosition = Positions.Standing,
                Level = 5,
                Prototype = _guardPrototype,
            };

            _world.AddCharacter(guard);
            Room.AddCharacter(guard);
            return guard;
        }

        /// <summary>Instances the sword on the floor, which is where a world search looks.</summary>
        public GameObject Sword()
        {
            GameObject sword = GameObject.FromPrototype(_swordPrototype);
            _world.AddGameObject(sword);
            Room.AddObject(sword);
            return sword;
        }

        public string Run(Character actor, string line)
        {
            CommandContext context = new(actor, _world, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);
            return Sink.TextFor(actor);
        }
    }
}
