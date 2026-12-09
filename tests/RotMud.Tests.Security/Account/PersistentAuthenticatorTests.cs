using Microsoft.Data.Sqlite;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Security;

namespace RotMud.Tests.Security;

[Collection("Sqlite")]
[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class PersistentAuthenticatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 25, 19, 0, 0, TimeSpan.Zero);

    private const string DefaultPassword = "bootstrap-secret";

    private static PersistentAuthenticator CreateAuthenticator(TempDatabase database, string? defaultPassword = null) =>
        new(
            database.CreateRepository(),
            new CharacterCredentialVerifier(new Argon2idPasswordHasher(Argon2Options.CheapForTests), defaultPassword),
            TimeProvider.System);

    private static LoginRequest Request(string name, string password) =>
        new(name, password.ToCharArray());

    private static async Task RegisterAsync(TempDatabase database, string name, string password)
    {
        Argon2idPasswordHasher hasher = new();
        CharacterSaveData save = NewPlayerDocument(name);

        await database.CreateRepository().CreateAsync(save, hasher.Hash(password));
    }

    private static CharacterSaveData NewPlayerDocument(string name) =>
        CharacterSaveData.FromCharacter(new Character(0, name), Now);

    /// <summary>Empties the stored hash, the shape the seeded rows ship with.</summary>
    private static void BlankHash(TempDatabase database, string name)
    {
        using SqliteConnection connection = database.Database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE characters SET password_hash = '' WHERE name_normalized = @name;";
        command.Parameters.AddWithValue("@name", CharacterSaveData.NormalizeName(name));
        command.ExecuteNonQuery();
    }

    [Fact]
    public async Task AnUnusedNameReportsThatCreationShouldStart()
    {
        using TempDatabase database = new();
        PersistentAuthenticator authenticator = CreateAuthenticator(database);

        LoginResult result = await authenticator.AuthenticateAsync(Request("Ameroth", "hunter2"), CancellationToken.None);

        Assert.Equal(LoginOutcome.NewCharacter, result.Outcome);
        Assert.Equal("Ameroth", result.Name);
        Assert.Null(result.Save);

        // Nothing is written until the creation flow finishes.
        Assert.Equal(0, await database.CreateRepository().CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ARegisteredNameWithTheRightPasswordReturnsTheStoredDocument()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Ameroth", "hunter2");

        CharacterSaveData changed = NewPlayerDocument("Ameroth") with { Level = 30, RoomVnum = 3050 };
        await database.CreateRepository().SaveAsync(changed, TestContext.Current.CancellationToken);

        LoginResult result = await CreateAuthenticator(database)
            .AuthenticateAsync(Request("Ameroth", "hunter2"), CancellationToken.None);

        Assert.Equal(LoginOutcome.Success, result.Outcome);
        Assert.Equal(30, result.Save!.Level);
        Assert.Equal(3050, result.Save.RoomVnum);
        Assert.False(result.UsedDefaultPassword);
    }

    [Fact]
    public async Task ARegisteredNameWithAWrongPasswordIsRejected()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Ameroth", "hunter2");

        LoginResult result = await CreateAuthenticator(database)
            .AuthenticateAsync(Request("Ameroth", "hunter3"), CancellationToken.None);

        Assert.Equal(LoginOutcome.Denied, result.Outcome);
        Assert.Null(result.Save);
        Assert.Equal(1, await database.CreateRepository().CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NamesAreMatchedCaseInsensitively()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Ameroth", "hunter2");

        LoginResult result = await CreateAuthenticator(database)
            .AuthenticateAsync(Request("AMEROTH", "hunter2"), CancellationToken.None);

        Assert.Equal(LoginOutcome.Success, result.Outcome);
    }

    [Fact]
    public async Task AnEmptyNameIsRejected()
    {
        using TempDatabase database = new();

        LoginResult result = await CreateAuthenticator(database)
            .AuthenticateAsync(Request("   ", "hunter2"), CancellationToken.None);

        Assert.Equal(LoginOutcome.Denied, result.Outcome);
    }

    [Fact]
    public async Task ADocumentFromANewerBuildIsRefusedAsUnreadable()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Ameroth", "hunter2");

        CharacterSaveData future = NewPlayerDocument("Ameroth")
            with
        { Version = CharacterSaveData.CurrentVersion + 1 };

        Assert.True(await database.CreateRepository().SaveAsync(future, TestContext.Current.CancellationToken));

        LoginResult result = await CreateAuthenticator(database)
            .AuthenticateAsync(Request("Ameroth", "hunter2"), CancellationToken.None);

        // The password was right, so this is not the generic denial: the body is refused whole
        // rather than applied half read.
        Assert.Equal(LoginOutcome.Incompatible, result.Outcome);
        Assert.Null(result.Save);
    }

    [Fact]
    public async Task ADocumentFromTheOldestShapeIsSteppedForwardOnLogin()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Ameroth", "hunter2");

        CharacterSaveData oldest = NewPlayerDocument("Ameroth")
            with
        { Version = SaveDataMigrator.OldestVersion, Level = 30 };

        Assert.True(await database.CreateRepository().SaveAsync(oldest, TestContext.Current.CancellationToken));

        LoginResult result = await CreateAuthenticator(database)
            .AuthenticateAsync(Request("Ameroth", "hunter2"), CancellationToken.None);

        Assert.Equal(LoginOutcome.Success, result.Outcome);
        Assert.Equal(CharacterSaveData.CurrentVersion, result.Save!.Version);
        Assert.Equal(30, result.Save.Level);
    }

    [Fact]
    public async Task AnEmptyHashAcceptsTheDefaultPasswordAndAsksForAChange()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Torvold", "unused");
        BlankHash(database, "Torvold");

        LoginResult result = await CreateAuthenticator(database, DefaultPassword)
            .AuthenticateAsync(Request("Torvold", DefaultPassword), CancellationToken.None);

        Assert.Equal(LoginOutcome.Success, result.Outcome);
        Assert.True(result.UsedDefaultPassword);
        Assert.NotNull(result.Save);
    }

    [Fact]
    public async Task AnEmptyHashRejectsAnyOtherPassword()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Torvold", "unused");
        BlankHash(database, "Torvold");

        LoginResult result = await CreateAuthenticator(database, DefaultPassword)
            .AuthenticateAsync(Request("Torvold", "not-the-default"), CancellationToken.None);

        Assert.Equal(LoginOutcome.Denied, result.Outcome);
        Assert.False(result.UsedDefaultPassword);
    }

    [Fact]
    public async Task AnEmptyHashIsRejectedWhenNoDefaultPasswordIsConfigured()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Torvold", "unused");
        BlankHash(database, "Torvold");

        LoginResult result = await CreateAuthenticator(database)
            .AuthenticateAsync(Request("Torvold", DefaultPassword), CancellationToken.None);

        Assert.Equal(LoginOutcome.Denied, result.Outcome);
    }

    [Fact]
    public async Task AStoredHashDoesNotAcceptTheDefaultPassword()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Ameroth", "hunter2");

        LoginResult result = await CreateAuthenticator(database, DefaultPassword)
            .AuthenticateAsync(Request("Ameroth", DefaultPassword), CancellationToken.None);

        Assert.Equal(LoginOutcome.Denied, result.Outcome);
    }
}
