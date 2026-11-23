using RotMud.Server.Security;

namespace RotMud.Tests.Security;

[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class PasswordHasherTests
{
    [Fact]
    public void Hash_ProducesAnArgon2idPhcString()
    {
        Argon2idPasswordHasher hasher = new();

        string hash = hasher.Hash("hunter2");

        Assert.StartsWith("$argon2id$v=19$m=65536,t=3,p=2$", hash, StringComparison.Ordinal);
        Assert.Equal(6, hash.Split('$').Length);
    }

    [Fact]
    public void Verify_RefusesAPhcStringThatAsksForMoreMemoryThanTheCeiling()
    {
        Argon2idPasswordHasher hasher = new();
        string salt = Convert.ToBase64String(new byte[Argon2idPasswordHasher.SaltLength]);
        string digest = Convert.ToBase64String(new byte[Argon2idPasswordHasher.HashLength]);
        string phc = $"$argon2id$v=19$m={Argon2idPasswordHasher.MaximumMemoryKibibytes + 1},t=3,p=2${salt}${digest}";

        // A stored row is data like any other: an absurd cost has to be refused, not attempted.
        Assert.False(hasher.Verify("hunter2", phc));
    }

    [Fact]
    public void Verify_AcceptsTheOriginalPassword()
    {
        Argon2idPasswordHasher hasher = new();

        string hash = hasher.Hash("correct horse battery staple");

        Assert.True(hasher.Verify("correct horse battery staple", hash));
    }

    [Fact]
    public void Verify_RejectsAWrongPassword()
    {
        Argon2idPasswordHasher hasher = new();

        string hash = hasher.Hash("hunter2");

        Assert.False(hasher.Verify("hunter3", hash));
        Assert.False(hasher.Verify("", hash));
        Assert.False(hasher.Verify("hunter2 ", hash));
    }

    [Fact]
    public void Hash_UsesAFreshSaltEveryTime()
    {
        Argon2idPasswordHasher hasher = new();

        Assert.NotEqual(hasher.Hash("hunter2"), hasher.Hash("hunter2"));
    }

    [Fact]
    public void Hash_RejectsAnEmptyPassword()
    {
        Argon2idPasswordHasher hasher = new();

        Assert.Throws<ArgumentException>(() => hasher.Hash(""));
    }

    [Fact]
    public void Verify_RejectsAForeignOrMalformedHash()
    {
        Argon2idPasswordHasher hasher = new();

        Assert.False(hasher.Verify("hunter2", ""));
        Assert.False(hasher.Verify("hunter2", "hunter2"));
        Assert.False(hasher.Verify("hunter2", "$argon2i$v=19$m=65536,t=3,p=2$c2FsdA==$aGFzaA=="));
        Assert.False(hasher.Verify("hunter2", "$argon2id$v=19$m=0,t=0,p=0$c2FsdA==$aGFzaA=="));
        Assert.False(hasher.Verify("hunter2", "$argon2id$v=19$m=65536,t=3,p=2$not-base64$also-bad"));
    }

    [Fact]
    public void Verify_RejectsATruncatedHash()
    {
        Argon2idPasswordHasher hasher = new();
        string hash = hasher.Hash("hunter2");
        string truncated = hash[..^4];

        Assert.False(hasher.Verify("hunter2", truncated));
    }

    [Fact]
    public void Hash_HandlesNonAsciiPasswords()
    {
        Argon2idPasswordHasher hasher = new();

        string hash = hasher.Hash("pässwörd-ünicode-日本語");

        Assert.True(hasher.Verify("pässwörd-ünicode-日本語", hash));
        Assert.False(hasher.Verify("passwörd-ünicode-日本語", hash));
    }
}
