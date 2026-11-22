namespace RotMud.Core.Dice;

/// <summary>
/// The one gameplay generator the simulation may fall back to.
/// </summary>
/// <remarks>
/// <para>
/// Gameplay dice are not a secret, so <see cref="System.Random.Shared"/> is the right production
/// source and a seeded generator is the right test source. The problem was that the fallback was
/// written out at five call sites, so a test that forgot to pass a generator became a lottery
/// without anything naming the decision.
/// </para>
/// <para>
/// This type owns the single reference. Every other file takes a <see cref="System.Random"/> and
/// falls back to <see cref="Shared"/> here, and an architecture test fails the build if
/// <c>Random.Shared</c> appears anywhere else under <c>src/</c>. Security material never comes from
/// this type; it uses <see cref="System.Security.Cryptography.RandomNumberGenerator"/>.
/// </para>
/// </remarks>
public static class GameplayRandom
{
    /// <summary>The shared gameplay generator.</summary>
    public static System.Random Shared => System.Random.Shared;

    /// <summary>Creates a seeded generator for a test or a reproducible run.</summary>
    /// <param name="seed">Seed value.</param>
    /// <returns>A deterministic generator.</returns>
    public static System.Random Seeded(int seed) => new(seed);
}
