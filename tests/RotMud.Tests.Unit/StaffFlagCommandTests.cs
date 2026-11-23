using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>flag</c>, the four-kind editor: the add, remove, replace, and toggle forms, the field
/// ladders per kind, and the listing a bare field prints.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class StaffFlagCommandTests
{
    [Fact]
    public void Flag_WithNoArgument_PrintsTheFullUsage()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        string text = Run(fixture, staff, "flag");

        Assert.Contains("  flag char <name> <field> <flags>", text, StringComparison.Ordinal);
        Assert.Contains("  otherwise flag toggles the flags listed.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Flag_WithOnlyAKind_PrintsThatKindsSyntax()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        string text = Run(fixture, staff, "flag room");

        Assert.Contains("  flag room <room> <field> <flags>", text, StringComparison.Ordinal);
        Assert.Contains("  room flags: room", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Flag_WithoutAField_AsksForAFlagAndRemindsTheKind()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mortal("Novice");

        string text = Run(fixture, staff, "flag char Novice");

        Assert.Contains(StaffFlagCommands.NeedAFlagLine, text, StringComparison.Ordinal);
        Assert.Contains(
            "  char flags: plr,comm,aff,shd,imm,res,vuln",
            text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Flag_Add_SetsTheNamedBit()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        (string name, ulong bit) = FirstSettable(FlagTable.Player);

        Run(fixture, staff, $"flag char Novice plr + {name}");

        Assert.Equal(bit, (ulong)victim.Act & bit);
    }

    [Fact]
    public void Flag_Remove_ClearsTheNamedBit()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        (string name, ulong bit) = FirstSettable(FlagTable.Player);

        victim.Act = (ActFlags)bit;

        Run(fixture, staff, $"flag char Novice plr - {name}");

        Assert.Equal(0UL, (ulong)victim.Act & bit);
    }

    [Fact]
    public void Flag_Replace_SetsOnlyTheNamedBits()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        (string name, ulong bit) = FirstSettable(FlagTable.Comm);
        (string otherName, ulong otherBit) = SecondSettable(FlagTable.Comm);

        victim.Comm = (CommFlags)otherBit;

        Run(fixture, staff, $"flag char Novice comm = {name}");

        Assert.Equal(bit, (ulong)victim.Comm & bit);
        Assert.Equal(0UL, (ulong)victim.Comm & otherBit);
        Assert.NotEqual(otherName, name);
    }

    [Fact]
    public void Flag_WithoutAMarker_TogglesTheNamedBit()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        (string name, ulong bit) = FirstSettable(FlagTable.Player);

        Run(fixture, staff, $"flag char Novice plr {name}");
        Assert.Equal(bit, (ulong)victim.Act & bit);

        Run(fixture, staff, $"flag char Novice plr {name}");
        Assert.Equal(0UL, (ulong)victim.Act & bit);
    }

    [Fact]
    public void Flag_AcceptsTheMarkerGluedToTheFirstWord()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        (string name, ulong bit) = FirstSettable(FlagTable.Player);

        Run(fixture, staff, $"flag char Novice plr +{name}");

        Assert.Equal(bit, (ulong)victim.Act & bit);
    }

    [Fact]
    public void Flag_MarksEveryNamedWord()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        (string firstName, ulong firstBit) = FirstSettable(FlagTable.Comm);
        (string secondName, ulong secondBit) = SecondSettable(FlagTable.Comm);

        Run(fixture, staff, $"flag char Novice comm + {firstName} {secondName}");

        Assert.Equal(firstBit, (ulong)victim.Comm & firstBit);
        Assert.Equal(secondBit, (ulong)victim.Comm & secondBit);
    }

    [Fact]
    public void Flag_PreservesAnUnsettableBitThatIsAlreadyOn()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        (string name, _) = FirstSettable(FlagTable.Comm);
        (string lockedName, ulong lockedBit) = FirstUnsettable(FlagTable.Comm);

        victim.Comm = (CommFlags)lockedBit;

        Run(fixture, staff, $"flag char Novice comm = {name}");

        Assert.Equal(lockedBit, (ulong)victim.Comm & lockedBit);
        Assert.NotEqual(lockedName, name);
    }

    [Fact]
    public void Flag_ActOnAPlayer_PointsAtPlr()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mortal("Novice");

        Assert.Contains(
            StaffFlagCommands.UsePlrLine,
            Run(fixture, staff, "flag char Novice act sentinel"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Flag_PlrOnAMobile_PointsAtAct()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mobile("guard");

        Assert.Contains(
            StaffFlagCommands.UseActLine,
            Run(fixture, staff, "flag mob guard plr deny"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Flag_FormAndParts_AreMobileOnly()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        Assert.Contains(
            StaffFlagCommands.FormOnPcLine,
            Run(fixture, staff, "flag char Novice form edible"),
            StringComparison.Ordinal);
        Assert.Contains(
            StaffFlagCommands.PartsOnPcLine,
            Run(fixture, staff, "flag char Novice parts head"),
            StringComparison.Ordinal);

        Character mobile = fixture.Mobile("guard");
        (string partName, ulong partBit) = FirstSettable(FlagTable.Part);

        Run(fixture, staff, $"flag mob guard parts + {partName}");

        Assert.Equal(partBit, (ulong)mobile.Parts & partBit);
        Assert.Equal(0UL, (ulong)victim.Parts);
    }

    [Fact]
    public void Flag_Comm_IsPlayerOnly()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        fixture.Mobile("guard");

        Assert.Contains(
            StaffFlagCommands.CommOnNpcLine,
            Run(fixture, staff, "flag mob guard comm no_emote"),
            StringComparison.Ordinal);

        (string name, ulong bit) = FirstSettable(FlagTable.Comm);

        Run(fixture, staff, $"flag char Novice comm + {name}");

        Assert.Equal(bit, (ulong)victim.Comm & bit);
    }

    [Fact]
    public void Flag_RefusesAFieldTheKindDoesNotCarry()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mortal("Novice");

        Assert.Contains(
            StaffFlagCommands.NotAcceptableLine,
            Run(fixture, staff, "flag char Novice weapon sword"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Flag_RefusesAWordTheTableDoesNotHold()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");

        Assert.Contains(
            StaffFlagCommands.NoSuchFlagLine,
            Run(fixture, staff, "flag char Novice plr + nonsense"),
            StringComparison.Ordinal);
        Assert.Equal(0UL, (ulong)victim.Act);
    }

    [Fact]
    public void Flag_MatchIsByPrefix()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        Character victim = fixture.Mortal("Novice");
        (string name, ulong bit) = FirstSettable(FlagTable.Player);
        string prefix = name[..3];

        Run(fixture, staff, $"flag char Novice plr + {prefix}");

        Assert.Equal(bit, (ulong)victim.Act & bit);
    }

    [Fact]
    public void Flag_WithAFieldOnly_ListsTheTablesWords()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Mortal("Novice");

        string text = Run(fixture, staff, "flag char Novice plr");

        Assert.Contains(StaffFlagCommands.WhichFlagsLine, text, StringComparison.Ordinal);
        Assert.Contains(StaffFlagCommands.LegendLine, text, StringComparison.Ordinal);
        Assert.Contains("{B", text, StringComparison.Ordinal);
        Assert.Contains(FirstSettable(FlagTable.Player).Name, text, StringComparison.Ordinal);
    }

    [Fact]
    public void Flag_Object_ExtraAndWear_WriteTheirOwnVectors()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        GameObject item = fixture.Sword();
        (string extraName, ulong extraBit) = FirstSettable(FlagTable.ObjectExtra);
        (string wearName, ulong wearBit) = FirstSettable(FlagTable.ObjectWear, "take");

        Run(fixture, staff, $"flag obj sword extra + {extraName}");
        Run(fixture, staff, $"flag obj sword wear + {wearName}");

        Assert.Equal(extraBit, (ulong)item.ExtraFlags & extraBit);
        Assert.Equal(wearBit, (ulong)item.WearFlags & wearBit);
    }

    [Fact]
    public void Flag_Object_KeepsThePrototypeClean()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        GameObject item = fixture.Sword();
        (string name, _) = FirstSettable(FlagTable.ObjectWear, "take");

        Run(fixture, staff, $"flag obj sword wear + {name}");

        Assert.Equal(WearFlags.Take | WearFlags.Wield, item.Prototype.WearFlags);
    }

    [Fact]
    public void Flag_Object_RefusesAnExit()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        fixture.Exit();

        Assert.Contains(
            "You can not flag exit objects.",
            Run(fixture, staff, "flag obj portal extra + glow"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Flag_Room_WritesItsFlagVector()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);
        (string name, ulong bit) = FirstSettable(FlagTable.AreaRoom);

        Run(fixture, staff, $"flag room 3001 room + {name}");

        Assert.Equal(bit, (ulong)fixture.Room.Flags & bit);
    }

    [Fact]
    public void Flag_Room_RefusesAFieldThatIsNotRoom()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(
            StaffFlagCommands.NotAcceptableLine,
            Run(fixture, staff, "flag room 3001 sector forest"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Flag_MissingTargets_ReportTheTwoLines()
    {
        Fixture fixture = new();
        Character staff = fixture.Immortal("Builder", level: 110);

        Assert.Contains(
            StaffFlagCommands.CantFindThemLine,
            Run(fixture, staff, "flag char Nobody plr deny"),
            StringComparison.Ordinal);
        Assert.Contains(
            StaffFlagCommands.CantFindThatLine,
            Run(fixture, staff, "flag obj nothing extra glow"),
            StringComparison.Ordinal);
        Assert.Contains(
            StaffFlagCommands.NoSuchLocationLine,
            Run(fixture, staff, "flag room 9999 room dark"),
            StringComparison.Ordinal);
    }

    private static (string Name, ulong Bit) FirstSettable(FlagTable table, string skip = "")
    {
        foreach (FlagEntry entry in FlagTables.EntriesOf(table))
        {
            if (entry.Settable && entry.Name != skip && entry.Bit != 0)
            {
                return (entry.Name, entry.Bit);
            }
        }

        throw new InvalidOperationException($"No settable entry in {table}.");
    }

    private static (string Name, ulong Bit) SecondSettable(FlagTable table)
    {
        bool first = false;

        foreach (FlagEntry entry in FlagTables.EntriesOf(table))
        {
            if (!entry.Settable || entry.Bit == 0)
            {
                continue;
            }

            if (first)
            {
                return (entry.Name, entry.Bit);
            }

            first = true;
        }

        throw new InvalidOperationException($"Fewer than two settable entries in {table}.");
    }

    private static (string Name, ulong Bit) FirstUnsettable(FlagTable table)
    {
        foreach (FlagEntry entry in FlagTables.EntriesOf(table))
        {
            if (!entry.Settable && entry.Bit != 0)
            {
                return (entry.Name, entry.Bit);
            }
        }

        return ("none", 1UL << 40);
    }

    private static string Run(Fixture fixture, Character character, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(character, fixture.World, sink), line);
        return sink.Text;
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

        public GameObject Sword() => Object("sword", ItemTypes.Weapon, "sword");

        public GameObject Exit() => Object("portal", ItemTypes.Exit, "portal");

        private GameObject Object(string name, int itemType, string keywords)
        {
            ObjectData prototype = new()
            {
                Vnum = 4000 + World.GameObjects.Count + 1,
                Name = keywords,
                ShortDescription = "a " + name,
                Description = "",
                ItemType = itemType,
                WearFlags = WearFlags.Take | WearFlags.Wield,
                Weight = 1,
                Level = 1,
            };

            World.AddObjectPrototype(prototype);

            GameObject item = GameObject.FromPrototype(prototype);

            World.AddGameObject(item);
            Room.AddObject(item);

            return item;
        }
    }
}
