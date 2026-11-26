using System.Diagnostics;
using RotMud.Server.Configuration;
using RotMud.TestKit;

namespace RotMud.Tests.Performance;

/// <summary>
/// The two k6 gates that read a run's own numbers, so the decisions they make have cases rather than
/// a paragraph in a shell script.
/// </summary>
/// <remarks>
/// <para>
/// <c>tools/k6_gates.py</c> is where <c>tools/k6.sh</c> asks whether a run measured what it claimed
/// to. Two of its answers are decisions rather than echoes: whether a staircase step actually
/// launched the rate it names, and whether a booted world is big enough for a scenario to mean
/// anything. The first was the subject of a fault found while Phase 12 was being verified, and a
/// gate whose verdict nobody can hand a fixture to is a gate nobody has tested.
/// </para>
/// <para>
/// The cases build the summary document rather than committing one: a k6 summary is large, its shape
/// is k6's rather than ours, and the two fields the gate reads are the only part of it the gate may
/// depend on.
/// </para>
/// </remarks>
[Trait("Suite", "Performance")]
[Trait("Speed", "Fast")]
public class K6GateTests
{
    private static readonly string Root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

    private static readonly string Gate = Path.Combine(Root, "tools", "k6_gates.py");

    [Fact]
    public void AStepThatLaunchedItsRateHolds()
    {
        // 3,043 served and 158 dropped of 3,201 offered is 5 %, which is what a step inside the
        // pool's reach looks like while it scales up.
        (int exit, string output) = Stress(
            """{ "metrics": { "iterations": { "values": { "count": 3043 } }, "dropped_iterations": { "values": { "count": 158 } } } }""",
            "160");

        Assert.Equal(0, exit);
        Assert.Contains("offered 3201 sessions and served 3043, dropping 158 (5%)", output, StringComparison.Ordinal);
    }

    [Fact]
    public void AStepTheExecutorCouldNotLaunchIsNotARateThatHeld()
    {
        // 6,222 of 12,795 offered is 51 % dropped: a step sized past MUD_MAX_VUS rather than a
        // server that ran out of room.
        (int exit, string output) = Stress(
            """{ "metrics": { "iterations": { "values": { "count": 6222 } }, "dropped_iterations": { "values": { "count": 6573 } } } }""",
            "640");

        Assert.Equal(1, exit);
        Assert.Contains("dropping 6573 (51%)", output, StringComparison.Ordinal);
        Assert.Contains("measured the virtual-user pool rather than the rate", output, StringComparison.Ordinal);
        Assert.Contains("raise MUD_MAX_VUS", output, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAbsentDroppedCountReadsAsZero()
    {
        // k6 omits a metric nothing incremented, so an absent dropped_iterations has to read as a
        // step that launched everything rather than as a fault.
        (int exit, string output) = Stress(
            """{ "metrics": { "iterations": { "values": { "count": 200 } } } }""",
            "10");

        Assert.Equal(0, exit);
        Assert.Contains("offered 200 sessions and served 200, dropping 0 (0%)", output, StringComparison.Ordinal);
    }

    [Fact]
    public void AWorldUnderTheFloorIsRefused()
    {
        // The floor is what caught a smoke run that booted a mutated build during a mutation run:
        // it reported a clean summary for a world nobody could play.
        (int exit, string output) = World(
            """{ "status": "ok", "areas": 0, "rooms": 0, "characters": 0 }""");

        Assert.Equal(1, exit);
        Assert.Contains("the server booted 0 areas", output, StringComparison.Ordinal);
    }

    [Fact]
    public void AWorldOverTheFloorPassesAndSaysWhatItMeasured()
    {
        (int exit, string output) = World(
            """{ "status": "ok", "areas": 62, "rooms": 4072, "characters": 2803 }""");

        Assert.Equal(0, exit);
        Assert.Contains("world 62 areas, 2803 live characters", output, StringComparison.Ordinal);
    }

    private static (int Exit, string Output) Stress(string summary, string rate)
    {
        using TempDirectory directory = new();

        string path = Path.Combine(directory.Path, "summary.json");
        File.WriteAllText(path, summary);

        return Run("stress", path, rate);
    }

    private static (int Exit, string Output) World(string snapshot) => Run("world", snapshot);

    private static (int Exit, string Output) Run(params string[] arguments)
    {
        ProcessStartInfo start = new("python3")
        {
            WorkingDirectory = Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.ArgumentList.Add(Gate);

        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;

        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();

        return (process.ExitCode, output);
    }
}
