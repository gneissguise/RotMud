using System.Text;
using RotMud.Server.Security;

namespace RotMud.Tests.Security;

[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class TokenComparerTests
{
    [Fact]
    public void Equals_AcceptsIdenticalBytes()
    {
        byte[] value = Encoding.UTF8.GetBytes("token-value");

        Assert.True(TokenComparer.Equals(value, value));
    }

    [Fact]
    public void Equals_RejectsDifferentBytes()
    {
        Assert.False(TokenComparer.Equals(
            Encoding.UTF8.GetBytes("token-value"),
            Encoding.UTF8.GetBytes("token-valuf")));
    }

    [Fact]
    public void Equals_RejectsADifferentLength()
    {
        Assert.False(TokenComparer.Equals(
            Encoding.UTF8.GetBytes("token"),
            Encoding.UTF8.GetBytes("token-value")));
    }

    [Fact]
    public void Equals_ComparesTextSecrets()
    {
        Assert.True(TokenComparer.Equals("shared-secret".AsSpan(), "shared-secret".AsSpan()));
        Assert.False(TokenComparer.Equals("shared-secret".AsSpan(), "shared-secreT".AsSpan()));
        Assert.False(TokenComparer.Equals("shared-secret".AsSpan(), "shared".AsSpan()));
    }

    [Fact]
    public void Equals_TreatsEmptyInputsAsEqual()
    {
        Assert.True(TokenComparer.Equals(ReadOnlySpan<byte>.Empty, ReadOnlySpan<byte>.Empty));
    }
}
