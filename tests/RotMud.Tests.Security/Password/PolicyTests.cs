using RotMud.Server.Security;

namespace RotMud.Tests.Security;

/// <summary>
/// The hashing policy: the production floor is asserted once, the profile validator refuses
/// anything below it, and a cheap profile exists only for a test that needs a round trip.
/// </summary>
/// <remarks>
/// The floor is a decision, not a measurement, so the case names the numbers: 64 MiB, three
/// iterations, two lanes, and a 16-byte salt. A stored hash may ask for more than the floor and is
/// still accepted up to the ceilings, which are <c>PhcParsingTests</c>' subject; here the question
/// is only what this server will produce and what it will refuse to run with.
/// </remarks>
[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class PolicyTests
{
    [Fact]
    public void ProductionMeetsEveryFloor()
    {
        Argon2Options options = Argon2Options.Production;

        Assert.True(options.MeetsProductionFloor);
        Assert.Equal(64 * 1024, options.MemoryKibibytes);
        Assert.Equal(3, options.Iterations);
        Assert.Equal(2, options.Parallelism);
        Assert.Equal(16, options.SaltLength);
    }

    [Fact]
    public void ValidateProductionRefusesAProfileBelowTheFloor()
    {
        Argon2Options cheap = Argon2Options.CheapForTests;

        Assert.False(cheap.MeetsProductionFloor);
        Assert.Throws<InvalidOperationException>(() => Argon2Options.ValidateProduction(cheap));
    }

    [Theory]
    [InlineData(0, 3, 2)]
    [InlineData(64 * 1024, 0, 2)]
    [InlineData(64 * 1024, 3, 0)]
    public void ValidateRejectsANonPositiveCost(int memory, int iterations, int parallelism)
    {
        Argon2Options options = new()
        {
            MemoryKibibytes = memory,
            Iterations = iterations,
            Parallelism = parallelism,
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => Argon2Options.Validate(options));
    }

    [Fact]
    public void CheapProfileStillHashesAndVerifies()
    {
        Argon2idPasswordHasher hasher = new(Argon2Options.CheapForTests);

        string phc = hasher.Hash("correct horse");

        Assert.StartsWith("$argon2id$v=19$m=1024,t=1,p=1$", phc, StringComparison.Ordinal);
        Assert.True(hasher.Verify("correct horse", phc));
        Assert.False(hasher.Verify("wrong horse", phc));
    }

    [Fact]
    public void HashUsesAFreshSaltEveryTime()
    {
        Argon2idPasswordHasher hasher = new();

        Assert.NotEqual(hasher.Hash("hunter2"), hasher.Hash("hunter2"));
    }

    [Fact]
    public void HashRejectsAnEmptyPassword()
    {
        Argon2idPasswordHasher hasher = new();

        Assert.Throws<ArgumentException>(() => hasher.Hash(""));
    }

    [Fact]
    public void HashHandlesNonAsciiPasswords()
    {
        Argon2idPasswordHasher hasher = new();

        string hash = hasher.Hash("pässwörd-ünicode-日本語");

        Assert.True(hasher.Verify("pässwörd-ünicode-日本語", hash));
        Assert.False(hasher.Verify("passwörd-ünicode-日本語", hash));
    }

    [Fact]
    public void VerifyAcceptsTheOriginalPassword()
    {
        Argon2idPasswordHasher hasher = new();

        string hash = hasher.Hash("correct horse battery staple");

        Assert.True(hasher.Verify("correct horse battery staple", hash));
    }

    [Fact]
    public void VerifyRejectsAWrongPassword()
    {
        Argon2idPasswordHasher hasher = new();

        string hash = hasher.Hash("hunter2");

        Assert.False(hasher.Verify("hunter3", hash));
        Assert.False(hasher.Verify("", hash));
        Assert.False(hasher.Verify("hunter2 ", hash));
    }
}
