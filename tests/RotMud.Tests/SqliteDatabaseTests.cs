using Microsoft.Data.Sqlite;
using RotMud.Core.Domain;
using RotMud.Core.Money;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Tests;

public class SqliteDatabaseTests
{
    [Fact]
    public void Initialize_CreatesTheFileAndSchema()
    {
        using TempDatabase temp = new();

        Assert.True(File.Exists(temp.Path));

        using SqliteConnection connection = temp.Database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'characters';";

        Assert.Equal(1L, command.ExecuteScalar());
    }

    [Fact]
    public void Initialize_SwitchesTheFileToWal()
    {
        using TempDatabase temp = new();
        using SqliteConnection connection = temp.Database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode;";

        Assert.Equal("wal", (string?)command.ExecuteScalar(), ignoreCase: true);
    }

    [Fact]
    public void Initialize_RecordsTheNewestShippedVersion()
    {
        using TempDatabase temp = new();
        using SqliteConnection connection = temp.Database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";

        // The stamp is a mirror of the ledger, so the newest script is what it has to agree with.
        Assert.Equal((long)MigrationCatalog.Shipped.NewestVersion, command.ExecuteScalar());
    }

    [Fact]
    public void Initialize_RecordsTheLedger()
    {
        using TempDatabase temp = new();
        using SqliteConnection connection = temp.Database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM schema_migrations;";

        Assert.Equal((long)MigrationCatalog.Shipped.Scripts.Count, command.ExecuteScalar());
    }

    [Fact]
    public void Initialize_IsIdempotent()
    {
        using TempDatabase temp = new();

        temp.Database.Initialize();

        using SqliteConnection connection = temp.Database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = 'ux_characters_name';";

        Assert.Equal(1L, command.ExecuteScalar());
    }

    [Fact]
    public void Open_AppliesTheConnectionPragmas()
    {
        using TempDatabase temp = new();
        using SqliteConnection connection = temp.Database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA busy_timeout;";

        Assert.Equal(5000L, command.ExecuteScalar());
    }

    [Fact]
    public async Task Repository_RoundTripsADocument()
    {
        using TempDatabase temp = new();
        CharacterRepository repository = temp.CreateRepository();
        CharacterSaveData save = CharacterSaveData.FromCharacter(
            new Character(1, "Ameroth") { Level = 12 },
            DateTimeOffset.UnixEpoch);

        Assert.True(await repository.CreateAsync(save, "$argon2id$placeholder"));

        CharacterSaveData? loaded = await repository.LoadAsync("ameroth");

        Assert.NotNull(loaded);
        Assert.Equal("Ameroth", loaded.Name);
        Assert.Equal(12, loaded.Level);
    }

    [Fact]
    public async Task Load_ReturnsNullForAnUnknownName()
    {
        using TempDatabase temp = new();

        Assert.Null(await temp.CreateRepository().LoadAsync("nobody"));
    }

    [Fact]
    public async Task Create_RefusesADuplicateName()
    {
        using TempDatabase temp = new();
        CharacterRepository repository = temp.CreateRepository();
        CharacterSaveData save = CharacterSaveData.FromCharacter(new Character(1, "Ameroth"), DateTimeOffset.UnixEpoch);

        Assert.True(await repository.CreateAsync(save, "hash-one"));
        Assert.False(await repository.CreateAsync(save, "hash-two"));

        // The original credential survives the losing race.
        Assert.Equal("hash-one", await repository.LoadPasswordHashAsync("ameroth"));
    }

    [Fact]
    public async Task Save_UpdatesTheStoredDocumentAndKeepsTheCredential()
    {
        using TempDatabase temp = new();
        CharacterRepository repository = temp.CreateRepository();
        Character character = new(1, "Ameroth") { Level = 1 };
        CharacterSaveData initial = CharacterSaveData.FromCharacter(character, DateTimeOffset.UnixEpoch);

        Assert.True(await repository.CreateAsync(initial, "hash-one"));

        character.Level = 40;
        character.Currency = new Currency(1, 2, 3);
        CharacterSaveData updated = CharacterSaveData.FromCharacter(character, DateTimeOffset.UnixEpoch.AddHours(1));

        Assert.True(await repository.SaveAsync(updated));

        CharacterSaveData? loaded = await repository.LoadAsync("ameroth");

        Assert.NotNull(loaded);
        Assert.Equal(40, loaded.Level);
        Assert.Equal(3L, loaded.Silver);
        Assert.Equal("hash-one", await repository.LoadPasswordHashAsync("ameroth"));
    }

    [Fact]
    public async Task Save_ReportsFalseWhenTheCharacterWasNeverRegistered()
    {
        using TempDatabase temp = new();
        CharacterSaveData save = CharacterSaveData.FromCharacter(new Character(1, "Ghost"), DateTimeOffset.UnixEpoch);

        Assert.False(await temp.CreateRepository().SaveAsync(save));
    }

    [Fact]
    public async Task CountAsync_ReflectsStoredRows()
    {
        using TempDatabase temp = new();
        CharacterRepository repository = temp.CreateRepository();

        Assert.Equal(0, await repository.CountAsync());

        await repository.CreateAsync(
            CharacterSaveData.FromCharacter(new Character(1, "Ameroth"), DateTimeOffset.UnixEpoch),
            "hash");

        Assert.Equal(1, await repository.CountAsync());
    }

    [Fact]
    public async Task NamesAreCaseInsensitiveThroughTheNormalisedKey()
    {
        using TempDatabase temp = new();
        CharacterRepository repository = temp.CreateRepository();
        CharacterSaveData save = CharacterSaveData.FromCharacter(new Character(1, "Ameroth"), DateTimeOffset.UnixEpoch);

        await repository.CreateAsync(save, "hash");

        Assert.NotNull(await repository.LoadAsync(CharacterSaveData.NormalizeName("AMEROTH")));
    }
}
