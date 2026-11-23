using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>sockets</c>, the staff listing of live connections, and the connection
/// directory it reads.
/// </summary>
/// <remarks>
/// The routine walks a copied list rather than the transport, so a stand-in
/// directory is all the command needs: the real one is three lines over the session
/// registry. The filters are the interesting part, and each has a case.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SocketsCommandTests
{
    [Fact]
    public void Sockets_WithoutATransport_SaysSo()
    {
        Fixture f = Setup(withDirectory: false);

        Assert.Contains(SocketsCommand.NoTransportLine, f.Run("sockets"), StringComparison.Ordinal);
    }

    [Fact]
    public void Sockets_ListsAConnectionWithItsStateAndHost()
    {
        Fixture f = Setup();
        Character bob = f.Player("Bob");

        f.Directory.Add(3, bob, state: 0, host: "10.0.0.7");

        string text = f.Run("sockets");

        Assert.Contains("[  3  0] Bob@10.0.0.7", text, StringComparison.Ordinal);
        Assert.Contains("1 user", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Sockets_CountsInThePlural()
    {
        Fixture f = Setup();

        f.Directory.Add(1, f.Player("Bob"), state: 0, host: "a");
        f.Directory.Add(2, f.Player("Carol"), state: 0, host: "b");

        Assert.Contains("2 users", f.Run("sockets"), StringComparison.Ordinal);
    }

    [Fact]
    public void Sockets_SkipsAConnectionWithNoCharacter()
    {
        Fixture f = Setup();

        f.Directory.Add(4, null, state: 1, host: "c");

        Assert.Contains(
            SocketsCommand.NoOneConnectedLine,
            f.Run("sockets"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Sockets_SkipsAMobile()
    {
        Fixture f = Setup();
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        f.Directory.Add(5, guard, state: 0, host: "d");

        Assert.Contains(
            SocketsCommand.NoOneConnectedLine,
            f.Run("sockets"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Sockets_SkipsAnybodyAboveTheReadersLevel()
    {
        Fixture f = Setup();
        Character senior = f.Player("Senior", level: Levels.Implementor);

        f.Directory.Add(6, senior, state: 0, host: "e");

        Assert.Contains(
            SocketsCommand.NoOneConnectedLine,
            f.Run("sockets"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Sockets_SkipsSomebodyTheReaderCannotSee()
    {
        Fixture f = Setup();
        Character hidden = f.Player("Hidden");

        hidden.InvisLevel = Levels.Implementor;
        f.Directory.Add(7, hidden, state: 0, host: "f");

        Assert.Contains(
            SocketsCommand.NoOneConnectedLine,
            f.Run("sockets"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Sockets_A_NameFiltersTheList()
    {
        Fixture f = Setup();

        f.Directory.Add(8, f.Player("Bob"), state: 0, host: "g");
        f.Directory.Add(9, f.Player("Carol"), state: 0, host: "h");

        string text = f.Run("sockets car");

        Assert.Contains("Carol", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Bob", text, StringComparison.Ordinal);
        Assert.Contains("1 user", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Sockets_An_UnknownName_FindsNobody()
    {
        Fixture f = Setup();

        f.Directory.Add(10, f.Player("Bob"), state: 0, host: "i");

        Assert.Contains(
            SocketsCommand.NoOneConnectedLine,
            f.Run("sockets nobody"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Sockets_IsImmortalGatedAtTheTable()
    {
        Fixture f = Setup(level: 20);

        Assert.Contains("Huh?", f.Run("sockets"), StringComparison.Ordinal);
    }

    private static Fixture Setup(int level = Levels.Immortal, bool withDirectory = true)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3601));
        Room here = world.GetRoom(3601)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", here, level);

        return new Fixture(world, here, actor, withDirectory);
    }

    private sealed class Fixture(MudWorld world, Room here, Character actor, bool withDirectory)
    {
        public MudWorld World { get; } = world;

        public Room Here { get; } = here;

        public Character Actor { get; } = actor;

        public RecordingSink Sink { get; } = new();

        public FakeDirectory Directory { get; } = new();

        public Character Player(string name, int level = 20) =>
            CommandFixtures.CreatePlayer(World, name, Here, level);

        public string Run(string line)
        {
            CommandContext context = new(
                Actor,
                World,
                Sink,
                new ScriptedRandom(0),
                withDirectory ? Directory : null);
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }

    private sealed class FakeDirectory : IConnectionDirectory
    {
        private readonly List<SessionInfo> _sessions = [];

        public bool Disconnect(long sessionId) =>
            _sessions.Exists(session => session.Id == sessionId);

        public void Add(long id, Character? character, int state, string host) =>
            _sessions.Add(new SessionInfo(id, character, state, host));

        public IReadOnlyList<SessionInfo> Snapshot() => _sessions;

        public bool HasSession(Character character) =>
            _sessions.Exists(session => ReferenceEquals(session.Character, character));

        public SnoopResult Snoop(Character watcher, Character target) => SnoopResult.Started;

        public void ClearSnoops(Character watcher)
        {
        }

        public bool SwitchInto(Character staff, Character mobile) => true;

        public bool ReturnToBody(Character body) => true;
    }
}
