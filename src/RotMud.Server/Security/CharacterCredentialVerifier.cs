namespace RotMud.Server.Security;

/// <summary>
/// Checks a password against a character's stored PHC string, falling back to the configured
/// default password when the row has no hash.
/// </summary>
/// <remarks>
/// <para>
/// A seeded character has an empty <c>password_hash</c> until somebody claims it. The optional
/// <c>RotMud:DefaultPassword</c> is what lets that claim happen: the value is hashed once with the
/// production hasher when this type is built, so the check runs through the same Argon2id verify
/// and constant-time comparison as a stored credential, and the plaintext is not kept.
/// </para>
/// <para>
/// The fallback never applies to a row that has a hash. A wrong password, a missing default, and a
/// foreign hash are all the same answer: <see langword="false"/>.
/// </para>
/// </remarks>
public sealed class CharacterCredentialVerifier
{
    private readonly IPasswordHasher _hasher;
    private readonly string? _defaultHash;

    /// <summary>Creates the verifier.</summary>
    /// <param name="hasher">Hasher for stored and default credentials.</param>
    /// <param name="defaultPassword">
    /// Password accepted only by a row whose stored hash is empty, or null and empty to disable the
    /// fallback.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="hasher"/> is null.</exception>
    public CharacterCredentialVerifier(IPasswordHasher hasher, string? defaultPassword)
    {
        ArgumentNullException.ThrowIfNull(hasher);

        _hasher = hasher;
        _defaultHash = string.IsNullOrEmpty(defaultPassword) ? null : hasher.Hash(defaultPassword);
    }

    /// <summary>Checks a password against a stored hash, or the default when the hash is empty.</summary>
    /// <param name="password">Plaintext, valid only for the call.</param>
    /// <param name="storedHash">Stored PHC string, or an empty span for a row without a credential.</param>
    /// <returns><see langword="true"/> when the password matches.</returns>
    public bool Verify(ReadOnlySpan<char> password, ReadOnlySpan<char> storedHash) =>
        _hasher.Verify(password, storedHash.IsEmpty ? _defaultHash.AsSpan() : storedHash);

    /// <summary>Derives a PHC string for a replacement password.</summary>
    /// <param name="password">Plaintext, valid only for the call.</param>
    /// <returns>An Argon2id PHC string, safe to store.</returns>
    public string Hash(ReadOnlySpan<char> password) => _hasher.Hash(password);
}
