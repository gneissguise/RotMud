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
/// </remarks>
public sealed class PersistentAuthenticator : ILoginAuthenticator
{
    private readonly CharacterRepository _repository;
    private readonly IPasswordHasher _hasher;
    private readonly TimeProvider _clock;

    /// <summary>Creates the authenticator.</summary>
    /// <param name="repository">Character store.</param>
    /// <param name="hasher">Password hasher.</param>
    /// <param name="clock">Clock used for the document timestamp.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public PersistentAuthenticator(CharacterRepository repository, IPasswordHasher hasher, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentNullException.ThrowIfNull(clock);

        _repository = repository;
        _hasher = hasher;
        _clock = clock;
    }

    /// <inheritdoc/>
    public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        // Task.Run, not a bare async method: Microsoft.Data.Sqlite completes its
        // async API synchronously, so an awaited call would still run the hash and
        // the query on the pulse thread.
        return new ValueTask<LoginResult>(Task.Run(() => RunAsync(request, cancellationToken), cancellationToken));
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

            if (!_hasher.Verify(request.Password.Span, hash))
            {
                return LoginResult.Rejected();
            }

            CharacterSaveData? saved = await _repository.LoadAsync(normalized, cancellationToken).ConfigureAwait(false);

            return saved is null ? LoginResult.Rejected() : LoginResult.Success(saved);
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
