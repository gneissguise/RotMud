using System.Security.Cryptography;
using System.Text;

namespace RotMud.Server.Security;

/// <summary>
/// Compares secrets without leaking their contents through timing.
/// </summary>
/// <remarks>
/// A byte-by-byte comparison stops at the first difference, so its duration
/// reveals how much of a guess was correct. Every check on a password hash, a
/// session token, or an API key must go through
/// <see cref="CryptographicOperations.FixedTimeEquals"/> instead, which always
/// reads both inputs in full.
/// </remarks>
public static class TokenComparer
{
    /// <summary>Compares two byte sequences in constant time.</summary>
    /// <param name="expected">Stored value.</param>
    /// <param name="actual">Candidate value.</param>
    /// <returns><see langword="true"/> when both are the same length and content.</returns>
    public static bool Equals(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual) =>
        expected.Length == actual.Length
        && CryptographicOperations.FixedTimeEquals(expected, actual);

    /// <summary>Compares two text secrets in constant time.</summary>
    /// <param name="expected">Stored value.</param>
    /// <param name="actual">Candidate value.</param>
    /// <returns><see langword="true"/> when both are the same length and content.</returns>
    /// <remarks>
    /// The UTF-8 encoding allocates, so this overload is for one-shot checks such
    /// as an operator-supplied token. Hot paths should compare bytes.
    /// </remarks>
    public static bool Equals(ReadOnlySpan<char> expected, ReadOnlySpan<char> actual)
    {
        if (expected.Length != actual.Length)
        {
            return false;
        }

        int byteCount = Encoding.UTF8.GetMaxByteCount(expected.Length);
        byte[]? rentedExpected = null;
        byte[]? rentedActual = null;

        Span<byte> expectedBytes = byteCount <= 256
            ? stackalloc byte[256]
            : (rentedExpected = new byte[byteCount]);

        Span<byte> actualBytes = byteCount <= 256
            ? stackalloc byte[256]
            : (rentedActual = new byte[byteCount]);

        try
        {
            int expectedLength = Encoding.UTF8.GetBytes(expected, expectedBytes);
            int actualLength = Encoding.UTF8.GetBytes(actual, actualBytes);

            return expectedLength == actualLength
                && CryptographicOperations.FixedTimeEquals(expectedBytes[..expectedLength], actualBytes[..actualLength]);
        }
        finally
        {
            expectedBytes.Clear();
            actualBytes.Clear();

            if (rentedExpected is not null)
            {
                CryptographicOperations.ZeroMemory(rentedExpected);
            }

            if (rentedActual is not null)
            {
                CryptographicOperations.ZeroMemory(rentedActual);
            }
        }
    }
}
