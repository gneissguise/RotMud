using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class HelpCommandTests
{
    private static MudWorld CreateWorld(params HelpData[] helps)
    {
        MudWorld world = new();

        foreach (HelpData help in helps)
        {
            world.AddHelp(help);
        }

        return world;
    }

    private static string Run(MudWorld world, string line, int level = 1)
    {
        Character character = new(1, "Tester") { Level = level, Position = Positions.Standing };
        RecordingSink sink = new();
        CommandContext context = new(character, world, sink);

        new Interpreter().Execute(context, line);
        return sink.Text;
    }

    [Fact]
    public void HelpWithNoTopicFallsBackToSummary()
    {
        MudWorld world = CreateWorld(new HelpData { Level = -1, Keywords = "SUMMARY", Text = "The summary." });

        Assert.Contains("The summary.", Run(world, "help"), StringComparison.Ordinal);
    }

    [Fact]
    public void HelpMatchesByKeywordPrefix()
    {
        MudWorld world = CreateWorld(new HelpData { Level = -1, Keywords = "PICKPOCKET STEAL", Text = "Thief skills." });

        Assert.Contains("Thief skills.", Run(world, "help pick"), StringComparison.Ordinal);
    }

    [Fact]
    public void HelpPrintsTheKeywordHeaderForNonNegativeLevels()
    {
        MudWorld world = CreateWorld(new HelpData { Level = 0, Keywords = "SCORE", Text = "Your score." });

        string text = Run(world, "help score");

        Assert.StartsWith("SCORE\n", text, StringComparison.Ordinal);
        Assert.Contains("Your score.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void HelpSuppressesTheHeaderForCreditEntries()
    {
        MudWorld world = CreateWorld(new HelpData { Level = -1, Keywords = "DIKU", Text = "Credits text." });

        Assert.DoesNotContain("DIKU", Run(world, "help diku"), StringComparison.Ordinal);
    }

    [Fact]
    public void HelpStripsTheLeadingPeriodUsedToKeepBlankLines()
    {
        MudWorld world = CreateWorld(new HelpData { Level = -1, Keywords = "ROT", Text = ".  Indented body." });

        Assert.StartsWith("  Indented body.", Run(world, "help rot"), StringComparison.Ordinal);
    }

    [Fact]
    public void HelpHidesEntriesAboveTheReaderTrust()
    {
        MudWorld world = CreateWorld(new HelpData { Level = 102, Keywords = "OLC", Text = "Builder detail." });

        Assert.Equal("No help on that word.\n", Run(world, "help olc"));
        Assert.Contains("Builder detail.", Run(world, "help olc", level: 102), StringComparison.Ordinal);
    }

    [Fact]
    public void HelpReportsAnUnknownWord()
    {
        MudWorld world = CreateWorld(new HelpData { Level = -1, Keywords = "ROT", Text = "RoT." });

        Assert.Equal("No help on that word.\n", Run(world, "help womble"));
    }

    [Fact]
    public void CreditsDefersToTheDikuEntry()
    {
        MudWorld world = CreateWorld(new HelpData { Level = -1, Keywords = "DIKU", Text = "DikuMud credits." });

        Assert.Contains("DikuMud credits.", Run(world, "credits"), StringComparison.Ordinal);
    }

    [Fact]
    public void QuestionMarkIsAnAliasForHelp()
    {
        MudWorld world = CreateWorld(new HelpData { Level = -1, Keywords = "SUMMARY", Text = "The summary." });

        Assert.Contains("The summary.", Run(world, "?"), StringComparison.Ordinal);
    }
}
