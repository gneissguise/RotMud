using RotMud.Server.Security;

namespace RotMud.Tests.Security;

/// <summary>
/// The stored hash is a PHC string, which means it is data read back out of a row rather than a
/// value this process produced. Every case here feeds it something a row could hold.
/// </summary>
/// <remarks>
/// <para>
/// The three costs are the attack: a row that asks for 4 GiB of memory, a million iterations, or a
/// thousand lanes would turn one login into a denial of service, so each ceiling is refused rather
/// than attempted, and refused as a failed verification rather than an exception the login path
/// would have to catch.
/// </para>
/// <para>
/// The rest is the grammar. The header names the algorithm and the version, the three parameters
/// are positional-free but all required, and both fields are base64, so a foreign algorithm, a
/// future version, a missing parameter, and a truncated string all fail the same way.
/// </para>
/// </remarks>
[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class PhcParsingTests
{
    private static readonly Argon2idPasswordHasher Hasher = new(Argon2Options.CheapForTests);

    private static string Salt => Convert.ToBase64String(new byte[Argon2idPasswordHasher.SaltLength]);

    private static string Digest => Convert.ToBase64String(new byte[Argon2idPasswordHasher.HashLength]);

    [Fact]
    public void HashProducesAnArgon2idPhcString()
    {
        Argon2idPasswordHasher hasher = new();

        string hash = hasher.Hash("hunter2");

        // $argon2id$v=19$m=<kib>,t=<iterations>,p=<lanes>$<salt>$<hash>
        Assert.StartsWith("$argon2id$v=19$m=65536,t=3,p=2$", hash, StringComparison.Ordinal);
        Assert.Equal(6, hash.Split('$').Length);
    }

    [Fact]
    public void ParametersMayAppearInAnyOrder()
    {
        string[] fields = Hasher.Hash("hunter2").Split('$');

        // The parser reads each parameter by its own prefix, so the order a foreign writer chose is
        // not a reason to refuse an otherwise well formed row. The salt and the digest are the ones
        // the hasher just produced, so a true answer is the parse working rather than a coincidence.
        string reordered = $"$argon2id$v=19$p=1,t=1,m=1024${fields[4]}${fields[5]}";

        Assert.True(Hasher.Verify("hunter2", reordered));
    }

    [Fact]
    public void TheMemoryCeilingIsRefused()
    {
        string phc = $"$argon2id$v=19$m={Argon2idPasswordHasher.MaximumMemoryKibibytes + 1},t=1,p=1${Salt}${Digest}";

        Assert.False(Hasher.Verify("hunter2", phc));
    }

    [Fact]
    public void TheIterationCeilingIsRefused()
    {
        string phc = $"$argon2id$v=19$m=1024,t={Argon2idPasswordHasher.MaximumIterations + 1},p=1${Salt}${Digest}";

        Assert.False(Hasher.Verify("hunter2", phc));
    }

    [Fact]
    public void TheParallelismCeilingIsRefused()
    {
        string phc = $"$argon2id$v=19$m=1024,t=1,p={Argon2idPasswordHasher.MaximumParallelism + 1}${Salt}${Digest}";

        Assert.False(Hasher.Verify("hunter2", phc));
    }

    [Fact]
    public void AForeignAlgorithmIsRefused()
    {
        Assert.False(Hasher.Verify("hunter2", $"$argon2i$v=19$m=1024,t=1,p=1${Salt}${Digest}"));
        Assert.False(Hasher.Verify("hunter2", $"$argon2d$v=19$m=1024,t=1,p=1${Salt}${Digest}"));
        Assert.False(Hasher.Verify("hunter2", $"$bcrypt$v=19$m=1024,t=1,p=1${Salt}${Digest}"));
    }

    [Theory]
    [InlineData("v=16")]
    [InlineData("v=20")]
    [InlineData("v=19x")]
    public void AnotherVersionIsRefused(string version)
    {
        Assert.False(Hasher.Verify("hunter2", $"$argon2id${version}$m=1024,t=1,p=1${Salt}${Digest}"));
    }

    [Theory]
    [InlineData("t=1,p=1")]
    [InlineData("m=1024,p=1")]
    [InlineData("m=1024,t=1")]
    [InlineData("")]
    public void AMissingParameterIsRefused(string parameters)
    {
        Assert.False(Hasher.Verify("hunter2", $"$argon2id$v=19${parameters}${Salt}${Digest}"));
    }

    [Fact]
    public void ANonBase64FieldIsRefused()
    {
        Assert.False(Hasher.Verify("hunter2", $"$argon2id$v=19$m=1024,t=1,p=1$not-base64${Digest}"));
        Assert.False(Hasher.Verify("hunter2", $"$argon2id$v=19$m=1024,t=1,p=1${Salt}$not-base64"));
    }

    [Fact]
    public void ATruncatedStringIsRefused()
    {
        string hash = Hasher.Hash("hunter2");

        Assert.False(Hasher.Verify("hunter2", hash.AsSpan(0, hash.Length - 4)));
        Assert.False(Hasher.Verify("hunter2", hash.AsSpan(0, hash.Length - 1)));
        Assert.False(Hasher.Verify("hunter2", hash.AsSpan(1)));
    }

    [Fact]
    public void AnEmptyOrPlainStringIsRefused()
    {
        Assert.False(Hasher.Verify("hunter2", ""));
        Assert.False(Hasher.Verify("hunter2", "hunter2"));
        Assert.False(Hasher.Verify("hunter2", "$argon2id$v=19$m=0,t=0,p=0$c2FsdA==$aGFzaA=="));
    }
}
