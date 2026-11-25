using Microsoft.AspNetCore.Http;
using RotMud.Server.Configuration;
using RotMud.Server.Net;

namespace RotMud.Tests.Security;

/// <summary>
/// The origin decision for a WebSocket upgrade, branch by branch.
/// </summary>
[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class OriginPolicyTests
{
    [Fact]
    public void NoOriginHeaderIsAcceptedForANonBrowserClient()
    {
        Assert.True(OriginPolicy.IsAllowed(null, "https", "game.test", []));
        Assert.True(OriginPolicy.IsAllowed("", "https", "game.test", ["https://other.test"]));
    }

    [Theory]
    [InlineData("https", "game.test", "https://game.test", true)]
    [InlineData("https", "game.test", "HTTPS://GAME.TEST", true)]
    [InlineData("https", "game.test:443", "https://game.test", false)]
    [InlineData("http", "game.test", "https://game.test", false)]
    [InlineData("https", "game.test", "https://game.test/", false)]
    [InlineData("https", "game.test", "https://elsewhere.test", false)]
    public void AnEmptyAllowlistAcceptsOnlyTheRequestOrigin(
        string scheme,
        string host,
        string origin,
        bool expected)
    {
        Assert.Equal(expected, OriginPolicy.IsAllowed(origin, scheme, host, []));
    }

    [Theory]
    [InlineData("https://one.test", true)]
    [InlineData("HTTPS://ONE.TEST", true)]
    [InlineData("https://two.test", true)]
    [InlineData("https://three.test", false)]
    [InlineData("https://one.test/", false)]
    public void AConfiguredAllowlistIsAnExactCaseInsensitiveMatch(string origin, bool expected)
    {
        string[] allowed = ["https://one.test", "https://two.test"];

        Assert.Equal(expected, OriginPolicy.IsAllowed(origin, "https", "game.test", allowed));
    }

    [Fact]
    public void TheRequestOverloadReadsTheHeaderAndTheAllowlist()
    {
        DefaultHttpContext context = new();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("game.test");
        context.Request.Headers.Origin = "https://evil.test";

        ServerOptions options = new() { AllowedOrigins = ["https://good.test"] };

        Assert.False(OriginPolicy.IsAllowed(context.Request, options));

        options.AllowedOrigins = ["https://evil.test"];
        Assert.True(OriginPolicy.IsAllowed(context.Request, options));
    }
}
