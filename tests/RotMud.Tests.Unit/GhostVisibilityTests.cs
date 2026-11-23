using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// The five readers of <see cref="Character.GhostLevel"/> that 2.65a unblocked: the room look,
/// <c>peek</c>, <c>where</c>, <c>scan</c>, and the <c>who</c> tag.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class GhostVisibilityTests
{
    [Fact]
    public void Scan_HidesAGhostFromAReaderBelowItsLevel()
    {
        Fixture fixture = new();
        Character watcher = fixture.Mortal("Novice");
        Character ghost = fixture.Ghost("Staffer", level: 104);

        Assert.DoesNotContain(ghost.Name, Run(fixture, watcher, "scan"), StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_ShowsAGhostToAReaderAtItsLevel()
    {
        Fixture fixture = new();
        Character watcher = fixture.Immortal("Peer", level: 104);
        Character ghost = fixture.Ghost("Staffer", level: 104);

        Assert.Contains(ghost.Name, Run(fixture, watcher, "scan"), StringComparison.Ordinal);
    }

    [Fact]
    public void Where_HidesAGhostFromThePlayerList()
    {
        Fixture fixture = new();
        Character watcher = fixture.Mortal("Novice");
        fixture.Ghost("Staffer", level: 104);

        string text = Run(fixture, watcher, "where");

        // The reader lists themselves, as the source's descriptor loop does, so the ghost is the
        // only name that should be missing.
        Assert.Contains("Novice", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Staffer", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Where_HidesAGhostFromANamedSearch()
    {
        Fixture fixture = new();
        Character watcher = fixture.Mortal("Novice");
        fixture.Ghost("Staffer", level: 104);

        Assert.Contains(
            "You didn't find any",
            Run(fixture, watcher, "where Staffer"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Who_TagsAGhostForAReaderAtItsLevel()
    {
        Fixture fixture = new();
        Character watcher = fixture.Immortal("Peer", level: 110);
        fixture.Ghost("Staffer", level: 104);

        Assert.Contains("(Ghost) ", Run(fixture, watcher, "who"), StringComparison.Ordinal);
    }

    [Fact]
    public void Who_DoesNotTagAGhostForAReaderBelowIt()
    {
        Fixture fixture = new();
        Character watcher = fixture.Mortal("Novice");
        fixture.Ghost("Staffer", level: 104);

        string text = Run(fixture, watcher, "who");

        Assert.Contains("Staffer", text, StringComparison.Ordinal);
        Assert.DoesNotContain("(Ghost) ", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Peek_DoesNotAnnounceAGhostToALowTrustTarget()
    {
        Fixture fixture = new();
        Character ghost = fixture.Ghost("Staffer", level: 104);
        Character target = fixture.Mortal("Novice");

        Run(fixture, ghost, "peek Novice");

        Assert.DoesNotContain(
            "peers intently",
            fixture.LastTextFor(target),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Peek_AnnouncesAnOrdinaryPeekerToTheTarget()
    {
        Fixture fixture = new();
        Character peeker = fixture.Immortal("Peer", level: 104);
        Character target = fixture.Mortal("Novice");

        Run(fixture, peeker, "peek Novice");

        Assert.Contains(
            "Peer peers intently at you.",
            fixture.LastTextFor(target),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Look_AnnouncesTheLookToTheTarget()
    {
        Fixture fixture = new();
        Character watcher = fixture.Mortal("Novice");
        Character target = fixture.Mortal("Target");

        Run(fixture, watcher, "look Target");

        Assert.Contains("Novice looks at you.", fixture.LastTextFor(target), StringComparison.Ordinal);
    }

    [Fact]
    public void Look_DoesNotAnnounceAGhostToALowTrustTarget()
    {
        Fixture fixture = new();
        Character ghost = fixture.Ghost("Staffer", level: 104);
        Character target = fixture.Mortal("Target");

        Run(fixture, ghost, "look Target");

        Assert.DoesNotContain(
            "looks at you.",
            fixture.LastTextFor(target),
            StringComparison.Ordinal);
    }

    private static string Run(Fixture fixture, Character character, string line) =>
        fixture.Run(character, line).Text;

    private sealed class Fixture
    {
        public Fixture()
        {
            World = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
            Room = World.Rooms[0];
        }

        public MudWorld World { get; }

        public Room Room { get; }

        private readonly Dictionary<Character, string> _lastText = [];

        public Character Immortal(string name, int level) =>
            CommandFixtures.CreatePlayer(World, name, Room, level);

        public Character Mortal(string name) =>
            CommandFixtures.CreatePlayer(World, name, Room, level: 5);

        public Character Ghost(string name, int level)
        {
            Character ghost = Immortal(name, level);
            ghost.GhostLevel = level;
            return ghost;
        }

        public RecordingSink Run(Character character, string line)
        {
            RecordingSink sink = new();
            new Interpreter().Execute(new CommandContext(character, World, sink), line);

            foreach (Character witness in World.Characters)
            {
                _lastText[witness] = sink.TextFor(witness);
            }

            return sink;
        }

        public string LastTextFor(Character character) =>
            _lastText.TryGetValue(character, out string? text) ? text : "";
    }
}
