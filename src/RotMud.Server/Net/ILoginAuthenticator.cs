using RotMud.Core.Domain;

namespace RotMud.Server.Net;

/// <summary>Login credentials handed to an <see cref="ILoginAuthenticator"/>.</summary>
/// <remarks>
/// <see cref="Password"/> is a caller-owned buffer that is cleared as soon as the
/// call completes. An authenticator that returns
/// <see cref="LoginOutcome.Pending"/> must copy the characters before returning,
/// and must never keep, log, or intern them.
/// </remarks>
public readonly struct LoginRequest
{
    /// <summary>Creates a request.</summary>
    /// <param name="name">Player name, with the first letter capitalised.</param>
    /// <param name="password">Plaintext password, valid only for the call.</param>
    public LoginRequest(string name, ReadOnlyMemory<char> password)
    {
        Name = name;
        Password = password;
    }

    /// <summary>Player name, with the first letter capitalised.</summary>
    public string Name { get; }

    /// <summary>Plaintext password.</summary>
    public ReadOnlyMemory<char> Password { get; }
}

/// <summary>How an authentication attempt ended.</summary>
public enum LoginOutcome
{
    /// <summary>Credentials accepted and the character is ready.</summary>
    Success = 0,

    /// <summary>Credentials rejected. The caller shows the generic failure message.</summary>
    Denied = 1,

    /// <summary>The check is still running and will complete on another thread.</summary>
    Pending = 2,
}

/// <summary>Result of an authentication attempt.</summary>
public readonly struct LoginResult
{
    private LoginResult(LoginOutcome outcome, Character? character)
    {
        Outcome = outcome;
        Character = character;
    }

    /// <summary>Outcome of the attempt.</summary>
    public LoginOutcome Outcome { get; }

    /// <summary>The authenticated character, for <see cref="LoginOutcome.Success"/> only.</summary>
    public Character? Character { get; }

    /// <summary>Credentials accepted.</summary>
    /// <param name="character">Character that becomes the session's character.</param>
    /// <returns>A success result.</returns>
    public static LoginResult Success(Character character) => new(LoginOutcome.Success, character);

    /// <summary>Credentials rejected.</summary>
    /// <returns>A denial result.</returns>
    public static LoginResult Rejected() => new(LoginOutcome.Denied, null);

    /// <summary>The check continues off the pulse loop.</summary>
    /// <returns>A pending result.</returns>
    public static LoginResult Deferred() => new(LoginOutcome.Pending, null);
}

/// <summary>
/// Verifies a name and password before the login flow attaches a character.
/// </summary>
/// <remarks>
/// Phase 6 supplies the real implementation, backed by Argon2id and the
/// character repository. Phase 3 ships <see cref="DevelopmentAuthenticator"/>.
/// Implementations must not block the pulse loop: return
/// <see cref="LoginResult.PendingResult"/> and complete later when the work is
/// expensive, then post the final result through
/// <c>MudWorld.EnqueueAction</c> so it lands on the loop thread.
/// </remarks>
public interface ILoginAuthenticator
{
    /// <summary>Verifies one attempt.</summary>
    /// <param name="request">Name and password to verify.</param>
    /// <param name="cancellationToken">Cancels the attempt when the connection drops.</param>
    /// <returns>The outcome.</returns>
    ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken);
}
