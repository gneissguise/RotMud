using System.Globalization;
using RotMud.Server.Configuration;
using RotMud.Server.Headless;

namespace RotMud.Tests.Integration;

/// <summary>
/// The headless host is the AOT proof for the engine layers, so its transcript is a regression
/// golden. It loads the shipped corpus, runs the fixed command script, and round-trips a save
/// document through the source-generated JSON context.
/// </summary>
[Trait("Suite", "Integration")]
[Trait("Speed", "Slow")]
public sealed class HeadlessTranscriptTests
{
    [Fact]
    public void TheHeadlessTranscriptMatchesTheGolden()
    {
        string root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);
        using StringWriter writer = new(CultureInfo.InvariantCulture);

        int exitCode = HeadlessRunner.Run(root, writer);

        Assert.Equal(0, exitCode);

        string golden = Path.Combine(root, "tests", "RotMud.Tests.Integration", "Headless", "headless-transcript.txt");
        string expected = File.ReadAllText(golden);

        Assert.Equal(Normalize(expected), Normalize(writer.ToString()));
    }

    private static string Normalize(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\n\r", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
}
