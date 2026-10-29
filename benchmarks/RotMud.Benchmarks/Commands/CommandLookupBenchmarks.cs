using BenchmarkDotNet.Attributes;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Benchmarks.Commands;

/// <summary>
/// Command word resolution over the 306-row table: the first-character bucket
/// index against a straight linear scan, which is what the C engine does.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
public class CommandLookupBenchmarks
{
    private static readonly string[] Words = ["l", "look", "kic", "kill", "say", "zzz"];

    [Benchmark(Baseline = true)]
    public int LinearScan()
    {
        int total = 0;

        foreach (string word in Words)
        {
            ReadOnlySpan<char> typed = word.AsSpan();

            foreach (CommandDef entry in CommandTable.Entries)
            {
                if (entry.Level <= 110
                    && entry.Name.AsSpan().StartsWith(typed, StringComparison.OrdinalIgnoreCase)
                    && CommandTable.AllowsTier(entry, 7, 110))
                {
                    total += entry.Name.Length;
                    break;
                }
            }
        }

        return total;
    }

    [Benchmark]
    public int Bucket()
    {
        int total = 0;

        foreach (string word in Words)
        {
            if (CommandTable.TryResolve(word, 110, 7, 110, out CommandDef entry))
            {
                total += entry.Name.Length;
            }
        }

        return total;
    }
}
