using System.Globalization;
using System.Text;
using System.Text.Json;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.Core.Serialization;
using RotMud.IO.Area;
using RotMud.MobProg;

namespace RotMud.Headless;

/// <summary>
/// Replays a fixed command script against the shipped corpus and proves the save document
/// round-trips, without the server, the transport, or Roslyn.
/// </summary>
/// <remarks>
/// This is the proof that <c>RotMud.Core</c>, <c>RotMud.IO</c>, and <c>RotMud.Commands</c> are
/// Native AOT compatible: it uses the production loader, assembler, interpreter, and save
/// document, and it references none of the projects that cannot be AOT compiled.
/// </remarks>
public static class HeadlessRunner
{
    /// <summary>The gameplay seed, so a run is reproducible.</summary>
    public const int Seed = 1234;

    /// <summary>The Midgaard temple, the start room every login lands in.</summary>
    public const int StartRoomVnum = 3001;

    private static readonly DateTimeOffset SavedAt = new(2026, 11, 15, 9, 30, 0, TimeSpan.Zero);

    private static readonly string[] Commands = ["look", "inventory", "equipment", "exits", "say hello"];

    /// <summary>Runs the headless transcript and writes it to <paramref name="output"/>.</summary>
    /// <param name="root">A path inside the checkout, or the checkout root.</param>
    /// <param name="output">Destination for the transcript.</param>
    /// <returns>Zero when the transcript and the save round-trip succeeded.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    /// <exception cref="DirectoryNotFoundException">The corpus or the repository marker is missing.</exception>
    /// <exception cref="InvalidOperationException">The corpus, the start room, or the save document is unusable.</exception>
    public static int Run(string root, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        string repositoryRoot = FindRepositoryRoot(root);
        string areaDirectory = Path.Combine(repositoryRoot, "rot14-src", "area");

        if (!Directory.Exists(areaDirectory))
        {
            throw new DirectoryNotFoundException($"The corpus directory is missing: {areaDirectory}.");
        }

        IReadOnlyList<AreaFile> files = AreaCorpusLoader.LoadDirectory(areaDirectory);
        MudWorld world = WorldAssembler.Assemble(files);
        Room room = world.GetRoom(StartRoomVnum)
            ?? throw new InvalidOperationException($"The corpus has no start room {StartRoomVnum}.");

        Character character = CreateCharacter(world, room);
        using MobProgLibrary programs = MobProgLibrary.Compile(world);
        world.Programs = programs.Find;

        RecordingProgRuntime runtime = new();
        using MobProgSet synthetic = MobProgSet.Compile(
            "headless.are",
            [new MobProgData { Vnum = 1, Source = "say hello\nmob echo hello" }]);
        ProgContext programContext = new()
        {
            Character = character,
            Room = room,
            Runtime = runtime,
        };
        synthetic.Find(1)!(programContext);

        StringBuilder transcript = new();

        using (StringWriter writer = new(transcript, CultureInfo.InvariantCulture))
        {
            TranscriptSink sink = new(character, writer);
            Interpreter interpreter = new();
            CommandContext context = new(character, world, sink, new Random(Seed));

            writer.WriteLine(
                $"world: {world.Areas.Count} areas, {world.Rooms.Count} rooms, "
                + $"{world.MobilePrototypeCount} mobiles, {world.ObjectPrototypeCount} objects, "
                + $"{world.Diagnostics.Count} diagnostics");
            writer.WriteLine($"mobprogs: {programs.Count} programs, {programs.Failures.Count} failures");
            writer.WriteLine($"mobprog: {string.Join(" | ", runtime.Calls)}");

            foreach (string diagnostic in world.Diagnostics)
            {
                writer.WriteLine($"diagnostic: {diagnostic}");
            }

            foreach (string command in Commands)
            {
                writer.WriteLine($"> {command}");
                interpreter.Execute(context, command);
            }

            CharacterSaveData document = CharacterSaveData.FromCharacter(character, SavedAt);
            string json = JsonSerializer.Serialize(document, CharacterSaveJsonContext.Default.CharacterSaveData);
            CharacterSaveData restored = JsonSerializer.Deserialize(
                json,
                CharacterSaveJsonContext.Default.CharacterSaveData)
                ?? throw new InvalidOperationException("The save document did not deserialize.");

            Character roundTripped = new(world.NewCharacterId(), "Restored");
            restored.ApplyTo(roundTripped, world);

            if (!string.Equals(roundTripped.Name, character.Name, StringComparison.Ordinal)
                || roundTripped.Level != character.Level
                || roundTripped.Vitals.Hit != character.Vitals.Hit)
            {
                throw new InvalidOperationException("The save document did not round-trip.");
            }

            writer.WriteLine($"save: {json.Length} bytes, {restored.Items?.Count ?? 0} items, round-trip ok");
        }

        output.Write(Normalize(transcript.ToString()));
        return 0;
    }

