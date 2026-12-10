using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace RotMud.Server.Security;

/// <summary>
/// Hashes and verifies player passwords.
/// </summary>
/// <remarks>
/// Passwords are <see cref="ReadOnlySpan{T}"/> so a caller can hand over a pooled
/// buffer, and the implementation never turns one into a <see cref="string"/>.
/// </remarks>
public interface IPasswordHasher
{
    /// <summary>Derives a PHC string for one password.</summary>
    /// <param name="password">Plaintext, valid only for the call.</param>
    /// <returns>An Argon2id PHC string, safe to store.</returns>
    string Hash(ReadOnlySpan<char> password);

    /// <summary>Checks a password against a stored PHC string.</summary>
    /// <param name="password">Plaintext, valid only for the call.</param>
    /// <param name="phcString">Stored hash.</param>
    /// <returns><see langword="true"/> when the password matches.</returns>
    /// <remarks>
    /// An unparsable or foreign hash returns <see langword="false"/> instead of
    /// throwing, so a corrupt row cannot crash a login.
    /// </remarks>
    bool Verify(ReadOnlySpan<char> password, ReadOnlySpan<char> phcString);
}

/// <summary>
/// Argon2id password hashing, the only hashing scheme this engine accepts.
/// </summary>
/// <remarks>
/// <para>
/// Parameters meet the project floor: 64 MiB of memory, three iterations, two
/// lanes, and a 16-byte salt from <see cref="RandomNumberGenerator"/>. The stored
/// form is a PHC string, <c>$argon2id$v=19$m=65536,t=3,p=2$salt$hash</c>, so the
/// parameters travel with the hash and can be raised later without invalidating
/// existing credentials.
/// </para>
/// <para>
/// Comparison goes through <c>CryptographicOperations.FixedTimeEquals</c>,
/// and the derived bytes are cleared before they leave scope. A wrong length is
/// rejected without comparing.
/// </para>
/// </remarks>
public sealed class Argon2idPasswordHasher : IPasswordHasher, IDisposable
{
    /// <summary>Bytes of salt written for a new hash.</summary>
    public const int SaltLength = Argon2Options.ProductionSaltLength;

    /// <summary>Bytes of derived key.</summary>
    public const int HashLength = Argon2Options.ProductionHashLength;

    /// <summary>Memory cost in kibibytes.</summary>
    public const int MemorySizeKibibytes = Argon2Options.ProductionMemoryKibibytes;

    /// <summary>Iteration count.</summary>
    public const int Iterations = Argon2Options.ProductionIterations;

    /// <summary>Lane count.</summary>
    public const int Parallelism = Argon2Options.ProductionParallelism;

    /// <summary>Most hashing work that may run at once.</summary>
    /// <remarks>
    /// Each attempt allocates <see cref="MemorySizeKibibytes"/> while it runs, so a burst of logins
    /// would multiply the footprint by the number of connections at the prompt. Waiting here parks
    /// a worker thread, never the pulse loop, because every caller already runs this off the loop.
    /// </remarks>
    public const int MaximumConcurrency = 2;

    /// <summary>Ceiling for the memory cost a stored hash may ask for, four times the configured one.</summary>
    public const int MaximumMemoryKibibytes = Argon2Options.MaximumMemoryCeiling;

    /// <summary>Ceiling for the iteration count a stored hash may ask for.</summary>
    public const int MaximumIterations = Argon2Options.MaximumIterationsCeiling;

    /// <summary>Ceiling for the lane count a stored hash may ask for.</summary>
    public const int MaximumParallelism = Argon2Options.MaximumParallelismCeiling;

    private readonly SemaphoreSlim _gate = new(MaximumConcurrency, MaximumConcurrency);
    private readonly Argon2Options _options;

