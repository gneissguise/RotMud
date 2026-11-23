using RotMud.Server.Security;

namespace RotMud.Tests.Security;

/// <summary>
/// The Argon2 parameter surface: the production floor is asserted once, and a cheap profile is
/// allowed for a test that only needs a round trip.
/// </summary>
[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class Argon2OptionsTests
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
    public void CheapProfileStillHashesAndVerifies()
    {
        Argon2idPasswordHasher hasher = new(Argon2Options.CheapForTests);

        string phc = hasher.Hash("correct horse");

        Assert.StartsWith("$argon2id$v=19$m=1024,t=1,p=1$", phc, StringComparison.Ordinal);
        Assert.True(hasher.Verify("correct horse", phc));
        Assert.False(hasher.Verify("wrong horse", phc));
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
    public void VerifyRefusesAHashThatAsksForMoreMemoryThanTheCeiling()
    {
        Argon2idPasswordHasher hasher = new(Argon2Options.CheapForTests);

        string phc = "$argon2id$v=19$m=999999999,t=1,p=1$c2FsdHNhbHRzYWx0c2E$aGFzaGhhc2hoYXNoaGFzaGhhc2hoYXNoaGFzaA";

        Assert.False(hasher.Verify("anything", phc));
    }
}
