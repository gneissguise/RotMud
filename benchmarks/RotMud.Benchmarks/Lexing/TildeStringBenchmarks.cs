using BenchmarkDotNet.Attributes;
using RotMud.IO.Lexing;

namespace RotMud.Benchmarks.Lexing;

/// <summary>
/// Measures <see cref="AreaSpanLexer.ReadTildeString"/> on a multi-line
/// description, the case that needs ROT's newline rewrite (LF becomes LF CR and
/// bare CR is dropped). Expect one string allocation per operation.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class TildeStringBenchmarks
{
    private const string Sample =
        "The palace guard stands at attention,\r\n" +
        "watching the gate.\r\n" +
        "He glances at you briefly.~";

    [Benchmark(Baseline = true)]
    public int ReadTildeString()
    {
        var lexer = new AreaSpanLexer(Sample);
        return lexer.ReadTildeString().Length;
    }
}
