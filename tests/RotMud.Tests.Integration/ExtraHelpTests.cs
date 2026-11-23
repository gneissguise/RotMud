using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.IO.Area;
using RotMud.Server.Boot;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The extra help file fills the gaps the corpus leaves: the story page, the surrender page, and
/// the three clan pages from a file that is not listed in <c>area.lst</c>.
/// </summary>
/// <remarks>
/// Two upstream files cannot be loaded as they sit. <c>ROT1_4Src/doc/surrender.hlp</c> carries one
/// record but no section terminator, so <c>LoadHelps</c> would read past the end looking for a
/// <c>$</c> keyword. <c>ROT1_4Src/area/helpclan.are</c>'s third record is missing the tilde after
/// its keyword line, so the body would be swallowed into the keyword and the next number read
/// would land on <c>#$</c>. Neither file may be edited, so the port keeps one copy of the five
/// records in <c>content/game-help.are</c>, with the missing terminator restored, and loads it
/// after the corpus and the licence file.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class ExtraHelpTests
{
    [Fact]
    public void TheShippedFileCarriesTheFiveTopics()
    {
        AreaFile file = AreaLoader.Load(RepositoryFile("content/game-help.are"));

        Assert.Equal(5, file.Helps.Count);
        Assert.Equal(
            ["STORY LORE HISTORY", "SURRENDER", "Predators Preds Pred Predator", "Darkness Dark ness", "Justice Just ice"],
            file.Helps.Select(help => help.Keywords));
        Assert.Equal([0, 0, -1, -1, -1], file.Helps.Select(help => help.Level));
    }

    [Fact]
    public void TheJusticeRecordKeepsItsKeywordAndItsBody()
    {
        AreaFile file = AreaLoader.Load(RepositoryFile("content/game-help.are"));
        HelpData justice = file.Helps[4];

        // Without the restored tilde the keyword would carry the body and the '#' of the next
        // section would be read as a level number.
        Assert.DoesNotContain('\n', justice.Keywords);
        Assert.StartsWith(".", justice.Text, StringComparison.Ordinal);
        Assert.Contains("protectors of the law", justice.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("0 $", justice.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void BootAppendsTheExtraEntriesSoTheyAnswer()
    {
        using TempDirectory root = new();
        using TempDatabase database = new();
        string corpus = Path.Combine(root.Path, "corpus");
        Directory.CreateDirectory(corpus);
        SeedCorpus(corpus);

        WorldBootResult result = WorldBoot.Run(
            Options(corpus, RepositoryFile("content/game-help.are")),
            new AreaStore(database.Database),
            database.Database,
            NullLoggerFactory.Instance);

        Assert.Equal(5, result.World.Helps.Count);
        Assert.Contains("port of RoT 1.4", Ask(result.World, "help story"), StringComparison.Ordinal);
        Assert.Contains("cease fighting", Ask(result.World, "help surrender"), StringComparison.Ordinal);
        Assert.Contains("protectors of the law", Ask(result.World, "help justice"), StringComparison.Ordinal);
        Assert.Contains("clan of hunters", Ask(result.World, "help predators"), StringComparison.Ordinal);
        Assert.Contains("followers of the hidden", Ask(result.World, "help darkness"), StringComparison.Ordinal);
    }

    [Fact]
    public void ACorpusTopicBeatsAnExtraTopic()
    {
        using TempDirectory root = new();
        using TempDatabase database = new();
        string corpus = Path.Combine(root.Path, "corpus");
        Directory.CreateDirectory(corpus);
        SeedCorpus(corpus, "STORY", "The corpus story.");

        string extra = Path.Combine(root.Path, "extra.are");
        File.WriteAllText(extra, "#HELPS\n0 STORY~\nThe extra story.\n~\n0 $~\n#$\n");

        WorldBootResult result = WorldBoot.Run(
            Options(corpus, extra),
            new AreaStore(database.Database),
            database.Database,
            NullLoggerFactory.Instance);

        string text = Ask(result.World, "help story");

        Assert.Contains("The corpus story.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("The extra story.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AMissingExtraFileStillBoots()
    {
        using TempDirectory root = new();
        using TempDatabase database = new();
        string corpus = Path.Combine(root.Path, "corpus");
        Directory.CreateDirectory(corpus);
        SeedCorpus(corpus);

        WorldBootResult result = WorldBoot.Run(
            Options(corpus, Path.Combine(root.Path, "absent.are")),
            new AreaStore(database.Database),
            database.Database,
            NullLoggerFactory.Instance);

        Assert.Empty(result.World.Helps);
    }

    private static string Ask(MudWorld world, string line)
    {
        Character character = new(1, "Tester") { Level = 1, Position = Positions.Standing };
        RecordingSink sink = new();
        CommandContext context = new(character, world, sink);

        new Interpreter().Execute(context, line);

        return sink.Text;
    }

    private static WorldBootOptions Options(string corpus, string? extra) => new()
    {
        AreasDirectory = corpus,
        AreasListPath = Path.Combine(corpus, "area.lst"),
        LicensingHelpPath = Path.Combine(corpus, "licensing.are"),
        ExtraHelpPath = extra,
        BoardsDirectory = Path.Combine(corpus, "boards"),
    };

    /// <summary>Writes a one-area corpus, with an optional help record, that loads on its own.</summary>
    /// <param name="directory">Directory to seed.</param>
    /// <param name="keyword">Help keyword to include, or null for none.</param>
    /// <param name="text">Help body to include.</param>
    private static void SeedCorpus(string directory, string? keyword = null, string text = "")
    {
        string body = keyword is null
            ? "#HELPS\n0 $~\n#$\n"
            : $"#HELPS\n0 {keyword}~\n{text}\n~\n0 $~\n#$\n";

        File.WriteAllText(Path.Combine(directory, "helps.are"), body);
        File.WriteAllText(Path.Combine(directory, "area.lst"), "helps.are\n$\n");
    }

    private static string RepositoryFile(string relative)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, relative);

            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not find {relative} above the test binary.");
    }
}
