using RotMud.Server.Configuration;
using RotMud.TestKit.Fuzzing;

namespace RotMud.Fuzz;

/// <summary>
/// A deterministic mutation smoke for machines without AFL. It replays the committed corpus,
/// mutates it, feeds random bytes to every target, and checks the allocation bound.
/// </summary>
internal static class SeededFuzzer
{
    private const int MaxInputBytes = 8 * 1024;
    private const long AllocationBound = 2 * 1024 * 1024;

    private static int _crashCounter;

    public static int Run(int iterations, int seed)
    {
        string root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);
        string corpus = Path.Combine(root, "tests", "RotMud.Tests.Security", "Fuzz", "Corpus");
        Random random = new(seed);
        byte[] buffer = new byte[MaxInputBytes];
        int crashes = 0;

        foreach (string path in CorpusFiles(corpus))
        {
            crashes += RunOne(File.ReadAllBytes(path), Path.GetFileName(path), root);
        }

        for (int iteration = 0; iteration < iterations; iteration++)
        {
            int length = random.Next(0, MaxInputBytes + 1);
            random.NextBytes(buffer.AsSpan(0, length));

            crashes += RunOne(buffer.AsSpan(0, length), $"random-{iteration}", root);

            if (iteration % 4 == 0 && CorpusFiles(corpus).ToArray() is { Length: > 0 } seeds)
            {
                byte[] mutated = Mutate(File.ReadAllBytes(seeds[random.Next(seeds.Length)]), random);
                crashes += RunOne(mutated, $"mutation-{iteration}", root);
            }
        }

        crashes += CheckAllocationBound(buffer);

        Console.WriteLine($"seeded fuzz: {iterations} random inputs, {crashes} crash(es)");
        return crashes == 0 ? 0 : 1;
    }

    private static int RunOne(ReadOnlySpan<byte> input, string label, string root)
    {
        try
        {
            FuzzTargets.RunAll(input);
            return 0;
        }
        catch (Exception exception)
        {
            string path = SaveCrash(input, root);

            Console.Error.WriteLine(
                $"crash {label}: {exception.GetType().Name}: {exception.Message} (saved {path})");

            return 1;
        }
    }

    private static int CheckAllocationBound(byte[] buffer)
    {
        Array.Fill(buffer, (byte)'A');
        int failures = 0;

        foreach (FuzzTarget target in FuzzTargets.All)
        {
            long allocated = FuzzTargets.AllocatedBytes(target, buffer);

            Console.WriteLine($"{target,-16} {allocated,10} bytes for {MaxInputBytes} input bytes");

            if (allocated > AllocationBound)
            {
                Console.Error.WriteLine(
                    $"allocation bound: {target} allocated {allocated} bytes, over {AllocationBound}");
                failures++;
            }
        }

        return failures;
    }

    private static byte[] Mutate(byte[] seed, Random random)
    {
        byte[] copy = (byte[])seed.Clone();

        if (copy.Length == 0)
        {
            return copy;
        }

        switch (random.Next(3))
        {
            case 0:
                copy[random.Next(copy.Length)] ^= (byte)(1 << random.Next(8));
                break;

            case 1:
                int cut = random.Next(copy.Length);
                Array.Resize(ref copy, cut);
                break;

            default:
                int insert = random.Next(copy.Length + 1);
                Array.Resize(ref copy, Math.Min(copy.Length + 1, MaxInputBytes));
                copy[Math.Min(insert, copy.Length - 1)] = (byte)random.Next(256);
                break;
        }

        return copy;
    }

    private static string SaveCrash(ReadOnlySpan<byte> input, string root)
    {
        string directory = Path.Combine(root, "artifacts", "fuzz", "crashes");
        Directory.CreateDirectory(directory);

        string path = Path.Combine(directory, $"crash-{++_crashCounter:D4}.bin");
        File.WriteAllBytes(path, input.ToArray());
        return path;
    }

    private static IEnumerable<string> CorpusFiles(string directory) =>
        Directory.Exists(directory)
            ? Directory.GetFiles(directory).OrderBy(path => path, StringComparer.Ordinal)
            : [];
}
