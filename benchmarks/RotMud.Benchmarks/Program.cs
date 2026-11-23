using BenchmarkDotNet.Running;

// Harness entry point. Benchmarks are discovered by reflection, so new classes
// need no registration.
//
// Run: dotnet run -c Release --project benchmarks/RotMud.Benchmarks
// Filter: dotnet run -c Release --project benchmarks/RotMud.Benchmarks -- --filter "*WordScan*"
//
// BenchmarkSwitcher is used instead of BenchmarkRunner so console arguments
// (--filter, --job) are forwarded; it is the documented entry point for
// multi-type assemblies.
if (args.Length == 0)
{
    // Without a filter the switcher prompts for a selection, which blocks
    // automation. Default to running every benchmark instead.
    args = ["--filter", "*"];
}

BenchmarkSwitcher.FromAssembly(System.Reflection.Assembly.GetExecutingAssembly()).Run(args);
