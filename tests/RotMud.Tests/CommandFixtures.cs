using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.Core.Flags;

namespace RotMud.Tests;

/// <summary>
/// An <see cref="ICommandSink"/> that records what each character was sent, so
/// command tests can assert on text without a connection.
/// </summary>
internal sealed class RecordingSink : ICommandSink
{
    private readonly List<(Character Target, string Text, bool Line)> _writes = [];

    /// <summary>Every write in order.</summary>
    public IReadOnlyList<(Character Target, string Text, bool Line)> Writes => _writes;

    /// <summary>Characters whose sessions were asked to close, in order.</summary>
    public List<Character> ClosedSessions { get; } = [];

    /// <summary>Characters handed to the persistence hook, in order.</summary>
    public List<Character> SavedCharacters { get; } = [];

    /// <summary>Characters whose stored record was queued for removal, in order.</summary>
    public List<Character> DeletedCharacters { get; } = [];

    /// <summary>All text written to any character, with line breaks normalized to <c>\n</c>.</summary>
    public string Text => string.Concat(_writes.Select(write => write.Line ? write.Text + "\n" : write.Text));

    /// <inheritdoc />
    public void Send(Character target, ReadOnlySpan<char> text) =>
        _writes.Add((target, text.ToString(), false));

    /// <inheritdoc />
    public void SendLine(Character target, ReadOnlySpan<char> text) =>
        _writes.Add((target, text.ToString(), true));

    /// <inheritdoc />
    public void CloseSession(Character target) => ClosedSessions.Add(target);

    /// <inheritdoc />
    public void SaveCharacter(Character target) => SavedCharacters.Add(target);

    /// <inheritdoc />
    public void DeleteCharacter(Character target) => DeletedCharacters.Add(target);

    /// <summary>How many times a board write was queued.</summary>
    public int BoardSaves { get; private set; }

    /// <summary>Report lines filed through the sink, in order.</summary>
    public List<(string Channel, string Author, string Text)> Reports { get; } = [];

    /// <inheritdoc />
    public void SaveBoards(NoteBook book) => BoardSaves++;

    /// <summary>How many times a roster write was queued.</summary>
    public int WizardSaves { get; private set; }

    /// <inheritdoc />
    public void SaveWizards(WizList roster) => WizardSaves++;

    /// <inheritdoc />
    public void LogReport(ReadOnlySpan<char> channel, Character author, ReadOnlySpan<char> text) =>
        Reports.Add((channel.ToString(), author.Name, text.ToString()));

    /// <summary>Lines copied to a snooper, in order.</summary>
    public List<(Character Target, string Line)> Snooped { get; } = [];

    /// <summary>Lines written to the server log, in order.</summary>
    public List<(Character Author, string Line)> LoggedCommands { get; } = [];

    /// <inheritdoc />
    public void SnoopLine(Character target, ReadOnlySpan<char> line) =>
        Snooped.Add((target, line.ToString()));

    /// <inheritdoc />
    public void LogCommand(Character author, ReadOnlySpan<char> line) =>
        LoggedCommands.Add((author, line.ToString()));

    /// <summary>Characters whose text was handed to the pager, in order.</summary>
    public List<Character> Paged { get; } = [];

    /// <inheritdoc />
    public void Page(Character target, ReadOnlySpan<char> text)
    {
        Paged.Add(target);
        _writes.Add((target, text.ToString(), false));
    }

    /// <summary>Whether the sink pretends to have a credential store behind it.</summary>
    public bool HasCredentialStore { get; set; }

    /// <summary>Characters who asked to change their password, in order.</summary>
    public List<Character> PasswordChanges { get; } = [];

    /// <inheritdoc />
    public bool BeginPasswordChange(Character target)
    {
        PasswordChanges.Add(target);
        return HasCredentialStore;
    }

    /// <summary>Forgets every write, so one test can assert on a second command's output.</summary>
    public void Reset()
    {
        _writes.Clear();
        Paged.Clear();
    }

    /// <summary>All text written to one character.</summary>
    /// <param name="target">Character to filter on.</param>
    /// <returns>Concatenated text.</returns>
    public string TextFor(Character target) =>
        string.Concat(_writes
            .Where(write => ReferenceEquals(write.Target, target))
            .Select(write => write.Line ? write.Text + "\n" : write.Text));
}

/// <summary>
/// An <see cref="IServerControl"/> that records what a verb asked the host to do.
/// </summary>
internal sealed class FakeServerControl : IServerControl
{
    /// <summary>Halts requested, in order.</summary>
    public List<(ServerHalt Halt, string Message)> Halts { get; } = [];

    /// <inheritdoc />
    public bool WizardLock { get; private set; }

