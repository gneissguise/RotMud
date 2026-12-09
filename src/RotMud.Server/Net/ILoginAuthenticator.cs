using RotMud.Core.Serialization;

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
    /// <summary>Credentials accepted and the character document is ready.</summary>
    Success = 0,

    /// <summary>Credentials rejected. The caller shows the generic failure message.</summary>
    Denied = 1,

    /// <summary>The check is still running and will complete on another thread.</summary>
    Pending = 2,

    /// <summary>The name is unused, so the login flow starts character creation.</summary>
    NewCharacter = 3,

    /// <summary>
    /// The credentials were right but the stored document cannot be read by this build, so the
    /// login is refused instead of applying a body that would be misread.
    /// </summary>
    Incompatible = 4,
}

/// <summary>Result of an authentication attempt.</summary>
public readonly struct LoginResult
{
    private LoginResult(LoginOutcome outcome, CharacterSaveData? save, string name, bool usedDefaultPassword)
    {
        Outcome = outcome;
        Save = save;
        Name = name;
        UsedDefaultPassword = usedDefaultPassword;
    }

    /// <summary>Outcome of the attempt.</summary>
    public LoginOutcome Outcome { get; }

    /// <summary>
    /// The character document to attach, for <see cref="LoginOutcome.Success"/>
    /// only.
    /// </summary>
    /// <remarks>
    /// An authenticator returns data rather than a live <c>Character</c> because
    /// identity and world membership belong to the pulse thread: the login flow
    /// mints the id, applies the document, and places the character in a room
    /// once the credentials are settled.
    /// </remarks>
    public CharacterSaveData? Save { get; }

    /// <summary>Name to create, for <see cref="LoginOutcome.NewCharacter"/> only.</summary>
    public string Name { get; }

    /// <summary>
    /// Whether the password checked out against the configured default because the row had no
    /// hash, so the session has to set one of its own.
    /// </summary>
    public bool UsedDefaultPassword { get; }

    /// <summary>Credentials accepted.</summary>
    /// <param name="save">Document describing the character to attach.</param>
    /// <param name="usedDefaultPassword">
    /// Whether the row had no hash and the configured default password was accepted.
    /// </param>
    /// <returns>A success result.</returns>
    public static LoginResult Success(CharacterSaveData save, bool usedDefaultPassword = false) =>
        new(LoginOutcome.Success, save, "", usedDefaultPassword);

    /// <summary>The name is free, so creation starts.</summary>
    /// <param name="name">Name the player typed.</param>
    /// <returns>A new-character result.</returns>
    public static LoginResult NewCharacter(string name) => new(LoginOutcome.NewCharacter, null, name, false);

    /// <summary>Credentials rejected.</summary>
    /// <returns>A denial result.</returns>
    public static LoginResult Rejected() => new(LoginOutcome.Denied, null, "", false);

    /// <summary>The stored document cannot be read by this build.</summary>
    /// <returns>An incompatible result.</returns>
    public static LoginResult Unreadable() => new(LoginOutcome.Incompatible, null, "", false);

    /// <summary>The check continues off the pulse loop.</summary>
    /// <returns>A pending result.</returns>
    public static LoginResult Deferred() => new(LoginOutcome.Pending, null, "", false);
}

/// <summary>
/// Verifies a name and password before the login flow attaches a character.
/// </summary>
/// <remarks>
/// <see cref="PersistentAuthenticator"/> is the production implementation,
/// backed by Argon2id and the character repository.
/// <see cref="DevelopmentAuthenticator"/> exists for probes and development.
/// Implementations must not block the pulse loop: return
/// <see cref="LoginResult.Deferred"/> and complete later when the work is
/// expensive; <see cref="LoginFlow"/> waits for the task and posts the final
/// result through <c>MudWorld.EnqueueAction</c> so it lands on the loop thread.
/// </remarks>
public interface ILoginAuthenticator
{
    /// <summary>Verifies one attempt.</summary>
    /// <param name="request">Name and password to verify.</param>
    /// <param name="cancellationToken">Cancels the attempt when the connection drops.</param>
    /// <returns>The outcome.</returns>
    ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>Whether a stored character already uses this name.</summary>
    /// <param name="name">Name to probe, with the first letter capitalised.</param>
    /// <param name="cancellationToken">Cancels the probe when the connection drops.</param>
    /// <returns>True when a stored row exists.</returns>
    /// <remarks>
    /// The C nanny loads the character before it decides between the old-password prompt and the
    /// new-name confirmation, so the port needs the same yes-or-no answer without hashing an empty
    /// password. The probe reveals only what the source already reveals at that prompt.
    /// </remarks>
    ValueTask<bool> CharacterExistsAsync(string name, CancellationToken cancellationToken);
}
