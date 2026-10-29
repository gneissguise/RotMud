using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;

namespace RotMud.Tests;

/// <summary>
/// Covers the character store operations the player record verbs need, in particular
/// the removal that <c>delete</c> performs.
/// </summary>
public class CharacterRepositoryTests
{
    private static CharacterSaveData Document(string name = "Ameroth", short level = 1) =>
        CharacterSaveData.FromCharacter(new Character(1, name) { Level = level }, DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task DeleteRemovesTheDocumentAndItsCredential()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();

        Assert.True(await repository.CreateAsync(Document(), "argon2-placeholder"));

        Assert.True(await repository.DeleteAsync("ameroth"));
        Assert.Null(await repository.LoadAsync("ameroth"));
        Assert.Null(await repository.LoadPasswordHashAsync("ameroth"));
        Assert.Equal(0, await repository.CountAsync());
    }

    [Fact]
    public async Task DeleteReportsFalseForAnUnknownName()
    {
        using TempDatabase database = new();
        CharacterRepository repository = database.CreateRepository();

        Assert.False(await repository.DeleteAsync("nobody"));
    }

    [Fact]
    public async Task AQueuedRemovalWaitsForTheWorker()
    {
        CharacterDeleter deleter = new();

        deleter.Delete("ameroth");

        Assert.Equal(1, deleter.PendingCount);
    }
}
