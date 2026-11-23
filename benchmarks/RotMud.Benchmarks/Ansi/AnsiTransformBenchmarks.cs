using System.Buffers;
using BenchmarkDotNet.Attributes;
using RotMud.IO.Ansi;

namespace RotMud.Benchmarks.Ansi;

[MemoryDiagnoser]
public class AnsiTransformBenchmarks
{
    private const string Text =
        "{WYou are {Rburning{W!{x A plain sentence with no tokens at all.";

    private readonly ArrayBufferWriter<byte> _output = new(512);
    private readonly AnsiColorState _state = AnsiColorState.Default;

    [Benchmark]
    public void Write()
    {
        _output.Clear();
        AnsiParser.Write(Text, _output, _state);
    }
}
