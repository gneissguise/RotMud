using RotMud.Core.Serialization;

namespace RotMud.Server.Net;

/// <summary>
/// Accepts every login and describes a fresh, transient character. This exists
/// so the transport can be exercised end to end without a database, and it must
/// never be enabled in production.
/// </summary>
/// <remarks>
/// The document it returns carries no room, so <see cref="LoginFlow"/> places the
/// character in the configured start room. Nothing is written to the repository,
/// which means a save during such a session updates no row.
/// </remarks>
public sealed class DevelopmentAuthenticator : ILoginAuthenticator
{
    private readonly TimeProvider _clock;
    private readonly bool _reuseCharacters;

    /// <summary>Creates the authenticator.</summary>
    /// <param name="clock">Clock used for the document timestamp.</param>
    /// <param name="reuseCharacters">
    /// Whether every name should take the existing-character login path. The k6 harness sets
    /// this so a load run does not pay Argon2id for every session.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="clock"/> is null.</exception>
    public DevelopmentAuthenticator(TimeProvider clock, bool reuseCharacters = false)
    {
        ArgumentNullException.ThrowIfNull(clock);

        _clock = clock;
        _reuseCharacters = reuseCharacters;
    }

    /// <inheritdoc/>
    public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CharacterSaveData save = NewPlayer.Create(request.Name, _clock.GetUtcNow());

        return ValueTask.FromResult(LoginResult.Success(save));
    }

    /// <inheritdoc/>
    public ValueTask<bool> CharacterExistsAsync(string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = name;
        return ValueTask.FromResult(_reuseCharacters);
    }
}