    /// <inheritdoc />
    public bool NewPlayerLock { get; private set; }

    /// <inheritdoc />
    public int RebootCounter { get; private set; } = 1440;

    /// <inheritdoc />
    public void SetWizardLock(bool locked) => WizardLock = locked;

    /// <inheritdoc />
    public void SetNewPlayerLock(bool locked) => NewPlayerLock = locked;

    /// <inheritdoc />
    public void SetRebootCounter(int ticks) => RebootCounter = ticks;

    /// <inheritdoc />
    public void Halt(ServerHalt halt, ReadOnlySpan<char> message) =>
        Halts.Add((halt, message.ToString()));
}

/// <summary>Small world builders for command tests.</summary>
internal static class CommandFixtures
{
    /// <summary>Runs a line through a fresh interpreter and returns the recorded output.</summary>
    /// <param name="world">World to run in.</param>
    /// <param name="character">Acting character.</param>
    /// <param name="line">Command line.</param>
    /// <returns>Recorded output text.</returns>
    public static string Run(MudWorld world, Character character, string line, Random? generator = null)
    {
        RecordingSink sink = new();
        CommandContext context = new(character, world, sink, generator);
        new Interpreter().Execute(context, line);
        return sink.Text;
    }

    /// <summary>Builds a world from room prototypes.</summary>
    /// <param name="rooms">Room prototypes to register.</param>
    /// <returns>A world whose rooms are wrapped and indexed.</returns>
    public static MudWorld CreateWorld(params RoomData[] rooms)
    {
        MudWorld world = new();
        Area area = new(new AreaHeader
        {
            FileName = "test.are",
            Name = "Test",
            MinVnum = 3000,
            MaxVnum = 3999,
        })
        {
            Rooms = [.. rooms],
        };

        world.AddArea(area);
        return world;
    }

    /// <summary>Builds one room prototype.</summary>
    /// <param name="vnum">Room vnum.</param>
    /// <param name="name">Room title.</param>
    /// <param name="description">Room description.</param>
    /// <param name="sectorType">Sector type.</param>
    /// <param name="flags">Room flags.</param>
    /// <param name="healRate">Health and movement regeneration rate in ninetieths.</param>
    /// <param name="manaRate">Mana regeneration rate in ninetieths.</param>
    /// <returns>A room prototype.</returns>
    public static RoomData CreateRoomData(
        int vnum,
        string name = "The Test Room",
        string description = "A plain room.\n\r",
        int sectorType = Sectors.Inside,
        RoomFlags flags = RoomFlags.None,
        int healRate = 100,
        int manaRate = 100) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            Description = description,
            SectorType = sectorType,
            Flags = flags,
            HealRate = healRate,
            ManaRate = manaRate,
        };

    /// <summary>Places a player character in a room.</summary>
    /// <param name="world">World to register the character in.</param>
    /// <param name="name">Character name.</param>
    /// <param name="room">Starting room.</param>
    /// <param name="level">Character level.</param>
    /// <returns>The placed character.</returns>
    public static Character CreatePlayer(MudWorld world, string name, Room room, int level = 1)
    {
        Character character = new(world.NewCharacterId(), name)
        {
            Level = level,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        world.AddCharacter(character);
        room.AddCharacter(character);
        return character;
    }

    /// <summary>Instances a mobile character in a room.</summary>
    /// <param name="world">World to register the character in.</param>
    /// <param name="name">Keyword list.</param>
    /// <param name="shortDescription">Short description shown in room lists.</param>
    /// <param name="room">Starting room.</param>
    /// <returns>The placed mobile.</returns>
    public static Character CreateMobile(MudWorld world, string name, string shortDescription, Room room)
    {
        Character character = new(world.NewCharacterId(), name)
        {
            Act = ActFlags.IsNpc,
            ShortDescription = shortDescription,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        world.AddCharacter(character);
        room.AddCharacter(character);
        return character;
    }

    /// <summary>Wires an exit between two runtime rooms.</summary>
    /// <param name="from">Source room.</param>
    /// <param name="direction">Direction index.</param>
    /// <param name="to">Destination room.</param>
    /// <param name="keywords">Door keywords.</param>
    /// <param name="flags">Door state.</param>
    /// <param name="key">Key vnum, or a negative value for a door with no lock.</param>
    public static void Link(
        Room from,
        int direction,
        Room to,
        string keywords = "door",
        ExitFlags flags = ExitFlags.None,
        int key = 0)
    {
        from.Exits[direction] = new Exit(new DoorData
        {
            Direction = direction,
            Keywords = keywords,
            Description = "",
            ExitInfo = flags,
            Key = key,
        })
        {
            ToRoom = to,
        };
    }
}
