using System.Reflection;
using System.Text.RegularExpressions;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.IO.Area;
using RotMud.Server.Net;
using RotMud.TestKit;

namespace RotMud.Tests.Unit;

/// <summary>
/// Guards the licence obligations that live in code and data: the login credits,
/// the <c>credits</c> command, and the <c>diku</c>, <c>merc</c>, <c>rom</c>, and
/// <c>rot</c> help entries. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </summary>
[Collection("LicenceScan")]
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LicensingComplianceTests
{
    private static readonly string[] DikuAuthors =
    [
        "Sebastian Hammer",
        "Michael Seifert",
        "Hans Henrik Staerfeldt",
        "Tom Madsen",
        "Katja Nyboe",
    ];

    [Fact]
    public void LoginBannerNamesTheDikuAuthorsAndTheBaseCode()
    {
        string banner = new LoginOptions().Banner;

        foreach (string author in DikuAuthors)
        {
            Assert.Contains(author, banner, StringComparison.Ordinal);
        }

        // RoT and ROM both require a "based on" notice naming the author and the
        // copyright years on the login sequence. Case is irrelevant, the wording
        // and the years are not.
        Assert.Contains("based on RoT 1.4, copyright 1996-1997 Russ Walsh", banner, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ROM 2.4 beta, copyright 1993-1994 Russ Taylor", banner, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ShippedDikuHelpEntryCarriesTheCredits()
    {
        AreaFile helps = AreaLoader.Load(Path.Combine(CorpusAreaDirectory(), "help.are"));
        HelpData diku = helps.Helps.Single(help => help.Keywords.StartsWith("DIKU", StringComparison.Ordinal));

        Assert.Equal(-1, diku.Level);

        foreach (string author in DikuAuthors)
        {
            Assert.Contains(author, diku.Text, StringComparison.Ordinal);
        }

        Assert.Contains("@freja.diku.dk", diku.Text, StringComparison.Ordinal);
        Assert.Contains("Original game idea, concept, and design", diku.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void LicensingOverlaySuppliesTheMercRomAndRotEntries()
    {
        AreaFile overlay = AreaLoader.Load(LicensingHelpPath());
        List<string> keywords = [.. overlay.Helps.Select(help => help.Keywords)];

        Assert.Contains(keywords, value => value.Contains("MERC", StringComparison.Ordinal));
        Assert.Contains(keywords, value => value.Contains("ROM", StringComparison.Ordinal));
        Assert.Contains(keywords, value => value.Contains("ROT", StringComparison.Ordinal));

        Assert.All(overlay.Helps, help => Assert.Equal(-1, help.Level));
        Assert.Contains(
            overlay.Helps,
            help => help.Text.Contains("Russ Taylor", StringComparison.Ordinal));
        Assert.Contains(
            overlay.Helps,
            help => help.Text.Contains("Russ Walsh", StringComparison.Ordinal));
    }

    [Fact]
    public void CreditsPrintsEveryLayerOfTheAttributionChain()
    {
        MudWorld world = new();

        foreach (HelpData help in AreaLoader.Load(Path.Combine(CorpusAreaDirectory(), "help.are")).Helps)
        {
            world.AddHelp(help);
        }

        foreach (HelpData help in AreaLoader.Load(LicensingHelpPath()).Helps)
        {
            world.AddHelp(help);
        }

        Character character = new(1, "Tester") { Level = 1, Position = Positions.Standing };
        RecordingSink sink = new();
        CommandContext context = new(character, world, sink);

        new Interpreter().Execute(context, "credits");

        foreach (string author in DikuAuthors)
        {
            Assert.Contains(author, sink.Text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void HelpResolvesTheMercRomAndRotEntriesForAPlayer()
    {
        MudWorld world = new();

        foreach (HelpData help in AreaLoader.Load(LicensingHelpPath()).Helps)
        {
            world.AddHelp(help);
        }

        Character character = new(1, "Tester") { Level = 1, Position = Positions.Standing };

        foreach (string topic in new[] { "help merc", "help rom", "help rot" })
        {
            RecordingSink sink = new();
            CommandContext context = new(character, world, sink);

            new Interpreter().Execute(context, topic);

            Assert.DoesNotContain("No help on that word.", sink.Text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheShippedCorpusAnswersTheLicenceTopicsInBootOrder()
    {
        // The boot adds the corpus helps first, then licensing.are, then game-help.are, and the
        // lookup is first match wins. The corpus carries its own merc, rom, and rot entries, so
        // those are what a player reads, and the licensing.are copies are the fallback for a
        // corpus that lacks them. A world built from the overlay alone, which the test above does,
        // cannot fail when someone edits or drops the shipped entry the Merc licence points at.
        MudWorld world = new();

        foreach (AreaFile area in AreaCorpusLoader.LoadDirectory(CorpusAreaDirectory()))
        {
            foreach (HelpData help in area.Helps)
            {
                world.AddHelp(help);
            }
        }

        foreach (HelpData help in AreaLoader.Load(LicensingHelpPath()).Helps)
        {
            world.AddHelp(help);
        }

        Character character = new(1, "Tester") { Level = 1, Position = Positions.Standing };

        static string Show(MudWorld world, Character character, string topic)
        {
            RecordingSink sink = new();
            CommandContext context = new(character, world, sink);
            new Interpreter().Execute(context, "help " + topic);
            return sink.Text;
        }

        foreach (string topic in new[] { "merc", "rom", "rot" })
        {
            Assert.DoesNotContain("No help on that word.", Show(world, character, topic), StringComparison.Ordinal);
        }

        // license.txt: "'Help merc' must report our help text, as shipped."
        Assert.Contains(
            "This mud is based on Merc 2.1, created by Furey, Hatchet, and Kahn",
            Show(world, character, "merc"),
            StringComparison.Ordinal);

        Assert.Contains("ROM started in early February 1993", Show(world, character, "rom"), StringComparison.Ordinal);

        string rot = Show(world, character, "rot");
        Assert.Contains("RoT is a ROM2.4 derived mud", rot, StringComparison.Ordinal);
        Assert.Contains("copyright 1996-1997 by Russ Walsh", rot, StringComparison.Ordinal);
    }

    [Fact]
    public void ShippedCommandTextDoesNotNameTheUpstreamGame()
    {
        // The arrival lines used to say "has entered RoD." and shipped it to every player and to
        // wiznet. ROM attribution belongs on the login banner and in the help corpus, not in
        // player-facing command text, so the command constants must stay clear of the old names.
        Regex forbidden = new(@"\bRoD\b|\bROM\b|Rivers of Mud", RegexOptions.CultureInvariant);
        List<string> offenders = [];
        Assembly assembly = typeof(Announce).Assembly;

        foreach (Type type in assembly.GetTypes())
        {
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.IsLiteral
                    || field.FieldType != typeof(string)
                    || field.GetRawConstantValue() is not string text)
                {
                    continue;
                }

                if (forbidden.IsMatch(text))
                {
                    offenders.Add(type.Name + "." + field.Name + ": " + text);
                }
            }
        }

        Assert.Empty(offenders);
    }

    private static string CorpusAreaDirectory() => CorpusPaths.AreaDirectory;

    private static string LicensingHelpPath() => CorpusPaths.LicensingHelp;
}
