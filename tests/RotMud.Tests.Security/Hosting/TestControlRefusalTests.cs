using System.Net;
using RotMud.Server.Configuration;
using RotMud.Server.Hosting;

namespace RotMud.Tests.Security;

/// <summary>
/// The four ways the test-control surface refuses a request: the flag, the environment, the
/// remote address, and the bearer token. Every refusal is a 404 in the endpoint filter.
/// </summary>
[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class TestControlRefusalTests
{
    [Fact]
    public void RefusesWhenTheSurfaceIsDisabled()
    {
        ServerOptions options = Options(enabled: false);

        Assert.False(TestControlEndpoints.IsAuthorized(options, true, IPAddress.Loopback, "Bearer secret"));
    }

    [Fact]
    public void RefusesOutsideDevelopment()
    {
        ServerOptions options = Options();

        Assert.False(TestControlEndpoints.IsAuthorized(options, isDevelopment: false, IPAddress.Loopback, "Bearer secret"));
    }

    [Fact]
    public void RefusesANonLoopbackOrMissingRemoteAddress()
    {
        ServerOptions options = Options();

        Assert.False(TestControlEndpoints.IsAuthorized(options, true, IPAddress.Parse("203.0.113.10"), "Bearer secret"));
        Assert.False(TestControlEndpoints.IsAuthorized(options, true, remoteAddress: null, "Bearer secret"));
    }

    [Fact]
    public void RefusesAWrongOrEmptyToken()
    {
        ServerOptions options = Options();

        Assert.False(TestControlEndpoints.IsAuthorized(options, true, IPAddress.Loopback, "Bearer wrong"));
        Assert.False(TestControlEndpoints.IsAuthorized(options, true, IPAddress.Loopback, "Bearer "));
        Assert.False(TestControlEndpoints.IsAuthorized(options, true, IPAddress.Loopback, authorization: default));
    }

    [Fact]
    public void AcceptsTheConfiguredLoopbackToken()
    {
        ServerOptions options = Options();

        Assert.True(TestControlEndpoints.IsAuthorized(options, true, IPAddress.Loopback, "Bearer secret"));
    }

    private static ServerOptions Options(bool enabled = true) =>
        new()
        {
            TestControl = new ServerTestControlOptions
            {
                Enabled = enabled,
                Token = "secret",
            },
        };
}
