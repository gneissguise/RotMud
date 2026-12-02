using Microsoft.Data.Sqlite;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Net;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// Covers the character store operations the player record verbs need, in particular
/// the removal that <c>delete</c> performs.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class RepositoryRoundTripTests
{
    private static CharacterSaveData Document(string name = "Ameroth", short level = 1) =>
        CharacterSaveData.FromCharacter(new Character(1, name) { Level = level }, DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task DeleteRemovesTheDocumentAndItsCredential()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();

        Assert.True(await repository.CreateAsync(Document(), "argon2-placeholder", TestContext.Current.CancellationToken));

        Assert.True(await repository.DeleteAsync("ameroth", TestContext.Current.CancellationToken));
        Assert.Null(await repository.LoadAsync("ameroth", TestContext.Current.CancellationToken));
        Assert.Null(await repository.LoadPasswordHashAsync("ameroth", TestContext.Current.CancellationToken));
        Assert.Equal(0, await repository.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DeleteReportsFalseForAnUnknownName()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();

        Assert.False(await repository.DeleteAsync("nobody", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReplaceRewritesTheBodyAndKeepsTheCredential()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();
        CharacterRegistrar registrar = new(repository);

        Assert.True(await repository.CreateAsync(Document(level: 40), "argon2-original", TestContext.Current.CancellationToken));

        LoginResult result = await registrar.ReplaceAsync(
            Document(level: 1) with { Tier = Character.RerollTier },
            CancellationToken.None);

        Assert.Equal(LoginOutcome.Success, result.Outcome);

        CharacterSaveData? reloaded = await repository.LoadAsync("ameroth", TestContext.Current.CancellationToken);

        Assert.NotNull(reloaded);
        Assert.Equal(1, reloaded!.Level);
        Assert.Equal(Character.RerollTier, reloaded.Tier);
        Assert.Equal("argon2-original", await repository.LoadPasswordHashAsync("ameroth", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReplaceRefusesANameThatWasNeverStored()
    {
        using TempDatabase database = new();
        CharacterRegistrar registrar = new(database.CreateRepository());

        LoginResult result = await registrar.ReplaceAsync(Document(), CancellationToken.None);

        Assert.Equal(LoginOutcome.Denied, result.Outcome);
    }

    [Fact]
    public async Task AQueuedRemovalWaitsForTheWorker()
    {
        CharacterDeleter deleter = new();

        deleter.Delete("ameroth");

        Assert.Equal(1, deleter.PendingCount);
    }

    [Fact]
    public async Task LoadRecordReturnsTheLevelAndTheSaveTime()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();
        DateTimeOffset savedAt = new(2026, 10, 30, 12, 34, 56, TimeSpan.Zero);

        Assert.True(await repository.CreateAsync(
            CharacterSaveData.FromCharacter(new Character(1, "Ameroth") { Level = 42 }, savedAt),
            "argon2-placeholder", TestContext.Current.CancellationToken));

        PlayerRecord? record = await repository.LoadRecordAsync("ameroth", TestContext.Current.CancellationToken);

        Assert.NotNull(record);
        Assert.Equal(42, record.Value.Level);
        Assert.Equal(savedAt, record.Value.LastSaved);
    }

    [Fact]
    public async Task LoadRecordReportsNullForAnUnknownName()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();

        Assert.Null(await repository.LoadRecordAsync("nobody", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ARefusedDocumentIsLeftExactlyAsItWasStored()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();

        // A body from a build that knows a shape this one does not.
        CharacterSaveData future = Document(level: 42) with { Version = CharacterSaveData.CurrentVersion + 1 };
        Assert.True(await repository.CreateAsync(future, "argon2-placeholder", TestContext.Current.CancellationToken));

        string before = await ReadRawDocumentAsync(database, "ameroth");

        CharacterSaveData? loaded = await repository.LoadAsync("ameroth", TestContext.Current.CancellationToken);

        Assert.NotNull(loaded);
        Assert.False(SaveDataMigrator.TryPrepare(loaded, out _, out SaveDataRefusal refusal));
        Assert.Equal(SaveDataRefusal.NewerBuild, refusal);

        // Loading and refusing are both reads: the row keeps its own version and body, so a
        // player who logs into an older build loses nothing and the newer build still reads it.
        Assert.Equal(before, await ReadRawDocumentAsync(database, "ameroth"));
    }

    private static async Task<string> ReadRawDocumentAsync(TempDatabase database, string nameNormalized)
    {
        await using SqliteConnection connection = database.Database.Open();
        await using SqliteCommand command = connection.CreateCommand();

        command.CommandText = "SELECT data FROM characters WHERE name_normalized = @name LIMIT 1;";
        command.Parameters.AddWithValue("@name", nameNormalized);

        return Assert.IsType<string>(await command.ExecuteScalarAsync());
    }
}
