using System.Buffers;
using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.World;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.IO.Ansi;
using RotMud.IO.Lexing;
using RotMud.MobProg;
using RotMud.Server.Diagnostics;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.TestKit;

namespace RotMud.Tests.Performance;

/// <summary>
/// Allocation budgets for the hot paths k6 cannot see. The hot-path cases are zero-byte
/// ratchets. The construction cases pin the unavoidable object allocation while proving the
/// five object values and twelve room exits no longer rent separate arrays.
/// </summary>
[Trait("Suite", "Performance")]
[Trait("Speed", "Fast")]
public class AllocationBudgetTests
{
    private const string LexerSource =
        "#3000\nA room~\nA description of the room.~\n0 0 0\nD0\ndoor~\ndoor~\n1 0 3001\nS\n";

    private const string AnsiSource =
        "{WYou are {Rburning{W!{x A plain sentence with no tokens at all.";

    private const string FrameSource = "look guard\nnorth\nsay hello\r\nkill goblin\n";

    private readonly ITestOutputHelper _output;

    public AllocationBudgetTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void DispatchStaysWithinItsBudget()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character character = CommandFixtures.CreatePlayer(world, "Tester", room);
        Interpreter interpreter = new();
        CommandContext context = new(character, world, new NullSink(), new Random(1));

        for (int warm = 0; warm < 3; warm++)
        {
            interpreter.Execute(context, "look");
        }

        long allocated = Measure(() => interpreter.Execute(context, "look"), iterations: 50);
        _output.WriteLine($"dispatch: {allocated} bytes/command");

