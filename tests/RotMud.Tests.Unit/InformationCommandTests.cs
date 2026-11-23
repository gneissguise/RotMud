using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The listings: the four help wrappers, the area credits, the two command dumps,
/// <c>whois</c>, <c>count</c>, and the staff transport pair <c>at</c> and
/// <c>goto</c>.
/// </summary>
/// <remarks>
/// The help wrappers are data driven, so every case either adds a
/// <see cref="HelpData"/> row to the world or asserts the shipped-data outcome,
/// which is that no area defines <c>motd</c> and one defines <c>rules</c>.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class InformationCommandTests
{
    // ----------------------------------------------------------- help aliases

    [Fact]
    public void Motd_WithoutAnEntry_SaysThereIsNoHelp()
    {
        Fixture f = Setup();

        Assert.Contains("No help on that word.", f.Run("motd"), StringComparison.Ordinal);
    }

    [Fact]
    public void Motd_WithAnEntry_PrintsTheEntry()
    {
        Fixture f = Setup();

        f.Help("motd", "Welcome to the test realm.\n\r");

        Assert.Contains("Welcome to the test realm.", f.Run("motd"), StringComparison.Ordinal);
    }

    [Fact]
    public void Rules_And_Story_ReadTheirOwnEntries()
    {
        Fixture f = Setup();

        f.Help("rules", "Do not be a nuisance.\n\r");
        f.Help("story", "Once upon a time.\n\r");

        Assert.Contains("Do not be a nuisance.", f.Run("rules"), StringComparison.Ordinal);
        Assert.Contains("Once upon a time.", f.Run("story"), StringComparison.Ordinal);
    }

    [Fact]
    public void Imotd_IsRefusedToAMortal()
    {
        Fixture f = Setup();

        Assert.Contains("Huh?", f.Run("imotd"), StringComparison.Ordinal);
    }

    [Fact]
    public void Imotd_ForAnImmortal_PrintsWithoutTheKeywordHeader()
    {
        Fixture f = Setup(level: Levels.Immortal);

        f.Help("imotd", "Staff rules.\n\r");

        string text = f.Run("imotd");

        Assert.Contains("Staff rules.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("imotd", text, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------- areas

    [Fact]
    public void Areas_WithAnArgument_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains(
            InformationCommands.AreasNoArgumentLine,
            f.Run("areas x"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Areas_ListsTwoCreditsPerRowAndDropsTheOddOne()
    {
        Fixture f = Setup();

        f.AddArea("Alpha", "alpha {Rbuilder{x");
        f.AddArea("Beta", "beta builder");

        string text = f.Run("areas");

        // The fixture world is one area and two more are added, so the source halves three
        // into one row: the fixture area beside Alpha. Beta, the odd one out, is not printed,
        // which is what do_areas does with an odd count.
        Assert.Contains("alpha [Rbuilder[x", text, StringComparison.Ordinal);
        Assert.DoesNotContain("beta builder", text, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- commands

    [Fact]
    public void Commands_ListsAMortalRowAndHidesTheImmortalOnes()
    {
        Fixture f = Setup();

        string text = f.Run("commands");

        Assert.Contains("look", text, StringComparison.Ordinal);
        Assert.DoesNotContain("goto", text, StringComparison.Ordinal);
        Assert.DoesNotContain("wizhelp", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Commands_SkipsAHiddenRow()
    {
        Fixture f = Setup();

        // `recall` is shown; `/` is the same handler with the show column clear.
        string text = f.Run("commands");

        Assert.Contains("recall", text, StringComparison.Ordinal);
        Assert.DoesNotContain("freeze", text, StringComparison.Ordinal);
    }

    [Fact]
    public void WizHelp_IsRefusedAtTheTableForAMortalCommoner()
    {
        Fixture f = Setup();

        // The row is second tier, so the table gate answers before the handler's own early
        // return can.
        Assert.Contains("Huh?", f.Run("wizhelp"), StringComparison.Ordinal);
    }

    [Fact]
    public void WizHelp_HandlerIsSilentForAMortalCommoner()
    {
        Fixture f = Setup();
        CommandContext context = new(f.Actor, f.World, f.Sink, new ScriptedRandom(0));
        int before = f.Sink.Writes.Count;

        InformationCommands.WizardHelp(context, []);

        Assert.Equal(before, f.Sink.Writes.Count);
    }

    [Fact]
    public void WizHelp_ListsSecondTierRowsForAClassedCharacter()
    {
        Fixture f = Setup();

        f.Actor.Class = Levels.TierClassMinimum;

        string text = f.Run("wizhelp");

        Assert.Contains("wizhelp", text, StringComparison.Ordinal);
        Assert.DoesNotContain("look", text, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ whois

    [Fact]
    public void WhoIs_WithNoName_Asks()
    {
        Fixture f = Setup();

        Assert.Contains(InformationCommands.WhoIsNoNameLine, f.Run("whois"), StringComparison.Ordinal);
    }

    [Fact]
    public void WhoIs_MatchesANamePrefixAndPrintsTheLine()
    {
        Fixture f = Setup();
        Character bob = f.Player("Bob");

        bob.Title = " the Builder";
        bob.Sex = 1;

        string text = f.Run("whois bo");

        Assert.Contains("Bob the Builder", text, StringComparison.Ordinal);
        Assert.Contains("{4M{x", text, StringComparison.Ordinal);
    }

    [Fact]
    public void WhoIs_SkipsSomebodyTheViewerCannotSee()
    {
        Fixture f = Setup();
        Character bob = f.Player("Bob");

        bob.InvisLevel = Levels.Immortal;

        Assert.Contains(
            InformationCommands.WhoIsNotFoundLine,
            f.Run("whois bob"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void WhoIs_WhenNobodyMatches_SaysSo()
    {
        Fixture f = Setup();

        Assert.Contains(
            InformationCommands.WhoIsNotFoundLine,
            f.Run("whois nobody"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void WhoIs_ColoursAClanLeaderDifferentlyFromAMember()
    {
        Fixture f = Setup();
        Character leader = f.Player("Leader");
        Character member = f.Player("Member");

        // Row 2 is a player-killing clan, which is the pair the colour split needs.
        leader.Clan = 2;
        leader.Clead = 2;
        member.Clan = 2;

        Assert.Contains("[{B Unused {x]", f.Run("whois leader"), StringComparison.Ordinal);
        Assert.Contains("[{b Unused {x]", f.Run("whois member"), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ count

    [Fact]
    public void Count_ReportsTheNumberOnAndThePeak()
    {
        Fixture f = Setup();

        f.Player("Bob");
        f.Player("Carol");

        string text = f.Run("count");

        Assert.Contains("There are {W3 {Bcharacters on", text, StringComparison.Ordinal);
        Assert.Contains("the most so far today", text, StringComparison.Ordinal);
        Assert.Equal(3, f.World.PeakPlayers);
    }

    [Fact]
    public void Count_ReportsAnEarlierPeak()
    {
        Fixture f = Setup();

        f.World.PeakPlayers = 9;

        Assert.Contains(
            "the most on today was {W9",
            f.Run("count"),
            StringComparison.Ordinal);
    }

    // --------------------------------------------------------------------- at

    [Fact]
    public void At_AsAMobile_Refuses()
    {
        Fixture f = Setup(level: Levels.MaxLevel);
        Character mobile = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);
        CommandContext context = new(mobile, f.World, f.Sink, new ScriptedRandom(0));

        // A mobile's trust is capped below hero, so the row gate answers Huh? first and the
        // handler's own refusal is only reachable by calling it.
        ImmortalTravelCommands.At(context, "3202 look");

        Assert.Contains(ImmortalTravelCommands.AtMobileLine, f.Sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void At_WithoutACommand_Asks()
    {
        Fixture f = Setup(level: Levels.MaxLevel);

        Assert.Contains(ImmortalTravelCommands.AtWhereWhatLine, f.Run("at 3202"), StringComparison.Ordinal);
    }

    [Fact]
    public void At_UnknownLocation_Refuses()
    {
        Fixture f = Setup(level: Levels.MaxLevel);

        Assert.Contains(ImmortalTravelCommands.NoSuchLocationLine, f.Run("at nowhere look"), StringComparison.Ordinal);
    }

    [Fact]
    public void At_RunsTheCommandAndReturnsHome()
    {
        Fixture f = Setup(level: Levels.MaxLevel);

        string text = f.Run("at 3202 look");

        Assert.Contains("The Far Room", text, StringComparison.Ordinal);
        Assert.Same(f.Here, f.Actor.InRoom);
    }

    [Fact]
    public void At_OnAPrivateRoom_Refuses()
    {
        Fixture f = Setup(level: Levels.Hero + 3);

        f.Far.Flags |= RoomFlags.Private;
        f.Player("Bob", f.Far);
        f.Player("Carol", f.Far);

        Assert.Contains(ImmortalTravelCommands.PrivateRoomLine, f.Run("at 3202 look"), StringComparison.Ordinal);
        Assert.Same(f.Here, f.Actor.InRoom);
    }

    // ------------------------------------------------------------------- goto

    [Fact]
    public void Goto_WithoutAnArgument_Asks()
    {
        Fixture f = Setup(level: Levels.Immortal);

        Assert.Contains(ImmortalTravelCommands.GotoWhereLine, f.Run("goto"), StringComparison.Ordinal);
    }

    [Fact]
    public void Goto_UnknownLocation_Refuses()
    {
        Fixture f = Setup(level: Levels.Immortal);

        Assert.Contains(ImmortalTravelCommands.NoSuchLocationLine, f.Run("goto nowhere"), StringComparison.Ordinal);
    }

    [Fact]
    public void Goto_MovesAndLooks()
    {
        Fixture f = Setup(level: Levels.Immortal);
        Character witness = f.Player("Witness", f.Far);

        string text = f.Run("goto 3202");

        Assert.Same(f.Far, f.Actor.InRoom);
        Assert.Contains("The Far Room", text, StringComparison.Ordinal);
        Assert.Contains("appears in a swirling mist", f.Sink.TextFor(witness), StringComparison.Ordinal);
    }

    [Fact]
    public void Goto_OnAPrivateRoom_Refuses()
    {
        Fixture f = Setup(level: Levels.Immortal);

        f.Far.Flags |= RoomFlags.Private;
        f.Player("Bob", f.Far);
        f.Player("Carol", f.Far);

        Assert.Contains(ImmortalTravelCommands.PrivateRoomLine, f.Run("goto 3202"), StringComparison.Ordinal);
        Assert.Same(f.Here, f.Actor.InRoom);
    }

    [Fact]
    public void Goto_StopsAFightOnTheWayOut()
    {
        Fixture f = Setup(level: Levels.Immortal);
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        f.Actor.Fighting = guard;
        guard.Fighting = f.Actor;

        f.Run("goto 3202");

        Assert.Null(f.Actor.Fighting);
    }

    // ---------------------------------------------------------- find_location

    [Fact]
    public void FindLocation_ResolvesARoomACharacterAndAnObject()
    {
        Fixture f = Setup(level: Levels.Immortal);
        Character bob = f.Player("Bob", f.Far);
        GameObject sword = f.Drop("sword", f.Far);
        CommandContext context = new(f.Actor, f.World, f.Sink, new ScriptedRandom(0));

        Assert.Same(f.Far, ImmortalTravelCommands.FindLocation(context, "3202"));
        Assert.Same(f.Far, ImmortalTravelCommands.FindLocation(context, "bob"));
        Assert.Same(f.Far, ImmortalTravelCommands.FindLocation(context, "sword"));
        Assert.Null(ImmortalTravelCommands.FindLocation(context, "nothing"));

        Assert.NotNull(sword);
        Assert.NotNull(bob);
    }

    private static Fixture Setup(int level = 20)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3201),
            CommandFixtures.CreateRoomData(3202, "The Far Room"));

        Room here = world.GetRoom(3201)!;
        Room far = world.GetRoom(3202)!;

        CommandFixtures.Link(here, Directions.North, far, "gate");

        Character actor = CommandFixtures.CreatePlayer(world, "Actor", here, level);
        actor.Sex = 1;

        return new Fixture(world, here, far, actor);
    }

    private sealed class Fixture(MudWorld world, Room here, Room far, Character actor)
    {
        public MudWorld World { get; } = world;

        public Room Here { get; } = here;

        public Room Far { get; } = far;

        public Character Actor { get; } = actor;

        public RecordingSink Sink { get; } = new();

        public Character Player(string name) => Player(name, Here);

        public Character Player(string name, Room room) =>
            CommandFixtures.CreatePlayer(World, name, room, level: 20);

        public GameObject Drop(string name, Room room)
        {
            ObjectData prototype = new()
            {
                Vnum = 5800 + World.GameObjects.Count,
                Name = "sword",
                ShortDescription = name,
                Description = "",
                ItemType = ItemTypes.Weapon,
                WearFlags = WearFlags.Take | WearFlags.Wield,
                Weight = 1,
                Level = 1,
            };

            World.AddObjectPrototype(prototype);

            GameObject item = GameObject.FromPrototype(prototype);

            World.AddGameObject(item);
            room.AddObject(item);

            return item;
        }

        public void Help(string keywords, string text) =>
            World.AddArea(new Area(new AreaHeader
            {
                FileName = "help-" + keywords + ".are",
                Name = "Help: " + keywords,
                MinVnum = 9100,
                MaxVnum = 9199,
            })
            {
                Helps =
                [
                    new HelpData
                    {
                        Level = 0,
                        Keywords = keywords,
                        Text = text,
                    },
                ],
            });

        public void AddArea(string name, string credits) =>
            World.AddArea(new Area(new AreaHeader
            {
                FileName = name.ToLowerInvariant() + ".are",
                Name = name,
                Credits = credits,
                MinVnum = 9000,
                MaxVnum = 9099,
            }));

        public string Run(string line) => RunAs(Actor, line);

        public string RunAs(Character ch, string line)
        {
            CommandContext context = new(ch, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(ch);
        }
    }
}
