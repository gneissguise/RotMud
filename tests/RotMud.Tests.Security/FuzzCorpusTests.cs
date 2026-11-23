using RotMud.Server.Configuration;
using RotMud.TestKit.Fuzzing;

namespace RotMud.Tests.Security;

/// <summary>
/// The fuzz corpus is the regression set: every seed, including every input that ever crashed,
/// must pass through every target without an unexpected exception and without an allocation cliff.
/// </summary>
[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class FuzzCorpusTests
{
    private const int MaxInputBytes = 8 * 1024;
    private const long AllocationBound = 2 * 1024 * 1024;

    [Fact]
    public void EverySeedIsAcceptedByEveryTarget()
    {
        string directory = CorpusDirectory();
        string[] seeds = Directory.GetFiles(directory);

        Assert.NotEmpty(seeds);

        foreach (string path in seeds)
        {
            byte[] input = File.ReadAllBytes(path);
            FuzzTargets.RunAll(input);
        }
    }

    [Fact]
    public void MaxSizeInputsStayUnderTheAllocationBound()
    {
        byte[] input = new byte[MaxInputBytes];
        Array.Fill(input, (byte)'A');

        foreach (FuzzTarget target in FuzzTargets.All)
        {
            long allocated = FuzzTargets.AllocatedBytes(target, input);

            Assert.True(
                allocated < AllocationBound,
                $"{target} allocated {allocated} bytes for a {MaxInputBytes}-byte input.");
        }
    }

    private static string CorpusDirectory() => Path.Combine(
        ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory),
        "tests",
        "RotMud.Tests.Security",
        "Fuzz",
        "Corpus");
}
