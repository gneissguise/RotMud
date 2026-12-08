using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using RotMud.Server.Hosting;

namespace RotMud.Tests.Integration;

/// <summary>
/// The forwarded-header policy: a loopback proxy's word is trusted, and nobody else's is.
/// </summary>
/// <remarks>
/// The middleware rewrites the connection and the request in place, so the pipeline's last
/// delegate is the observation point. The untrusted case is the one that matters: a header a
/// caller can choose must not be able to move the address a ban is matched against.
/// </remarks>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class ForwardedHeadersTests
{
    [Fact]
    public async Task TheLoopbackProxySuppliesTheClientAddressAndScheme()
    {
        ForwardedHeadersOutcome outcome = await RunAsync(
            IPAddress.Loopback,
            forwardedFor: "203.0.113.7",
            forwardedProto: "https");

        Assert.Equal(IPAddress.Parse("203.0.113.7"), outcome.RemoteAddress);
        Assert.Equal("https", outcome.Scheme);
    }

    [Fact]
    public async Task TheRightmostForwardedEntryWinsOverOneTheClientSupplied()
    {
        // nginx appends the address it saw, so a chain typed by the client stays to its left.
        ForwardedHeadersOutcome outcome = await RunAsync(
            IPAddress.Loopback,
            forwardedFor: "198.51.100.9, 203.0.113.7",
            forwardedProto: "http, https");

        Assert.Equal(IPAddress.Parse("203.0.113.7"), outcome.RemoteAddress);
        Assert.Equal("https", outcome.Scheme);
    }

    [Fact]
    public async Task APeerThatIsNotTheProxyCannotChangeTheAddressOrScheme()
    {
        IPAddress peer = IPAddress.Parse("198.51.100.20");

        ForwardedHeadersOutcome outcome = await RunAsync(
            peer,
            forwardedFor: "203.0.113.7",
            forwardedProto: "https");

        Assert.Equal(peer, outcome.RemoteAddress);
        Assert.Equal("http", outcome.Scheme);
    }

    [Fact]
    public async Task ARequestWithNoForwardedHeadersIsUnchanged()
    {
        ForwardedHeadersOutcome outcome = await RunAsync(
            IPAddress.Loopback,
            forwardedFor: null,
            forwardedProto: null);

        Assert.Equal(IPAddress.Loopback, outcome.RemoteAddress);
        Assert.Equal("http", outcome.Scheme);
    }

    private static async Task<ForwardedHeadersOutcome> RunAsync(
        IPAddress peer,
        string? forwardedFor,
        string? forwardedProto)
    {
        using ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddOptions()
            .BuildServiceProvider();

        ApplicationBuilder builder = new(services);
        builder.UseForwardedHeaders(ServerEndpoints.ForwardedHeadersPolicy());

        RequestDelegate pipeline = builder.Build();

        DefaultHttpContext context = new() { RequestServices = services };
        context.Connection.RemoteIpAddress = peer;
        context.Request.Scheme = "http";

        if (forwardedFor is not null)
        {
            context.Request.Headers["X-Forwarded-For"] = forwardedFor;
        }

        if (forwardedProto is not null)
        {
            context.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
        }

        await pipeline(context);

        return new ForwardedHeadersOutcome(context.Connection.RemoteIpAddress, context.Request.Scheme);
    }

    private readonly record struct ForwardedHeadersOutcome(IPAddress? RemoteAddress, string Scheme);
}
