using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using RotMud.Server.Configuration;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Persistence;

namespace RotMud.Server.Hosting;

/// <summary>The body <c>GET /healthz</c> answers.</summary>
/// <param name="Status">Always <c>ok</c> when the handler ran.</param>
/// <param name="Areas">Areas in the last loop snapshot.</param>
/// <param name="Rooms">Rooms in the last loop snapshot.</param>
/// <param name="Characters">Characters in play in the last loop snapshot.</param>
/// <param name="Connections">Registered connections in the last loop snapshot.</param>
/// <param name="StoredCharacters">Rows in the character store.</param>
public sealed record HealthSnapshot(
    string Status,
    int Areas,
    int Rooms,
    int Characters,
    int Connections,
    int StoredCharacters)
{
    /// <summary>Builds a snapshot from the loop counts and a store count.</summary>
    /// <param name="metrics">Counts published by the pulse loop.</param>
    /// <param name="storedCharacters">Rows the character store counted.</param>
    /// <returns>The response body.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="metrics"/> is null.</exception>
    public static HealthSnapshot From(ServerMetrics metrics, int storedCharacters)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        return new HealthSnapshot(
            "ok",
            metrics.Areas,
            metrics.Rooms,
            metrics.Characters,
            metrics.Connections,
            storedCharacters);
    }
}

/// <summary>
/// The HTTP pipeline and the routes the host serves beside the WebSocket.
/// </summary>
/// <remarks>
/// Extracted from the top-level program so the health route has a named handler and can be called
/// from a test with a metrics snapshot and a temporary store.
/// </remarks>
public static class ServerEndpoints
{
    /// <summary>Adds the middleware and routes the server serves.</summary>
    /// <param name="app">Built application.</param>
    /// <returns>The same application, for chaining.</returns>
    public static WebApplication MapRotMud(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // First, so the scheme and the remote address the upgrade reads are the proxy's report
        // rather than the loopback peer's own address.
        app.UseForwardedHeaders(ForwardedHeadersPolicy());

        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = WebConstants.PingInterval });

        // The browser client ships under content/ with the rest of the inputs. The host's default
        // web root is a wwwroot beside the executable, and .NET 11 rejects a late UseWebRoot call,
        // so the files are served through an explicit provider resolved like every other path.
        string root = ContentPaths.LocateRepositoryRoot(app.Environment.ContentRootPath);
        string webRoot = Path.Combine(root, "content", "wwwroot");

        if (Directory.Exists(webRoot))
        {
            PhysicalFileProvider files = new(webRoot);
            app.Lifetime.ApplicationStopped.Register(files.Dispose);

            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
            app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
        }
        app.MapRotMudWebSocket();
        app.MapHealth();

        ServerOptions options = app.Services.GetRequiredService<ServerOptions>();

        if (options.MetricsEnabled)
        {
            app.MapMetrics();
        }

        if (options.TestControl.Enabled)
        {
            app.MapTestControl();
        }

        return app;
    }

    /// <summary>
    /// The forwarded headers a reverse proxy on this host may set: the client address and scheme.
    /// </summary>
    /// <remarks>
    /// The known networks default to the loopback ranges, so a proxy on the same host is believed
    /// and a header sent straight to a public listener is not. The limit is one hop, because nginx
    /// appends the address it saw; a chain the client typed stays to the left of that entry. The
    /// host is not taken from <c>X-Forwarded-Host</c>, because the proxy already forwards the
    /// <c>Host</c> header the listener validates.
    /// </remarks>
    /// <returns>Options for <c>UseForwardedHeaders</c>.</returns>
    public static ForwardedHeadersOptions ForwardedHeadersPolicy()
    {
        return new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1,
        };
    }

    /// <summary>Maps the Prometheus scraping endpoint, <c>GET /metrics</c>.</summary>
    /// <param name="endpoints">Endpoint builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapMetrics(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapPrometheusScrapingEndpoint();
        return endpoints;
    }

    /// <summary>Maps the health check.</summary>
    /// <param name="endpoints">Endpoint builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapGet("/healthz", HealthAsync);
        return endpoints;
    }

    /// <summary>Answers the health check.</summary>
    /// <param name="metrics">Counts published by the pulse loop.</param>
    /// <param name="characters">Character store.</param>
    /// <returns>The JSON body.</returns>
    public static async Task<IResult> HealthAsync(ServerMetrics metrics, CharacterRepository characters)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(characters);

        // Read from the loop's own snapshot: the live lists belong to the pulse thread and a
        // request thread must not walk them, even to count.
        return Results.Json(
            HealthSnapshot.From(metrics, await characters.CountAsync()),
            HealthJsonContext.Default.HealthSnapshot);
    }
}
