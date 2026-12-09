using Microsoft.Data.Sqlite;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Boot;
using RotMud.Server.Configuration;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Security;
using RotMud.TestKit;

namespace RotMud.Tests.Security;

/// <summary>
/// A password is read at the login prompt and stored as a hash in one column; neither the plaintext
/// nor the hash is a thing the log or the character document carries.
/// </summary>
/// <remarks>
/// <para>
/// Four surfaces, because a leak needs only one of them: the boot, which warns about a seeded staff
/// account and has to name the account rather than its credential; the login path, whose only line
/// is a document refusal; the <c>.env</c> reader, whose warning names a line number because the
/// content it could not read is very often the secret itself; and the stored document, which is a
/// JSON body an operator can read with <c>--migrate dump</c>.
/// </para>
/// <para>
/// Capturing the real logger rather than asserting on source text is the point: a case that greps
/// for <c>LogInformation</c> passes whatever the call prints, while this one fails the day a
/// well-meaning line adds the value.
/// </para>
/// </remarks>
[Collection(TestCollections.Sqlite)]
[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class SecretLeakTests
{
    private const string Password = "Correct-Horse-Battery-Staple-42";

    [Fact]
    public void TheBootNamesASeededStaffAccountWithoutItsCredential()
    {
        // A path with no file, so the first boot applies the shipped versions itself: the kit's
        // throwaway database clears the seeded rows a store test counts, and those rows are the
        // point here.
        using TempDirectory directory = new();
        string path = Path.Combine(directory.Path, "boot.db");

        ServerOptions options = new()
        {
            DatabasePath = path,
            MigrationsDirectory = Migrations(),
        };

        HostBuilders.BuildDatabase(options, new FakeHostEnvironment(), new CapturingFactory(new CapturingLogger()));

        // The shipped seed carries no credential, so the warning this case is about belongs to a
        // file seeded by an earlier script. Give the staff row a hash and boot the same file again.
        using (SqliteConnection connection = new SqliteDatabase(path).Open())
        {
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText =
                "UPDATE characters SET password_hash = '$argon2id$v=19$m=65536,t=3,p=2$c2FsdA==$aGFzaA==' "
                + "WHERE name_normalized = 'torvold';";
            command.ExecuteNonQuery();
        }

        CapturingLogger log = new();

        HostBuilders.BuildDatabase(options, new FakeHostEnvironment(), new CapturingFactory(log));

        // The row an earlier seed left with a hash is one the boot has to name, without its credential.
        Assert.Contains(log.Entries, entry => entry.Message.Contains("torvold", StringComparison.Ordinal));
        Assert.DoesNotContain("argon2", log.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password_hash", log.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDocumentRefusalNamesTheCharacterAndNotTheCredential()
    {
        using TempDatabase database = new();
        CapturingLogger log = new();

        await database.CreateRepository().CreateAsync(
            CharacterSaveData.FromCharacter(new Character(1, "Ameroth"), DateTimeOffset.UnixEpoch),
            new Argon2idPasswordHasher(Argon2Options.CheapForTests).Hash(Password), TestContext.Current.CancellationToken);

        Assert.True(await database.CreateRepository().SaveAsync(
            CharacterSaveData.FromCharacter(new Character(1, "Ameroth"), DateTimeOffset.UnixEpoch)
                with
            { Version = CharacterSaveData.CurrentVersion + 1 }, TestContext.Current.CancellationToken));

        PersistentAuthenticator authenticator = new(
            database.CreateRepository(),
            new CharacterCredentialVerifier(new Argon2idPasswordHasher(Argon2Options.CheapForTests), null),
            TimeProvider.System,
            new CapturingLogger<PersistentAuthenticator>(log));

        LoginResult result = await authenticator.AuthenticateAsync(
            new LoginRequest("Ameroth", Password.ToCharArray()),
            CancellationToken.None);

        Assert.Equal(LoginOutcome.Incompatible, result.Outcome);
        Assert.NotEmpty(log.Entries);
        Assert.Contains(
            log.Entries,
            entry => entry.Message.Contains("ameroth", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(Password, log.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("argon2", log.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AnUnreadableDotEnvLineIsReportedByNumberAndNotByContent()
    {
        using TempDirectory directory = new();

        File.WriteAllText(
            Path.Combine(directory.Path, DotEnv.FileName),
            $"ADMIN_PASS={Password}\n{Password}\n");

        DotEnvResult result = DotEnv.Load(directory.Path);

        Assert.Equal(1, result.Applied);
        string warning = Assert.Single(result.Warnings);

        Assert.Contains("line 2", warning, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, warning, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheStoredDocumentCarriesNoCredential()
    {
        using TempDatabase database = new();

        Argon2idPasswordHasher hasher = new(Argon2Options.CheapForTests);
        string hash = hasher.Hash(Password);

        await database.CreateRepository().CreateAsync(
            CharacterSaveData.FromCharacter(new Character(1, "Ameroth"), DateTimeOffset.UnixEpoch),
            hash, TestContext.Current.CancellationToken);

        using SqliteConnection connection = new($"Data Source={database.Path}");
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT data FROM characters WHERE name_normalized = 'ameroth';";
        string document = (string)command.ExecuteScalar()!;

        Assert.DoesNotContain(Password, document, StringComparison.Ordinal);
        Assert.DoesNotContain("argon2", document, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", document, StringComparison.OrdinalIgnoreCase);

        // The hash has a home, so the case above is about where it is rather than about losing it.
        Assert.Equal(hash, await database.CreateRepository().LoadPasswordHashAsync("ameroth", TestContext.Current.CancellationToken));
    }

    private static string Migrations() =>
        Path.Combine(ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory), "content", "migrations");

    private sealed class CapturingFactory(CapturingLogger logger) : ILoggerFactory
    {
        public void AddProvider(ILoggerProvider provider)
        {
        }

        public ILogger CreateLogger(string categoryName) => logger;

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger<T>(CapturingLogger logger) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            logger.Log(logLevel, eventId, state, exception, formatter);
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = "RotMud.Tests";

        public string ContentRootPath { get; set; } = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
