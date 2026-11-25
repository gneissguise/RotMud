using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The immortal roster, which is rows in the <c>wizlist</c> table, and the one-time legacy
/// import of the source's <c>name level</c> file.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class WizListRepositoryTests
{
    [Fact]
    public void SaveThenLoadKeepsTheRosterInOrder()
    {
        using TempDatabase database = new();
        WizList saved = new();

        saved.Add("Zephyr", 108);
        saved.Add("Aurora", 110);

        WizListRepository.Save(saved.Entries, database.Database);

        WizList loaded = new();

        Assert.Equal(2, WizListRepository.Load(loaded, database.Database));
        Assert.Equal(
            new[] { new WizEntry("Aurora", 110), new WizEntry("Zephyr", 108) },
            loaded.Entries);
    }

    [Fact]
    public void AnEmptyRosterEmptiesTheTable()
    {
        using TempDatabase database = new();
        WizList roster = new();

        roster.Add("Zephyr", 108);
        WizListRepository.Save(roster.Entries, database.Database);

        Assert.Equal(1, WizListRepository.Count(database.Database));

        roster.Remove("Zephyr");
        WizListRepository.Save(roster.Entries, database.Database);

        Assert.Equal(0, WizListRepository.Count(database.Database));
    }

    [Fact]
    public void LoadLegacySkipsALineItCannotRead()
    {
        using TempDirectory directory = new();

        File.WriteAllLines(
            Path.Combine(directory.Path, WizListRepository.FileName),
            ["Aurora 110", "garbage", "", "Zephyr 108"]);

        WizList roster = new();

        Assert.Equal(2, WizListRepository.LoadLegacy(roster, directory.Path));
        Assert.Equal(2, roster.Count);
    }

    [Fact]
    public void LoadLegacyReportsNoFileAtAll()
    {
        using TempDirectory directory = new();
        WizList roster = new();

        roster.Add("Zephyr", 108);

        Assert.Equal(0, WizListRepository.LoadLegacy(roster, Path.Combine(directory.Path, "missing")));
        Assert.Equal(0, roster.Count);
    }

    [Fact]
    public void LegacyFileIsImportedOnceAndNeverAgain()
    {
        using TempDatabase database = new();
        using TempDirectory directory = new();
        string path = Path.Combine(directory.Path, WizListRepository.FileName);

        File.WriteAllLines(path, ["Aurora 110", "Zephyr 108"]);

        WizList roster = new();

        Assert.Equal(
            2,
            LegacyImport.Wizards(roster, database.Database, directory.Path, NullLogger.Instance));

        File.WriteAllLines(path, ["Someone 109"]);

        WizList second = new();

        Assert.Equal(
            0,
            LegacyImport.Wizards(second, database.Database, directory.Path, NullLogger.Instance));
        Assert.Equal(0, second.Count);

        WizList reloaded = new();
        WizListRepository.Load(reloaded, database.Database);

        Assert.Equal(
            new[] { new WizEntry("Aurora", 110), new WizEntry("Zephyr", 108) },
            reloaded.Entries);
    }
}
