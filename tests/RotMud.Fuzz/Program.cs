using System.Globalization;
using RotMud.TestKit.Fuzzing;
using SharpFuzz;

namespace RotMud.Fuzz;

/// <summary>
/// The SharpFuzz entry point. With no arguments it runs the libFuzzer loop, which falls back to
/// single-input mode when the first argument is a file. <c>--seeded</c> runs the deterministic
/// mutation smoke that needs no AFL installation.
/// </summary>
public static class Program
{
    /// <inheritdoc/>
    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--seeded")
        {
            int iterations = args.Length > 1
                ? int.Parse(args[1], CultureInfo.InvariantCulture)
                : 2000;
            int seed = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 1;

            return SeededFuzzer.Run(iterations, seed);
        }

        Fuzzer.LibFuzzer.Run(span => FuzzTargets.RunAll(span));
        return 0;
    }
}
