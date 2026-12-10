using System.Text;
using RotMud.Core.Flags;
using RotMud.IO.Area;
using RotMud.IO.Lexing;
using RotMud.Server.Net;

namespace RotMud.TestKit.Fuzzing;

/// <summary>The parsers the fuzz harness drives with arbitrary bytes.</summary>
public enum FuzzTarget
{
    /// <summary>The whole <c>.are</c> loader.</summary>
    AreaLoader = 0,

    /// <summary>The span lexer's token methods.</summary>
    AreaSpanLexer = 1,

    /// <summary>The flag expression parser.</summary>
    FlagParser = 2,

    /// <summary>The command line canonicaliser.</summary>
    CommandInput = 3,

    /// <summary>The binary control-frame JSON reader.</summary>
    ControlMessage = 4,
}

/// <summary>
/// The fuzz targets, shared by the console harness and the Security corpus test.
/// </summary>
/// <remarks>
/// A malformed input is data, not a crash: the area loader and the lexer are allowed to raise
/// <see cref="AreaFormatException"/>, and the other three report failure through a return value.
/// Anything else escapes, which is what the harness records as a crash.
/// </remarks>
public static class FuzzTargets
{
    /// <summary>Every target, in a fixed order.</summary>
    public static IReadOnlyList<FuzzTarget> All { get; } =
    [
        FuzzTarget.AreaLoader,
        FuzzTarget.AreaSpanLexer,
        FuzzTarget.FlagParser,
        FuzzTarget.CommandInput,
        FuzzTarget.ControlMessage,
    ];

    /// <summary>Runs one target over raw bytes.</summary>
    /// <param name="target">Target to run.</param>
    /// <param name="input">Arbitrary bytes, decoded as UTF-8 where the target takes text.</param>
    public static void Run(FuzzTarget target, ReadOnlySpan<byte> input)
    {
        string text = Encoding.UTF8.GetString(input);

        switch (target)
        {
            case FuzzTarget.AreaLoader:
                try
                {
                    AreaLoader.Load(text, "fuzz.are");
                }
                catch (AreaFormatException)
                {
                }

                break;

            case FuzzTarget.AreaSpanLexer:
                ScanLexer(text);
                break;

            case FuzzTarget.FlagParser:
                _ = FlagParser.TryParse(text, out _);
                break;

            case FuzzTarget.CommandInput:
                CommandInput command = new();
                Span<char> buffer = stackalloc char[CommandInput.MaxInputLength];
                command.Canonicalize(text, buffer, out _);
                break;

            case FuzzTarget.ControlMessage:
                ControlMessageReader.TryRead(input, out _);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown fuzz target.");
        }
    }

    /// <summary>Runs every target over one input.</summary>
    /// <param name="input">Arbitrary bytes.</param>
    public static void RunAll(ReadOnlySpan<byte> input)
    {
        foreach (FuzzTarget target in All)
        {
            Run(target, input);
        }
    }

    /// <summary>Measures the allocation one target adds for one input, after a warm-up run.</summary>
    /// <param name="target">Target to measure.</param>
    /// <param name="input">Input to use twice.</param>
    /// <returns>Allocated bytes on the current thread during the second run.</returns>
    public static long AllocatedBytes(FuzzTarget target, ReadOnlySpan<byte> input)
    {
        Run(target, input);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Run(target, input);

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static void ScanLexer(string text)
    {
        AreaSpanLexer lexer = new(text);

        for (int step = 0; step < 256; step++)
        {
            char next = lexer.Peek();

            if (next == AreaSpanLexer.Eof)
            {
                return;
            }

            try
            {
                switch (next)
                {
                    case '~':
                        lexer.ReadTildeString();
                        break;

                    case >= '0' and <= '9':
                        lexer.ReadNumber();
                        break;

                    default:
                        lexer.ReadWordSpan();
                        break;
                }
            }
            catch (AreaFormatException)
            {
                return;
            }
        }
    }
}
