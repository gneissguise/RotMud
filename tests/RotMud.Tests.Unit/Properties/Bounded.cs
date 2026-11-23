using FsCheck;
using FsCheck.Fluent;

namespace RotMud.Tests.Unit.Properties;

/// <summary>
/// Bounded generators shared by the property tests. Every word is lowercase ASCII and every text
/// is drawn from a small alphabet, so a counterexample stays readable and shrinking is cheap.
/// </summary>
internal static class Bounded
{
    /// <summary>Generates a lowercase word of the given length range.</summary>
    public static Gen<string> Word(int minimumLength = 1, int maximumLength = 8) =>
        Gen.Choose(minimumLength, maximumLength)
            .SelectMany(length => Gen.Choose(0, 25).ListOf(length))
            .Select(codes => new string([.. codes.Select(code => (char)('a' + code))]));

    /// <summary>Generates text of at most <paramref name="maximumLength"/> characters from an alphabet.</summary>
    public static Gen<string> Text(string alphabet, int maximumLength = 16) =>
        Gen.Choose(0, maximumLength)
            .SelectMany(length => Gen.Elements(alphabet.ToCharArray()).ListOf(length))
            .Select(chars => new string([.. chars]));
}
