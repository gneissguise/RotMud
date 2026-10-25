namespace RotMud.Server.Net;

/// <summary>
/// Rejects every login attempt. Registered when
/// <c>RotMud:AllowAnyLogin</c> is off, which is the default outside
/// development, until Phase 6 supplies the real authenticator.
/// </summary>
public sealed class RejectingAuthenticator : ILoginAuthenticator
{
    /// <inheritdoc/>
    public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(LoginResult.Rejected());
}
