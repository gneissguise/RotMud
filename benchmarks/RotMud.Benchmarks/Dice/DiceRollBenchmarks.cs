using BenchmarkDotNet.Attributes;
using RotMud.Core.Dice;

namespace RotMud.Benchmarks.Dice;

/// <summary>
/// Measures dice notation parsing and rolling. Parse must report 0 B in the
/// <c>Allocated</c> column; roll is the gameplay hot path.
/// </summary>
[ShortRunJob]
[MemoryDiagnoser]
public class DiceRollBenchmarks
{
    private readonly DiceRoll _roll = new(3, 8, 12);
    private readonly DiceRoll _heavyRoll = new(18, 9, 100);
    private Random _random = null!;

    [GlobalSetup]
    public void Setup() => _random = new Random(1234);

    [Benchmark(Baseline = true)]
    public int Parse() => DiceRollParser.Parse("18d9+100").Count;

    [Benchmark]
    public int Roll() => _roll.Roll(_random);

    [Benchmark]
    public int RollHeavy() => _heavyRoll.Roll(_random);
}