    /// <summary>Finds the checkout root above a path.</summary>
    /// <param name="start">A file or directory inside the checkout.</param>
    /// <returns>The directory holding <c>RotMud.slnx</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="start"/> is blank.</exception>
    /// <exception cref="DirectoryNotFoundException">No checkout marker was found.</exception>
    public static string FindRepositoryRoot(string start)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(start);

        string full = Path.GetFullPath(start);
        DirectoryInfo? current = new(File.Exists(full) ? Path.GetDirectoryName(full)! : full);

        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "RotMud.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException($"Could not find RotMud.slnx above {start}.");
    }

    private static Character CreateCharacter(MudWorld world, Room room)
    {
        Character character = new(world.NewCharacterId(), "Headless")
        {
            Level = 1,
            Class = 0,
            Race = 1,
            Sex = 1,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
            ShortDescription = "the headless runner",
            LongDescription = "A headless runner stands here.",
            Description = "A headless runner.",
        };

        world.AddCharacter(character);
        room.AddCharacter(character);
        return character;
    }

    private static string Normalize(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\n\r", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');

    private sealed class RecordingProgRuntime : IProgRuntime
    {
        public List<string> Calls { get; } = [];

        public bool Test(in ProgContext context, int check, int actor, string operand, int comparison, int value) => true;

        public void Command(in ProgContext context, string line) => Calls.Add($"command:{line}");

        public void MobCommand(in ProgContext context, string line) => Calls.Add($"mob:{line}");
    }

    private sealed class TranscriptSink : ICommandSink
    {
        private readonly Character _actor;
        private readonly TextWriter _writer;

        public TranscriptSink(Character actor, TextWriter writer)
        {
            _actor = actor;
            _writer = writer;
        }

        public void Send(Character target, ReadOnlySpan<char> text)
        {
            if (ReferenceEquals(target, _actor))
            {
                _writer.Write(text);
            }
        }

        public void SendLine(Character target, ReadOnlySpan<char> text)
        {
            if (!ReferenceEquals(target, _actor))
            {
                return;
            }

            _writer.Write(text);

            if (text.Length == 0 || (text[^1] != '\n' && text[^1] != '\r'))
            {
                _writer.Write('\n');
            }
        }

        public void CloseSession(Character target)
        {
            if (ReferenceEquals(target, _actor))
            {
                _writer.WriteLine("<connection closed>");
            }
        }

        public void SaveCharacter(Character target)
        {
            if (ReferenceEquals(target, _actor))
            {
                _writer.WriteLine("<saved>");
            }
        }

        public void DeleteCharacter(Character target)
        {
        }

        public void SaveBoards(NoteBook book)
        {
        }

        public void LogReport(ReadOnlySpan<char> channel, Character author, ReadOnlySpan<char> text)
        {
        }

        public void SnoopLine(Character target, ReadOnlySpan<char> line)
        {
        }

        public void SaveWizards(WizList roster)
        {
        }

        public void LogCommand(Character author, ReadOnlySpan<char> line)
        {
        }

        public void Page(Character target, ReadOnlySpan<char> text) => SendLine(target, text);

        public bool BeginPasswordChange(Character target) => false;
    }
}
