using BenchmarkDotNet.Attributes;
using RotMud.Core.Flags;

namespace RotMud.Benchmarks.World;

/// <summary>
/// The flag name scans a builder's editor runs, plus the name formatting that used to build a
/// list before joining it.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
public class FlagLookupBenchmarks
{
    private const ExtraFlags EveryExtraFlag = (ExtraFlags)ulong.MaxValue;

    [Benchmark(Baseline = true)]
    public ulong Exact()
    {
        FlagTables.TryLookup(FlagTable.Act, "sentinel", out ulong bit);
        return bit;
    }

    [Benchmark]
    public ulong Prefix()
    {
        FlagTables.TryMatch(FlagTable.Act, "sent", out ulong bit);
        return bit;
    }

    [Benchmark]
    public int FormatNames() => FlagNames.Extra(EveryExtraFlag).Length;
}
