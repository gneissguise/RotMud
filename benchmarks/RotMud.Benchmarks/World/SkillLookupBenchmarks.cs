using BenchmarkDotNet.Attributes;
using RotMud.Core.Domain;

namespace RotMud.Benchmarks.World;

/// <summary>
/// The skill name scans Phase 16 buckets: an exact lookup, a unique prefix, and the spell
/// lookup a cast uses.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
public class SkillLookupBenchmarks
{
    private Character _character = null!;

    [GlobalSetup]
    public void Setup() => _character = new Character(1, "Benchmarker") { Level = 50 };

    [Benchmark(Baseline = true)]
    public int LookupExact() => SkillTable.Lookup("fireball");

    [Benchmark]
    public int LookupPrefix() => SkillTable.Lookup("fireb");

    [Benchmark]
    public int FindSpellPrefix() => SkillTable.FindSpell("fireb", _character);
}
