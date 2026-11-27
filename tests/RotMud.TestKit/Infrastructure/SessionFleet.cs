using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Server.Net;

namespace RotMud.TestKit;

/// <summary>
/// Many live players at once, in one process: a world, a registry, and the directory the staff
/// verbs read, with a real session per character and only the socket absent.
/// </summary>
/// <remarks>
/// <para>
/// The scale cases need a crowd, and a crowd is the one thing a command fixture cannot build: the
/// ordinary case makes two characters and runs one line, while a listing, a fan-out, and a group
/// split change shape at two hundred. Building the crowd through the login flow would mean two
/// hundred sockets per case, so this registers sessions the way the loop's own attach path does and
/// leaves the wire to the end-to-end probe that owns it.
/// </para>
/// <para>
/// Every player lands in one room, because that is what makes <c>say</c> a fan-out worth asserting
/// and what a busy town square looks like. A case that wants players apart moves them: the world
/// and its rooms are public.
/// </para>
/// </remarks>
public sealed class SessionFleet : IDisposable
{
    private readonly List<DescriptorData> _sessions = [];
    private long _nextSessionId;

    /// <summary>Builds a fleet with one room and a registry, and nothing in either.</summary>
    public SessionFleet()
    {
        World = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(RoomVnum));
        Registry = new SessionRegistry();
        Directory = new SessionDirectory(Registry);
        Room = World.GetRoom(RoomVnum)!;
    }

    /// <summary>The vnum of the room every player starts in.</summary>
    public const int RoomVnum = 3101;

    /// <summary>The world the players stand in.</summary>
    public MudWorld World { get; }

    /// <summary>The registry the sessions are registered with.</summary>
    public SessionRegistry Registry { get; }

    /// <summary>The directory a staff verb reads, backed by <see cref="Registry"/>.</summary>
    public SessionDirectory Directory { get; }

    /// <summary>The room every player is placed in.</summary>
    public Room Room { get; }

    /// <summary>What was written to whom, across every command the fleet ran.</summary>
    public RecordingSink Sink { get; } = new();

    /// <summary>The players the fleet has placed, in the order they joined.</summary>
    public List<Character> Players { get; } = [];

    /// <summary>The sessions, one per player, in the order they joined.</summary>
    public IReadOnlyList<DescriptorData> Sessions => _sessions;

    /// <summary>
    /// Places a player in the common room and gives them a live session.
    /// </summary>
    /// <param name="name">Character name.</param>
    /// <param name="level">Character level.</param>
    /// <returns>The placed character.</returns>
    public Character Add(string name, int level = 1)
    {
        Character character = CommandFixtures.CreatePlayer(World, name, Room, level);
        DescriptorData session = new(++_nextSessionId, new ConnectionChannel(), new OutboundBuffer(), "127.0.0.1");

        _sessions.Add(session);
        Registry.Add(session);
        session.Character = character;
        Registry.BindCharacter(session);
        Players.Add(character);

        return character;
    }

    /// <summary>Places <paramref name="count"/> players named from a prefix.</summary>
    /// <param name="count">How many.</param>
    /// <param name="prefix">Name prefix; the number is appended.</param>
    /// <param name="level">Character level.</param>
    /// <returns>The placed characters, in the order they joined.</returns>
    public IReadOnlyList<Character> AddPlayers(int count, string prefix = "Player", int level = 1)
    {
        List<Character> added = new(count);

        for (int index = 0; index < count; index++)
        {
            added.Add(Add(prefix + index.ToString(System.Globalization.CultureInfo.InvariantCulture), level));
        }

        return added;
    }

    /// <summary>Runs one command line as a character, with the transport attached.</summary>
    /// <param name="actor">Character issuing the command.</param>
    /// <param name="line">Command line.</param>
    /// <param name="random">Gameplay generator, or null for a scripted zero.</param>
    /// <returns>Everything the command wrote, to anyone.</returns>
    public string Run(Character actor, string line, Random? random = null)
    {
        CommandContext context = new(actor, World, Sink, random ?? new ScriptedRandom(0), Directory);

        new Interpreter().Execute(context, line);
        return Sink.Text;
    }

    /// <summary>Every line written to one character since the last reset.</summary>
    /// <param name="target">Character to read.</param>
    /// <returns>That character's text.</returns>
    public string TextFor(Character target) => Sink.TextFor(target);

    /// <summary>How many characters received a line containing <paramref name="needle"/>.</summary>
    /// <param name="needle">Text to look for.</param>
    /// <returns>Count of distinct recipients.</returns>
    public int RecipientsOf(string needle) =>
        Sink.Writes
            .Where(write => write.Text.Contains(needle, StringComparison.Ordinal))
            .Select(write => write.Target)
            .Distinct(ReferenceEqualityComparer.Instance)
            .Count();

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (DescriptorData session in _sessions)
        {
            session.Dispose();
        }
    }
}
