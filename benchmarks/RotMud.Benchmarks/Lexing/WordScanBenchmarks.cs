using BenchmarkDotNet.Attributes;
using RotMud.IO.Lexing;

namespace RotMud.Benchmarks.Lexing;

/// <summary>
/// Compares <see cref="AreaSpanLexer.ReadWordSpan"/> against <c>string.Split</c>
/// on a representative keyword payload. The lexer path must report 0 B in the
/// <c>Allocated</c> column; the string path is the allocation baseline.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class WordScanBenchmarks
{
    // Representative keyword/tilde payload from a #MOBILES record.
    private const string SampleLine =
        "guard cityguard guard the city guard~The palace guard stands at attention, watching the gate.~";

    [Benchmark(Baseline = true)]
    public int LexerWordScan()
    {
        var lexer = new AreaSpanLexer(SampleLine);
        int tokens = 0;
        int characters = 0;

        while (lexer.Peek() != AreaSpanLexer.Eof)
        {
            characters += lexer.ReadWordSpan().Length;
            tokens++;
        }

        return (tokens * 31) + characters;
    }

    [Benchmark]
    public int StringSplit()
    {
        string[] words = SampleLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        int characters = 0;
        for (int i = 0; i < words.Length; i++)
        {
            characters += words[i].Length;
        }

        return (words.Length * 31) + characters;
    }
}