        Assert.True(allocated <= Budget.Dispatch, $"dispatch allocated {allocated} bytes/command");
    }

    [Fact]
    public void CommandCanonicalizationStaysWithinItsBudget()
    {
        CommandInput input = new();
        char[] buffer = new char[CommandInput.MaxInputLength];

        for (int warm = 0; warm < 3; warm++)
        {
            _ = input.Canonicalize("look guard", buffer, out _);
        }

        long allocated = Measure(
            () => _ = input.Canonicalize("look guard", buffer, out _),
            iterations: 50);

        _output.WriteLine($"command input: {allocated} bytes/line");

        Assert.True(
            allocated <= Budget.Canonicalize,
            $"Canonicalize allocated {allocated} bytes/line");
    }

    [Fact]
    public void FrameSplittingStaysWithinItsBudget()
    {
        CommandInput input = new();
        char[] scratch = new char[CommandInput.MaxInputLength];

        for (int warm = 0; warm < 3; warm++)
        {
            _ = CanonicalizeFrame(input, FrameSource, scratch);
        }

        long allocated = Measure(
            () => _ = CanonicalizeFrame(input, FrameSource, scratch),
            iterations: 50);

        _output.WriteLine($"frame split + canonicalise: {allocated} bytes/frame");

        Assert.True(
            allocated <= Budget.FrameSplit,
            $"frame splitting allocated {allocated} bytes/frame");
    }

    [Fact]
    public void KeywordResolutionStaysWithinItsBudget()
    {
        for (int warm = 0; warm < 3; warm++)
        {
            _ = KeywordResolver.IsName("gua", "guard city");
            _ = KeywordResolver.IsExactName("guard", "guard city");
        }

        long allocated = Measure(
            () =>
            {
                _ = KeywordResolver.IsName("gua", "guard city");
                _ = KeywordResolver.IsExactName("guard", "guard city");
            },
            iterations: 100);

        _output.WriteLine($"keyword resolution: {allocated} bytes/pair");

        Assert.True(
            allocated <= Budget.KeywordResolution,
            $"keyword resolution allocated {allocated} bytes/pair");
    }

    [Fact]
    public void LexingStaysWithinItsBudget()
    {
        for (int warm = 0; warm < 3; warm++)
        {
            _ = Scan();
        }

        long allocated = Measure(() => _ = Scan(), iterations: 100);
        _output.WriteLine($"lexing: {allocated} bytes/scan");

        Assert.True(allocated <= Budget.Lexing, $"lexing allocated {allocated} bytes/scan");
    }

    [Fact]
    public void PromptWritingStaysWithinItsBudget()
    {
        using DescriptorData session = new(1, new ConnectionChannel(), new OutboundBuffer(), "bench");
        PromptWriter writer = new();

        for (int warm = 0; warm < 3; warm++)
        {
            writer.WriteText(session, AnsiSource);
            session.Staging.Reset();
        }

        long allocated = Measure(
            () =>
            {
                writer.WriteText(session, AnsiSource);
                session.Staging.Reset();
            },
            iterations: 50);

        _output.WriteLine($"prompt: {allocated} bytes/write");

        Assert.True(allocated <= Budget.Prompt, $"prompt writing allocated {allocated} bytes/write");
    }

    [Fact]
    public void AnsiTransformStaysWithinItsBudget()
    {
        ArrayBufferWriter<byte> output = new(512);

        for (int warm = 0; warm < 3; warm++)
        {
            output.Clear();
            AnsiParser.Write(AnsiSource, output, AnsiColorState.Default);
        }

        long allocated = Measure(
            () =>
            {
                output.Clear();
                AnsiParser.Write(AnsiSource, output, AnsiColorState.Default);
            },
            iterations: 100);

        _output.WriteLine($"ansi: {allocated} bytes/write");

        Assert.True(allocated <= Budget.Ansi, $"ANSI transform allocated {allocated} bytes/write");
    }

    [Fact]
    public void ViolenceUpdateStaysWithinItsBudget()
    {
        MudWorld world = CreateCrowd(1_000);
        Fight fight = new(world, new NullSink(), new Random(1));

        for (int warm = 0; warm < 3; warm++)
        {
            fight.ViolenceUpdate();
        }

        long allocated = Measure(() => fight.ViolenceUpdate(), iterations: 5);
        _output.WriteLine($"violence update (1000 characters): {allocated} bytes/pulse");

        Assert.True(
            allocated <= Budget.ViolenceUpdate,
            $"ViolenceUpdate allocated {allocated} bytes/pulse for 1000 characters");
    }

    [Fact]
    public void ControlFrameBuildStaysWithinItsBudget()
    {
        using PooledBufferWriter frame = new();

        for (int warm = 0; warm < 3; warm++)
        {
            frame.Reset();
            ControlMessageWriter.WritePing(frame, 42);
        }

        long allocated = Measure(
            () =>
            {
                frame.Reset();
                ControlMessageWriter.WritePing(frame, 42);
            },
            iterations: 50);

        _output.WriteLine($"control frame build: {allocated} bytes/frame");

        Assert.True(
            allocated <= Budget.ControlFrame,
            $"control frame build allocated {allocated} bytes/frame");
    }

    [Fact]
    public void MockReportStaysWithinItsBudget()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Mocker", room);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", room);
        actor.Level = Levels.MaxLevel;
        Fight fight = new(world, new NullSink(), new Random(1));

        for (int warm = 0; warm < 3; warm++)
        {
            _ = fight.DamageMock(actor, victim, 50, AttackTable.TypeUndefined, 0);
        }

        long allocated = Measure(
            () => _ = fight.DamageMock(actor, victim, 50, AttackTable.TypeUndefined, 0),
            iterations: 50);

        _output.WriteLine($"mock report: {allocated} bytes/report");

        Assert.True(
            allocated <= Budget.MockReport,
            $"mock report allocated {allocated} bytes/report");
    }

    [Fact]
    public void AggressionUpdateStaysWithinItsBudget()
    {
        MudWorld world = CreateCrowd(1_000);
        Fight fight = new(world, new NullSink(), new Random(1));

        for (int warm = 0; warm < 2; warm++)
        {
            fight.AggressionUpdate();
        }

        long allocated = Measure(() => fight.AggressionUpdate(), iterations: 3);
        _output.WriteLine($"aggression update (1000 characters, one room): {allocated} bytes/pulse");

        Assert.True(
            allocated <= Budget.AggressionUpdate,
            $"AggressionUpdate allocated {allocated} bytes/pulse for 1000 characters");
    }

    [Fact]
    public void ObjectUpdateStaysWithinItsBudget()
    {
        MudWorld world = CreateObjectCrowd(1_000);
        NullSink sink = new();
        Random random = new(1);

        for (int warm = 0; warm < 3; warm++)
        {
            ObjUpdate.Tick(world, sink, random);
        }

        long allocated = Measure(() => ObjUpdate.Tick(world, sink, random), iterations: 10);
        _output.WriteLine($"object update (1000 objects): {allocated} bytes/tick");

        Assert.True(
            allocated <= Budget.ObjectUpdate,
            $"ObjUpdate allocated {allocated} bytes/tick for 1000 objects");
    }

    [Fact]
    public void FixedArrayConstructionStaysWithinItsBudget()
    {
        ObjectData prototype = new()
        {
            Vnum = 4100,
            Name = "object",
            ShortDescription = "an object",
            Description = "",
        };
        RoomData roomData = CommandFixtures.CreateRoomData(3001);

        for (int warm = 0; warm < 3; warm++)
        {
            _ = new GameObject(prototype);
            _ = new Room(roomData);
        }

        long objectBytes = Measure(() => _ = new GameObject(prototype), iterations: 100);
        long roomBytes = Measure(() => _ = new Room(roomData), iterations: 100);
        _output.WriteLine($"object construction: {objectBytes} bytes");
        _output.WriteLine($"room construction: {roomBytes} bytes");

        Assert.True(
            objectBytes <= Budget.ObjectCreation,
            $"GameObject construction allocated {objectBytes} bytes");
        Assert.True(
            roomBytes <= Budget.RoomCreation,
            $"Room construction allocated {roomBytes} bytes");
    }

    [Fact]
    public void PulseStaysWithinItsBudget()
    {
        MudWorld world = CreateCrowd(1_000);
        AddObjects(world, 1_000);
        NullSink sink = new();
        Random random = new(1);
        Fight fight = new(world, sink, random);

        for (int warm = 0; warm < 3; warm++)
        {
            fight.ViolenceUpdate();
            fight.AggressionUpdate();
            ObjUpdate.Tick(world, sink, random);
        }

        long allocated = Measure(
            () =>
            {
                fight.ViolenceUpdate();
                fight.AggressionUpdate();
                ObjUpdate.Tick(world, sink, random);
            },
            iterations: 3);

        _output.WriteLine($"pulse (1000 characters, 1000 objects): {allocated} bytes/pulse");

        Assert.True(
            allocated <= Budget.Pulse,
            $"a pulse allocated {allocated} bytes for 1000 characters and 1000 objects");
    }

    [Fact]
    public void CarryListUnlinkStaysAllocationFree()
    {
        // Warm the unlink path before the measured call, then measure one tail removal.
        (Character warmCarrier, GameObject warmTail) = CreateCarrier(1_000);
        warmCarrier.RemoveCarried(warmTail);

        (Character carrier, GameObject tail) = CreateCarrier(1_000);
        long before = GC.GetAllocatedBytesForCurrentThread();
        carrier.RemoveCarried(tail);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        _output.WriteLine($"carry unlink (1000 items, tail): {allocated} bytes");
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void RoomOccupantWalkStaysAllocationFree()
    {
        (Room room, Character[] occupants) = CreateOccupants(1_000);

        for (int warm = 0; warm < 3; warm++)
        {
            _ = Walk(room);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        int count = Walk(room);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        _output.WriteLine($"room occupant walk (1000 occupants): {allocated} bytes");
        Assert.Equal(0, allocated);
        Assert.Equal(occupants.Length, count);
    }

    [Fact]
    public void SkillLookupStaysAllocationFree()
    {
        Character character = new(1, "Tester") { Level = 50 };
        int exact = SkillTable.Lookup("fireball");
        int prefix = SkillTable.FindSpell("fireb", character);
        Assert.NotEqual(-1, exact);
        Assert.NotEqual(-1, prefix);

        int found = 0;

        for (int warm = 0; warm < 10; warm++)
        {
            found += SkillTable.Lookup("fireball");
            found += SkillTable.FindSpell("fireb", character);
        }

        found = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();

        for (int iteration = 0; iteration < 100; iteration++)
        {
            found += SkillTable.Lookup("fireball");
            found += SkillTable.FindSpell("fireb", character);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        _output.WriteLine($"skill lookup (100 exact and prefix): {allocated} bytes");
        Assert.Equal(0, allocated);
        Assert.Equal(100 * (exact + prefix), found);
    }

    [Fact]
    public void MobProgInvocationStaysWithinItsBudget()
    {
        using MobProgSet programs = MobProgSet.Compile(
            "budget.are",
            [new MobProgData { Vnum = 500, Source = "if ispc $n\nendif" }]);

        ProgContext context = new()
        {
            Character = new Character(1, "guard"),
            Runtime = new NullProgRuntime(),
        };

        for (int warm = 0; warm < 3; warm++)
        {
            Assert.True(programs.Invoke(500, context));
        }

        long allocated = Measure(
            () =>
            {
                _ = programs.Invoke(500, context);
            },
            iterations: 100);

        _output.WriteLine($"MobProg invocation: {allocated} bytes/invocation");

        Assert.True(
            allocated <= Budget.MobProgInvocation,
            $"MobProg invocation allocated {allocated} bytes/invocation");
    }

    [Fact]
    public void TelemetryWithoutListenersStaysWithinItsBudget()
    {
        MudWorld world = new();
        ServerMetrics metrics = new();
        using RotMudTelemetry telemetry = new(metrics);
        SessionRegistry sessions = new();
        ConnectionChannel channel = new();
        using DescriptorData session = new(1, channel, new OutboundBuffer(), "test");
        sessions.Add(session);

        GameLoop loop = new(world, telemetry: telemetry);
        DescriptorRouter router = DescriptorRouter.ForStages(
            sessions,
            world,
            new NullSink(),
            areas: null,
            stages: [],
            telemetry: telemetry);

        for (int warm = 0; warm < 3; warm++)
        {
            loop.Step();
            router.Dispatch(channel, "look");
        }

        long allocated = Measure(
            () =>
            {
                loop.Step();
                router.Dispatch(channel, "look");
            },
            iterations: 50);

        _output.WriteLine($"telemetry without listeners: {allocated} bytes/pulse and command");

        Assert.True(
            allocated <= Budget.Telemetry,
            $"telemetry without listeners allocated {allocated} bytes/pulse and command");
    }

    private static MudWorld CreateCrowd(int count)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        for (int index = 0; index < count; index++)
        {
            CommandFixtures.CreatePlayer(world, "Player" + index, room);
        }

        return world;
    }

    private static MudWorld CreateObjectCrowd(int count)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        AddObjects(world, count);
        return world;
    }

    private static void AddObjects(MudWorld world, int count)
    {
        Room room = world.GetRoom(3001)!;
        ObjectData prototype = new()
        {
            Vnum = 4000,
            Name = "object",
            ShortDescription = "an object",
            Description = "",
        };

        for (int index = 0; index < count; index++)
        {
            GameObject item = new(prototype);
            world.AddGameObject(item);
            room.AddObject(item);
        }
    }

    private static (Character Carrier, GameObject Tail) CreateCarrier(int count)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character carrier = CommandFixtures.CreatePlayer(world, "Carrier", room);
        ObjectData prototype = new()
        {
            Vnum = 4001,
            Name = "object",
            ShortDescription = "an object",
            Description = "",
        };

        GameObject? tail = null;

        for (int index = 0; index < count; index++)
        {
            GameObject item = new(prototype);
            carrier.AddCarried(item);
            tail ??= item;
        }

        return (carrier, tail!);
    }

    private static (Room Room, Character[] Occupants) CreateOccupants(int count)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character[] occupants = new Character[count];

        for (int index = 0; index < count; index++)
        {
            occupants[index] = CommandFixtures.CreatePlayer(world, "Occupant" + index, room);
        }

        return (room, occupants);
    }

    private static int Walk(Room room)
    {
        int count = 0;

        for (Character? occupant = room.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            count++;
        }

        return count;
    }

    private static long Measure(Action action, int iterations)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();

        for (int iteration = 0; iteration < iterations; iteration++)
        {
            action();
        }

        return (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;
    }

    private static int CanonicalizeFrame(CommandInput input, ReadOnlySpan<char> frame, char[] scratch)
    {
        TextFrameLineReader reader = new(frame);
        int lines = 0;

        while (reader.TryReadLine(out ReadOnlySpan<char> line))
        {
            _ = input.Canonicalize(line, scratch, out _);
            lines++;
        }

        return lines;
    }

    private static int Scan()
    {
        AreaSpanLexer lexer = new(LexerSource);
        int tokens = 0;

        // The lexer throws at end of input, so the scan covers the record above, not the whole buffer.
        while (tokens < 10 && lexer.Peek() != AreaSpanLexer.Eof)
        {
            char next = lexer.Peek();

            try
            {
                if (next == '~')
                {
                    lexer.ReadTildeString();
                }
                else if (char.IsAsciiDigit(next))
                {
                    lexer.ReadNumber();
                }
                else
                {
                    lexer.ReadWordSpan();
                }
            }
            catch (AreaFormatException)
            {
                break;
            }

            tokens++;
        }

        return tokens;
    }

    /// <summary>A runtime whose answers need no world, so the measured work is the invocation itself.</summary>
    private sealed class NullProgRuntime : IProgRuntime
    {
        public bool Test(
            in ProgContext context,
            int check,
            int actor,
            string operand,
            int comparison,
            int value) => true;

        public void Command(in ProgContext context, string line)
        {
        }

        public void MobCommand(in ProgContext context, string line)
        {
        }
    }

    private static class Budget
    {
        public const long Dispatch = 0;
        public const long Lexing = 0;
        public const long Prompt = 0;
        public const long Ansi = 0;
        public const long Canonicalize = 0;
        public const long FrameSplit = 0;
        public const long KeywordResolution = 0;
        public const long MockReport = 0;
        public const long ControlFrame = 0;
        public const long ViolenceUpdate = 0;
        public const long AggressionUpdate = 0;
        public const long ObjectUpdate = 0;
        public const long Pulse = 0;
        public const long MobProgInvocation = 0;
        public const long Telemetry = 0;

        // These include the managed object itself. A cloned value array or exit array would
        // add its own header and payload on top, which is what the tight ceilings catch.
        public const long ObjectCreation = 296;
        public const long RoomCreation = 160;
    }
}
