using BenchmarkDotNet.Attributes;
using RotMud.Server.Net;

namespace RotMud.Benchmarks.Net;

[MemoryDiagnoser]
public class PromptWriterBenchmarks
{
    private DescriptorData _session = null!;
    private PromptWriter _writer = null!;

    [GlobalSetup]
    public void Setup()
    {
        _session = new DescriptorData(1, new ConnectionChannel(), new OutboundBuffer(), "bench");
        _writer = new PromptWriter();
    }

    [GlobalCleanup]
    public void Cleanup() => _session.Dispose();

    [Benchmark]
    public void WriteText()
    {
        _writer.WriteText(_session, "{WPrompt {Rtext{x with a sentence long enough to matter.\n\r");
        _session.Staging.Reset();
    }
}