    /// <summary>Creates a hasher.</summary>
    /// <param name="options">Parameters, or null for <see cref="Argon2Options.Production"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is not positive.</exception>
    public Argon2idPasswordHasher(Argon2Options? options = null)
    {
        _options = options ?? Argon2Options.Production;
        Argon2Options.Validate(_options);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException"><paramref name="password"/> is empty.</exception>
    public string Hash(ReadOnlySpan<char> password)
    {
        // Argon2 rejects a zero-length password, and a password policy that lets
        // one through is a bug worth surfacing rather than hashing.
        if (password.IsEmpty)
        {
            throw new ArgumentException("A password must not be empty.", nameof(password));
        }

        _gate.Wait();

        try
        {
            byte[] salt = RandomNumberGenerator.GetBytes(_options.SaltLength);

            return Hash(password, salt, _options.MemoryKibibytes, _options.Iterations, _options.Parallelism);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    public bool Verify(ReadOnlySpan<char> password, ReadOnlySpan<char> phcString)
    {
        if (password.IsEmpty || phcString.IsEmpty || !TryParse(phcString, out PhcHash parsed))
        {
            return false;
        }

        _gate.Wait();

        try
        {
            byte[] candidate = Derive(password, parsed.Salt, parsed.MemoryKibibytes, parsed.Iterations, parsed.Parallelism);

            try
            {
                return candidate.Length == parsed.Hash.Length
                    && CryptographicOperations.FixedTimeEquals(candidate, parsed.Hash);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(candidate);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private string Hash(ReadOnlySpan<char> password, byte[] salt, int memoryKibibytes, int iterations, int parallelism)
    {
        byte[] derived = Derive(password, salt, memoryKibibytes, iterations, parallelism);

        try
        {
            // Prefix, three decimal parameters, two base64 fields, three '$'.
            Span<char> span = new char[128 + (salt.Length + derived.Length) * 2];
            int written = 0;

            written += Write(span[written..], "$argon2id$v=19$m=");
            memoryKibibytes.TryFormat(span[written..], out int memoryWritten, provider: CultureInfo.InvariantCulture);
            written += memoryWritten;

            written += Write(span[written..], ",t=");
            iterations.TryFormat(span[written..], out int iterationsWritten, provider: CultureInfo.InvariantCulture);
            written += iterationsWritten;

            written += Write(span[written..], ",p=");
            parallelism.TryFormat(span[written..], out int parallelismWritten, provider: CultureInfo.InvariantCulture);
            written += parallelismWritten;

            span[written++] = '$';
            Convert.TryToBase64Chars(salt, span[written..], out int saltWritten);
            written += saltWritten;

            span[written++] = '$';
            Convert.TryToBase64Chars(derived, span[written..], out int hashWritten);
            written += hashWritten;

            return new string(span[..written]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(derived);
        }
    }

    private static int Write(Span<char> destination, string text)
    {
        text.AsSpan().CopyTo(destination);
        return text.Length;
    }

    private byte[] Derive(ReadOnlySpan<char> password, byte[] salt, int memoryKibibytes, int iterations, int parallelism)
    {
        // Argon2 takes bytes, and the bytes are wiped as soon as the key is
        // derived, so the plaintext outlives the call in no form.
        byte[] utf8 = new byte[Encoding.UTF8.GetByteCount(password)];

        try
        {
            Encoding.UTF8.GetBytes(password, utf8);

            using Argon2id argon = new(utf8)
            {
                Salt = salt,
                MemorySize = memoryKibibytes,
                Iterations = iterations,
                DegreeOfParallelism = parallelism,
            };

            return argon.GetBytes(_options.HashLength);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(utf8);
        }
    }

    private bool TryParse(ReadOnlySpan<char> phcString, out PhcHash parsed)
    {
        parsed = default;

        // $argon2id$v=19$m=65536,t=3,p=2$<salt>$<hash>
        const string header = "$argon2id$v=19$";

        if (!phcString.StartsWith(header, StringComparison.Ordinal))
        {
            return false;
        }

        ReadOnlySpan<char> rest = phcString[header.Length..];

        int parametersEnd = rest.IndexOf('$');
        if (parametersEnd < 0)
        {
            return false;
        }

        ReadOnlySpan<char> parameters = rest[..parametersEnd];
        rest = rest[(parametersEnd + 1)..];

        int saltEnd = rest.IndexOf('$');
        if (saltEnd < 0)
        {
            return false;
        }

        ReadOnlySpan<char> saltText = rest[..saltEnd];
        ReadOnlySpan<char> hashText = rest[(saltEnd + 1)..];

        if (!TryReadParameter(parameters, "m=", out int memory)
            || !TryReadParameter(parameters, "t=", out int iterations)
            || !TryReadParameter(parameters, "p=", out int parallelism)
            || memory <= 0
            || iterations <= 0
            || parallelism <= 0
            || memory > _options.MaximumMemoryKibibytes
            || iterations > _options.MaximumIterations
            || parallelism > _options.MaximumParallelism)
        {
            return false;
        }

        byte[] salt = new byte[_options.SaltLength];
        byte[] hash = new byte[_options.HashLength];

        if (!Convert.TryFromBase64Chars(saltText, salt, out int saltLength)
            || !Convert.TryFromBase64Chars(hashText, hash, out int hashLength))
        {
            return false;
        }

        parsed = new PhcHash(salt[..saltLength], hash[..hashLength], memory, iterations, parallelism);
        return true;
    }

    private static bool TryReadParameter(ReadOnlySpan<char> parameters, string prefix, out int value)
    {
        value = 0;

        int start = parameters.IndexOf(prefix, StringComparison.Ordinal);

        if (start < 0)
        {
            return false;
        }

        ReadOnlySpan<char> tail = parameters[(start + prefix.Length)..];
        int end = tail.IndexOf(',');

        if (end >= 0)
        {
            tail = tail[..end];
        }

        return int.TryParse(tail, System.Globalization.NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private readonly record struct PhcHash(byte[] Salt, byte[] Hash, int MemoryKibibytes, int Iterations, int Parallelism);
    /// <summary>Releases the concurrency gate. The host disposes the singleton at shutdown.</summary>
    public void Dispose()
    {
        _gate.Dispose();
        GC.SuppressFinalize(this);
    }
}
