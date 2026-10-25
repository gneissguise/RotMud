using System.Buffers;
using BenchmarkDotNet.Attributes;

namespace RotMud.Benchmarks.Lexing;

/// <summary>
/// Smoke benchmark that proves the harness runs and previews the zero-allocation
/// word scanner planned for <c>AreaSpanLexer</c> (milestone 1.1). The span path
/// must report 0 B allocated on the <c>Allocated</c> column; the string path is
/// the allocation baseline.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class WordScanBenchmarks
{
    // Representative keyword/tilde payload from a #MOBILES record.
    private const string SampleLine =
        "guard cityguard guard the city guard~The palace guard stands at attention, watching the gate.~";

    private static readonly SearchValues<char> Whitespace = SearchValues.Create(" \t\r\n");

    [Benchmark(Baseline = true)]
    public int SpanWordScan()
    {
        ReadOnlySpan<char> remaining = SampleLine;
        int tokens = 0;
        int characters = 0;

        while (!remaining.IsEmpty)
        {
            int end = remaining.IndexOfAny(Whitespace);
            if (end < 0)
            {
                end = remaining.Length;
            }

            ReadOnlySpan<char> word = remaining[..end];
            if (!word.IsEmpty)
            {
                tokens++;
                characters += word.Length;
            }

            int skip = end;
            while (skip < remaining.Length && Whitespace.Contains(remaining[skip]))
            {
                skip++;
            }

            remaining = remaining[skip..];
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
