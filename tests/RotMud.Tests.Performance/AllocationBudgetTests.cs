using System.Buffers;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.IO.Ansi;
using RotMud.IO.Lexing;
using RotMud.Server.Net;
using RotMud.TestKit;
using Xunit.Abstractions;

namespace RotMud.Tests.Performance;

/// <summary>
/// Allocation budgets for the hot paths k6 cannot see: dispatch, lexing, prompt writing, and the
/// ANSI transform. Every budget is zero, because the steady state of each path is allocation-free.
/// </summary>
[Trait("Suite", "Performance")]
[Trait("Speed", "Fast")]
public class AllocationBudgetTests
{
    private const string LexerSource =
        "#3000\nA room~\nA description of the room.~\n0 0 0\nD0\ndoor~\ndoor~\n1 0 3001\nS\n";

    private const string AnsiSource =
        "{WYou are {Rburning{W!{x A plain sentence with no tokens at all.";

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

    private static long Measure(Action action, int iterations)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();

        for (int iteration = 0; iteration < iterations; iteration++)
        {
            action();
        }

        return (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;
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

    private static class Budget
    {
        public const long Dispatch = 0;
        public const long Lexing = 0;
        public const long Prompt = 0;
        public const long Ansi = 0;
    }

    private sealed class NullSink : ICommandSink
    {
        public void Send(Character target, ReadOnlySpan<char> text)
        {
        }

        public void SendLine(Character target, ReadOnlySpan<char> text)
        {
        }

        public void CloseSession(Character target)
        {
        }

        public void SaveCharacter(Character target)
        {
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

        public void Page(Character target, ReadOnlySpan<char> text)
        {
        }

        public bool BeginPasswordChange(Character target) => false;
    }
}
