using Microsoft.Extensions.Logging;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;
using RotMud.Server.Security;

namespace RotMud.Server.Net;

/// <summary>
/// The production authenticator: Argon2id credentials plus the stored character
/// document.
/// </summary>
/// <remarks>
/// <para>
/// An unused name returns <see cref="LoginOutcome.NewCharacter"/> rather than
/// registering, so the login flow can collect the password, race, sex, class,
/// and alignment that a ROT <c>nanny</c> asks for. <see cref="CharacterRegistrar"/>
/// commits the result.
/// </para>
/// <para>
/// Every hash and database call runs on the thread pool. Argon2id at the project
/// floor deliberately costs tens of milliseconds, which is far too long to spend
/// on the pulse thread, so the whole attempt is pushed off it and
/// <see cref="LoginFlow"/> posts the outcome back through
/// <c>MudWorld.EnqueueAction</c>.
/// </para>
/// <para>
/// A wrong password and a name that fails to load both produce the same
/// rejection, so a failed login never reveals whether the name exists.
/// </para>
/// <para>
/// A row whose stored hash is empty has no credential of its own. The optional
/// <c>RotMud:DefaultPassword</c> is accepted for that row and only that row, and the success
/// carries <see cref="LoginResult.UsedDefaultPassword"/> so the login flow can tell the player to
/// set a password immediately.
/// </para>
/// <para>
/// A document this build cannot read is a different answer from a rejected password, because
/// the password was right: <see cref="SaveDataMigrator"/> either steps the body forward or the
/// attempt ends as <see cref="LoginOutcome.Incompatible"/>, leaving the row untouched.
/// </para>
/// </remarks>
public sealed class PersistentAuthenticator : ILoginAuthenticator
{
    private readonly CharacterRepository _repository;
    private readonly CharacterCredentialVerifier _credentials;
    private readonly TimeProvider _clock;
    private readonly ILogger<PersistentAuthenticator>? _logger;

    /// <summary>Creates the authenticator.</summary>
    /// <param name="repository">Character store.</param>
    /// <param name="credentials">Stored and default credential verifier.</param>
    /// <param name="clock">Clock used for the document timestamp.</param>
    /// <param name="logger">Server log, or null to drop the document refusal line.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public PersistentAuthenticator(
        CharacterRepository repository,
        CharacterCredentialVerifier credentials,
        TimeProvider clock,
        ILogger<PersistentAuthenticator>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(clock);

        _repository = repository;
        _credentials = credentials;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc/>
    public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        // Task.Run, not a bare async method: Microsoft.Data.Sqlite completes its
        // async API synchronously, so an awaited call would still run the hash and
        // the query on the pulse thread.
        return new ValueTask<LoginResult>(Task.Run(() => RunAsync(request, cancellationToken), cancellationToken));
    }

    /// <inheritdoc/>
    public ValueTask<bool> CharacterExistsAsync(string name, CancellationToken cancellationToken)
    {
        string normalized = CharacterSaveData.NormalizeName(name);

        if (normalized.Length == 0)
        {
            return ValueTask.FromResult(false);
        }

        return new ValueTask<bool>(Task.Run(
            async () =>
            {
                try
                {
                    return await _repository.LoadPasswordHashAsync(normalized, cancellationToken).ConfigureAwait(false) is not null;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception)
                {
                    return false;
                }
            },
            cancellationToken));
    }

    private async Task<LoginResult> RunAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        string normalized = CharacterSaveData.NormalizeName(request.Name);

        if (normalized.Length == 0)
        {
            return LoginResult.Rejected();
        }

        try
        {
            string? hash = await _repository.LoadPasswordHashAsync(normalized, cancellationToken).ConfigureAwait(false);

            if (hash is null)
            {
                return LoginResult.NewCharacter(request.Name);
            }

            bool usedDefault = hash.Length == 0;

            if (!_credentials.Verify(request.Password.Span, hash))
            {
                return LoginResult.Rejected();
            }

            CharacterSaveData? saved = await _repository.LoadAsync(normalized, cancellationToken).ConfigureAwait(false);

            if (saved is null)
            {
                return LoginResult.Rejected();
            }

            if (!SaveDataMigrator.TryPrepare(saved, out CharacterSaveData prepared, out SaveDataRefusal refusal))
            {
                _logger?.LogError(
                    "Character {Name} could not be loaded: the stored document is version {Version}, this build reads up to {Current}, refusal {Refusal}.",
                    normalized,
                    saved.Version,
                    CharacterSaveData.CurrentVersion,
                    refusal);

                return LoginResult.Unreadable();
            }

            return LoginResult.Success(prepared, usedDefault);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // A storage fault must look like a rejected login, never like a
            // successful one and never like a server crash.
            return LoginResult.Rejected();
        }
    }
}
