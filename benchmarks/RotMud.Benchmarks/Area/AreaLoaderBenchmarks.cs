using BenchmarkDotNet.Attributes;
using RotMud.IO.Area;

namespace RotMud.Benchmarks.Loading;

[MemoryDiagnoser]
public class AreaLoaderBenchmarks
{
    private string _text = "";

    [GlobalSetup]
    public void Setup()
    {
        string root = AppContext.BaseDirectory;

        while (!Directory.Exists(Path.Combine(root, "rot14-src")))
        {
            root = Directory.GetParent(root)?.FullName
                ?? throw new InvalidOperationException("Could not find the repository root.");
        }

        _text = File.ReadAllText(Path.Combine(root, "rot14-src", "area", "limbo.are"));
    }

    [Benchmark]
    public AreaFile LoadLimbo() => AreaLoader.Load(_text, "limbo.are");
}
