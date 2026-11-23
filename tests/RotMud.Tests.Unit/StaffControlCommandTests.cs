using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers <c>force</c>, <c>snoop</c>, <c>switch</c>, <c>return</c>, and <c>log</c>: the five
/// verbs that reach across sessions.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class StaffControlCommandTests
{
    [Fact]
    public void Force_RefusesAMissingTargetOrLine()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("Force whom to do what?", f.Run(staff, "force"), StringComparison.Ordinal);
        Assert.Contains("Force whom to do what?", f.Run(staff, "force guard"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("force guard delete")]
    [InlineData("force guard reroll")]
    [InlineData("force guard mob")]
    [InlineData("force guard mo")]
    public void Force_RefusesTheWordsThatWouldUndoACharacter(string line)
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        f.Player("Guardian", f.Room, 5);

        Assert.Contains("That will NOT be done.", f.Run(staff, line), StringComparison.Ordinal);
    }

    [Fact]
    public void Force_OnThemselvesAnswersRightAway()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer", Levels.MaxLevel - 2);

        Assert.Contains("Aye aye, right away!", f.Run(staff, "force staffer say hello"), StringComparison.Ordinal);
    }

    [Fact]
    public void Force_RunsTheLineAsTheVictimAndTellsThemWhoDidIt()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character victim = f.Player("Victim", f.Room, 1);

        string output = f.Run(staff, "force victim title templar");

        Assert.StartsWith(" templar", victim.Title, StringComparison.Ordinal);
        Assert.Contains("Staffer forces you to 'title templar'.", f.Sink.TextFor(victim), StringComparison.Ordinal);
        Assert.Contains("Ok.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Force_RefusesATargetThatOutranksTheSpeaker()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer", Levels.MaxLevel - 1);
        f.Player("Equal", f.Room, Levels.MaxLevel - 1);

        Assert.Contains("Do it yourself!", f.Run(staff, "force equal wiznet on"), StringComparison.Ordinal);
    }

    [Fact]
    public void Force_AllNeedsDeityRank()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer", Levels.MaxLevel - 4);

        Assert.Contains("Not at your level!", f.Run(staff, "force all wiznet on"), StringComparison.Ordinal);
    }

    [Fact]
    public void Force_AllReachesEveryPlayerBelowTheSpeaker()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character low = f.Player("Low", f.Room, 10);
        Character high = f.Player("High", f.Room, 90);

        f.Run(staff, "force all title templar");

        Assert.StartsWith(" templar", low.Title, StringComparison.Ordinal);
        Assert.StartsWith(" templar", high.Title, StringComparison.Ordinal);
    }

    [Fact]
    public void Force_PlayersSkipsTheHeroes()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character mortal = f.Player("Mortal", f.Room, 10);
        Character hero = f.Player("Hero", f.Room, Levels.Hero);

        f.Run(staff, "force players title templar");

        // title writes a private field, so the room echo of a say cannot confuse the check.
        Assert.StartsWith(" templar", mortal.Title, StringComparison.Ordinal);
        Assert.Equal("", hero.Title);
    }

    [Fact]
    public void Force_GodsSkipsTheMortals()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character mortal = f.Player("Mortal", f.Room, 10);
        Character hero = f.Player("Hero", f.Room, Levels.Hero);

        f.Run(staff, "force gods title templar");

        Assert.Equal("", mortal.Title);
        Assert.StartsWith(" templar", hero.Title, StringComparison.Ordinal);
    }

    [Fact]
    public void Force_ReportsAMissingTarget()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("They aren't here.", f.Run(staff, "force nobody say hi"), StringComparison.Ordinal);
    }

    [Fact]
    public void Snoop_RequiresAName()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("Snoop whom?", f.Run(staff, "snoop"), StringComparison.Ordinal);
    }

    [Fact]
    public void Snoop_WithoutADirectoryOrASessionSaysSo()
    {
        Fixture without = new();
        Character staff = without.Staff("Staffer");
        without.Player("Target", without.Room, 1);

        Assert.Contains(
            "No descriptor to snoop.",
            without.Run(staff, "snoop target"),
            StringComparison.Ordinal);

        Fixture bare = new(directory: true);
        Character bareStaff = bare.Staff("Staffer");
        bare.Player("Target", bare.Room, 1);

        Assert.Contains(
            "No descriptor to snoop.",
            bare.Run(bareStaff, "snoop target"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Snoop_OnThemselvesCancelsEverything()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer");
        f.Session(staff);

        string output = f.Run(staff, "snoop staffer");

        Assert.Contains("Cancelling all snoops.", output, StringComparison.Ordinal);
        Assert.Contains(staff, f.Directory.ClearedSnoops);
    }

    [Fact]
    public void Snoop_RefusesATargetThatOutranksTheSpeaker()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer", Levels.MaxLevel - 2);
        Character target = f.Player("Target", f.Room, Levels.MaxLevel - 2);
        f.Session(target);

        Assert.Contains("You failed.", f.Run(staff, "snoop target"), StringComparison.Ordinal);
    }

    [Fact]
    public void Snoop_RefusesASnoopProofTargetBelowImplementor()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer", Levels.MaxLevel - 1);
        Character target = f.Player("Target", f.Room, 1);
        target.Comm = CommFlags.SnoopProof;
        f.Session(target);

        Assert.Contains("You failed.", f.Run(staff, "snoop target"), StringComparison.Ordinal);
    }

    [Fact]
    public void Snoop_ReportsABusyOrLoopingChain()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer");
        Character target = f.Player("Target", f.Room, 1);
        f.Session(target);

        f.Directory.NextSnoop = SnoopResult.Busy;
        Assert.Contains("Busy already.", f.Run(staff, "snoop target"), StringComparison.Ordinal);

        f.Directory.NextSnoop = SnoopResult.Loop;
        Assert.Contains("No snoop loops.", f.Run(staff, "snoop target"), StringComparison.Ordinal);
    }

    [Fact]
    public void Snoop_StartsAndTellsTheOtherStaff()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer", Levels.MaxLevel - 2);
        Character target = f.Player("Target", f.Room, 1);
        Character reader = f.Staff("Reader", Levels.MaxLevel - 2);
        reader.Wiznet = WiznetFlags.On | WiznetFlags.Snoops;
        f.Session(staff);
        f.Session(target);
        f.Session(reader);

        string output = f.Run(staff, "snoop target");

        Assert.Contains("Ok.", output, StringComparison.Ordinal);
        Assert.Single(f.Directory.SnoopCalls);
        Assert.Contains("Staffer starts snooping on Target", f.Sink.TextFor(reader), StringComparison.Ordinal);
    }

    [Fact]
    public void Switch_RequiresAName()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer");

        Assert.Contains("Switch into whom?", f.Run(staff, "switch"), StringComparison.Ordinal);
    }

    [Fact]
    public void Switch_RefusesAConnectedSpeakerWithoutASession()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer");
        f.Mobile("guard", "the guard");

        // No session is registered for the staffer, so the source returns in silence.
        Assert.Equal("", f.Run(staff, "switch guard").Trim());
    }

    [Fact]
    public void Switch_RefusesAPlayerTarget()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer");
        f.Player("Someone", f.Room, 1);
        f.Session(staff);

        Assert.Contains("You can only switch into mobiles.", f.Run(staff, "switch someone"), StringComparison.Ordinal);
    }

    [Fact]
    public void Switch_RefusesAMobileAboveTheSpeakersLevel()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer", Levels.MaxLevel - 1);
        Character mobile = f.Mobile("guard", "the guard");
        mobile.Level = Levels.MaxLevel;
        f.Session(staff);

        Assert.Contains(
            "That character is too powerful for you to handle.",
            f.Run(staff, "switch guard"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Switch_RefusesABodyAlreadyInUse()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer");
        Character mobile = f.Mobile("guard", "the guard");
        f.Session(staff);
        f.Session(mobile);

        Assert.Contains("Character in use.", f.Run(staff, "switch guard"), StringComparison.Ordinal);
    }

    [Fact]
    public void Switch_CopiesTheCommWordAndPromptIntoTheBody()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer");
        staff.Comm = CommFlags.Prompt;
        staff.Prompt = "<%hhp>";
        Character mobile = f.Mobile("guard", "the guard");
        f.Session(staff);

        string output = f.Run(staff, "switch guard");

        Assert.Contains("Ok.", f.Sink.TextFor(mobile), StringComparison.Ordinal);
        Assert.Equal(CommFlags.Prompt, mobile.Comm);
        Assert.Equal("<%hhp>", mobile.Prompt);
        Assert.Equal(staff, mobile.Original);
        Assert.Single(f.Directory.Switches);

        // The reply goes to the body, which is the connection that is now in play.
        Assert.Equal("", output.Trim());
    }

    [Fact]
    public void Switch_RefusesWhenAlreadyPuppetingABody()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer");
        Character busy = f.Mobile("puppet", "the puppet");
        busy.Original = staff;
        f.Mobile("guard", "the guard");
        f.Session(staff);

        Assert.Contains("You are already switched.", f.Run(staff, "switch guard"), StringComparison.Ordinal);
    }

    [Fact]
    public void Return_RefusesABodyNobodyIsDriving()
    {
        Fixture f = new(directory: true);
        Character mobile = f.Mobile("guard", "the guard");
        f.Session(mobile);

        // The row is immortal at the table, so a plain mobile cannot reach the handler
        // through the interpreter and the refusal is checked directly.
        StaffControlCommands.Return(f.Context(mobile), default);

        Assert.Contains("You aren't switched.", f.Sink.TextFor(mobile), StringComparison.Ordinal);
    }

    [Fact]
    public void Return_GivesTheBodyBackAndClearsThePrompt()
    {
        Fixture f = new(directory: true);
        Character staff = f.Staff("Staffer");
        Character mobile = f.Mobile("guard", "the guard");
        mobile.Original = staff;
        mobile.Prompt = "<%hhp>";
        f.Session(mobile);
        f.Session(staff);

        string output = f.Run(mobile, "return");

        Assert.Contains("You return to your original body.", output, StringComparison.Ordinal);
        Assert.Null(mobile.Original);
        Assert.Equal("", mobile.Prompt);
        Assert.Contains(mobile, f.Directory.Returns);
    }

    [Fact]
    public void Log_TogglesTheGlobalSwitchBothWays()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("Log ALL on.", f.Run(staff, "log all"), StringComparison.Ordinal);
        Assert.True(f.World.LogAllCommands);

        Assert.Contains("Log ALL off.", f.Run(staff, "log all"), StringComparison.Ordinal);
        Assert.False(f.World.LogAllCommands);
    }

    [Fact]
    public void Log_RefusesAMobile()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        f.Mobile("guard", "the guard");

        Assert.Contains("Not on NPC's.", f.Run(staff, "log guard"), StringComparison.Ordinal);
    }

    [Fact]
    public void Log_TogglesTheFlagOnAPlayer()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character victim = f.Player("Victim", f.Room, 1);

        Assert.Contains("LOG set.", f.Run(staff, "log victim"), StringComparison.Ordinal);
        Assert.True(((ulong)victim.Act & (ulong)PlayerFlags.Log) != 0);

        Assert.Contains("LOG removed.", f.Run(staff, "log victim"), StringComparison.Ordinal);
        Assert.True(((ulong)victim.Act & (ulong)PlayerFlags.Log) == 0);
    }

    [Fact]
    public void Log_RequiresAName()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");

        Assert.Contains("Log whom?", f.Run(staff, "log"), StringComparison.Ordinal);
    }

    [Fact]
    public void LoggedCommandsReachTheSinkAndTheSnooper()
    {
        Fixture f = new();
        Character staff = f.Staff("Staffer");
        Character victim = f.Player("Victim", f.Room, 1);
        victim.Act |= (ActFlags)PlayerFlags.Log;

        f.Run(victim, "look");

        Assert.Contains(victim, f.Sink.LoggedCommands.ConvertAll(entry => entry.Author));
        Assert.Contains("look", f.Sink.LoggedCommands.ConvertAll(entry => entry.Line));
        Assert.Contains(victim, f.Sink.Snooped.ConvertAll(entry => entry.Target));

        _ = staff;
    }

    private sealed class Fixture
    {
        private readonly MudWorld _world = new();
        private readonly bool _attachDirectory;

        public Fixture(bool directory = false)
        {
            _attachDirectory = directory;

            Area area = new(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 3000,
                MaxVnum = 3999,
            })
            {
                Rooms = [new RoomData { Vnum = 3001, Name = "First", Description = "A room." }],
            };

            _world.AddArea(area);
            Room = _world.GetRoom(3001)!;
        }

        public MudWorld World => _world;

        public RecordingSink Sink { get; } = new();

        public Room Room { get; }

        /// <summary>The transport stand-in. It is only handed to the context when asked for.</summary>
        public FakeDirectory Directory { get; } = new();

        public Character Staff(string name, int level = Levels.MaxLevel) =>
            CommandFixtures.CreatePlayer(_world, name, Room, level);

        public Character Player(string name, Room room, int level) =>
            CommandFixtures.CreatePlayer(_world, name, room, level);

        public Character Mobile(string name, string shortDescription) =>
            CommandFixtures.CreateMobile(_world, name, shortDescription, Room);

        /// <summary>Registers a session, which is what the directory reports as "connected".</summary>
        public void Session(Character character) => Directory.Connected.Add(character);

        public CommandContext Context(Character actor) =>
            new(actor, _world, Sink, new ScriptedRandom(0), _attachDirectory ? Directory : null);

        public string Run(Character actor, string line)
        {
            CommandContext context = new(
                actor,
                _world,
                Sink,
                new ScriptedRandom(0),
                _attachDirectory ? Directory : null);

            new Interpreter().Execute(context, line);
            return Sink.TextFor(actor);
        }
    }

    /// <summary>
    /// A directory that records what was asked of it, so the tests can assert on the
    /// transport half of snoop and switch without standing up a socket.
    /// </summary>
    private sealed class FakeDirectory : IConnectionDirectory
    {
        public HashSet<Character> Connected { get; } = [];

        /// <summary>Session numbers asked to close, in order.</summary>
        public List<long> Disconnected { get; } = [];

        public bool Disconnect(long sessionId)
        {
            Disconnected.Add(sessionId);
            return true;
        }

        public List<(Character Watcher, Character Target)> SnoopCalls { get; } = [];

        public List<Character> ClearedSnoops { get; } = [];

        public List<(Character Staff, Character Body)> Switches { get; } = [];

        public List<Character> Returns { get; } = [];

        public SnoopResult NextSnoop { get; set; } = SnoopResult.Started;

        public IReadOnlyList<SessionInfo> Snapshot()
        {
            SessionInfo[] sessions = new SessionInfo[Connected.Count];
            int index = 0;

            foreach (Character character in Connected)
            {
                sessions[index++] = new SessionInfo(index, character, 3, "127.0.0.1");
            }

            return sessions;
        }

        public bool HasSession(Character character) => Connected.Contains(character);

        public SnoopResult Snoop(Character watcher, Character target)
        {
            SnoopCalls.Add((watcher, target));
            return NextSnoop;
        }

        public void ClearSnoops(Character watcher) => ClearedSnoops.Add(watcher);

        public bool SwitchInto(Character staff, Character mobile)
        {
            Switches.Add((staff, mobile));
            mobile.Original = staff;
            return true;
        }

        public bool ReturnToBody(Character body)
        {
            Returns.Add(body);
            body.Original = null;
            return true;
        }
    }
}
