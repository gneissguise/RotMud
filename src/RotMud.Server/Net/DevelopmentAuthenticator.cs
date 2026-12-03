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

    /// <summary>Creates the authenticator.</summary>
    /// <param name="clock">Clock used for the document timestamp.</param>
    /// <exception cref="ArgumentNullException"><paramref name="clock"/> is null.</exception>
    public DevelopmentAuthenticator(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        _clock = clock;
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
        return ValueTask.FromResult(false);
    }
}
