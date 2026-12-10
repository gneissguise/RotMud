using System.Text.Json;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;

namespace RotMud.Tests.Unit;

/// <summary>
/// The document contract: which stored bodies this build will read, and what it does with the
/// ones it will not.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SaveDataMigratorTests
{
    private static CharacterSaveData Document(int version, int level = 42) =>
        CharacterSaveData.FromCharacter(new Character(0, "Ameroth"), DateTimeOffset.UnixEpoch) with
        {
            Version = version,
            Level = level,
        };

    [Fact]
    public void ACurrentDocumentIsReturnedUnchanged()
    {
        CharacterSaveData document = Document(CharacterSaveData.CurrentVersion);

        Assert.True(SaveDataMigrator.TryPrepare(document, out CharacterSaveData prepared, out SaveDataRefusal refusal));

        Assert.Equal(SaveDataRefusal.None, refusal);

        // No step runs, so the caller gets the same instance back rather than a copy.
        Assert.Same(document, prepared);
    }

    [Fact]
    public void ADocumentFromANewerBuildIsRefused()
    {
        CharacterSaveData document = Document(CharacterSaveData.CurrentVersion + 1);

        Assert.False(SaveDataMigrator.TryPrepare(document, out CharacterSaveData prepared, out SaveDataRefusal refusal));

        Assert.Equal(SaveDataRefusal.NewerBuild, refusal);

        // The unmigrated body comes back untouched, so a caller that ignores the answer cannot
        // accidentally apply the half-read document.
        Assert.Same(document, prepared);
    }

    [Fact]
    public void AVeryNewDocumentIsRefusedRatherThanClamped()
    {
        CharacterSaveData document = Document(int.MaxValue);

        Assert.False(SaveDataMigrator.TryPrepare(document, out _, out SaveDataRefusal refusal));
        Assert.Equal(SaveDataRefusal.NewerBuild, refusal);
    }

    [Fact]
    public void AnOlderDocumentIsSteppedForwardAndKeepsItsBody()
    {
        CharacterSaveData document = Document(SaveDataMigrator.OldestVersion, level: 42);

        Assert.True(SaveDataMigrator.TryPrepare(document, out CharacterSaveData prepared, out SaveDataRefusal refusal));

        Assert.Equal(SaveDataRefusal.None, refusal);
        Assert.Equal(CharacterSaveData.CurrentVersion, prepared.Version);
        Assert.Equal(42, prepared.Level);
        Assert.Equal("Ameroth", prepared.Name);
    }

    [Fact]
    public void ANegativeVersionIsRefusedAsUnknown()
    {
        CharacterSaveData document = Document(-1);

        Assert.False(SaveDataMigrator.TryPrepare(document, out _, out SaveDataRefusal refusal));
        Assert.Equal(SaveDataRefusal.UnknownOlder, refusal);
    }

    [Fact]
    public void ADocumentWithoutAVersionFieldIsSteppedFromTheOldestShape()
    {
        // A body written before the version property existed. The source-generated reader
        // leaves an absent member at its default, so a missing key and an explicit zero are the
        // same case and walk the same step.
        const string json = """{"name":"Ameroth","nameNormalized":"ameroth","level":42}""";

        CharacterSaveData? document = JsonSerializer.Deserialize(
            json,
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(document);
        Assert.Equal(SaveDataMigrator.OldestVersion, document.Version);
        Assert.True(SaveDataMigrator.TryPrepare(document, out CharacterSaveData prepared, out SaveDataRefusal refusal));
        Assert.Equal(SaveDataRefusal.None, refusal);
        Assert.Equal(CharacterSaveData.CurrentVersion, prepared.Version);
        Assert.Equal(42, prepared.Level);
        Assert.Equal("Ameroth", prepared.Name);
    }

    [Fact]
    public void TheSourceGeneratedWriterStampsTheCurrentVersion()
    {
        string json = JsonSerializer.Serialize(
            Document(CharacterSaveData.CurrentVersion),
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.Contains($"\"version\":{CharacterSaveData.CurrentVersion}", json, StringComparison.Ordinal);
    }
}
