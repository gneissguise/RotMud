using RotMud.Core.Domain;
using RotMud.Server.Persistence;

namespace RotMud.Tests;

/// <summary>
/// The immortal roster file behind <c>wizlist</c>, in the source's own
/// <c>name level</c> format.
/// </summary>
public class WizListRepositoryTests
{
    [Fact]
    public void SaveThenLoadKeepsTheRosterInOrder()
    {
        using TempDirectory directory = new();
        WizList saved = new();

        saved.Add("Zephyr", 108);
        saved.Add("Aurora", 110);

        WizListRepository.Save(saved.Entries, directory.Path);

        WizList loaded = new();

        Assert.Equal(2, WizListRepository.Load(loaded, directory.Path));
        Assert.Equal(
            new[] { new WizEntry("Aurora", 110), new WizEntry("Zephyr", 108) },
            loaded.Entries);
    }

    [Fact]
    public void AnEmptyRosterLeavesNoFileBehind()
    {
        using TempDirectory directory = new();
        WizList roster = new();

        roster.Add("Zephyr", 108);
        WizListRepository.Save(roster.Entries, directory.Path);

        Assert.True(File.Exists(Path.Combine(directory.Path, WizListRepository.FileName)));

        roster.Remove("Zephyr");
        WizListRepository.Save(roster.Entries, directory.Path);

        Assert.False(File.Exists(Path.Combine(directory.Path, WizListRepository.FileName)));
    }

    [Fact]
    public void LoadSkipsALineItCannotRead()
    {
        using TempDirectory directory = new();

        Directory.CreateDirectory(directory.Path);
        File.WriteAllLines(
            Path.Combine(directory.Path, WizListRepository.FileName),
            ["Aurora 110", "garbage", "", "Zephyr 108"]);

        WizList roster = new();

        Assert.Equal(2, WizListRepository.Load(roster, directory.Path));
        Assert.Equal(2, roster.Count);
    }

    [Fact]
    public void LoadReportsNoFileAtAll()
    {
        using TempDirectory directory = new();
        WizList roster = new();

        roster.Add("Zephyr", 108);

        Assert.Equal(0, WizListRepository.Load(roster, Path.Combine(directory.Path, "missing")));
        Assert.Equal(0, roster.Count);
    }
}
