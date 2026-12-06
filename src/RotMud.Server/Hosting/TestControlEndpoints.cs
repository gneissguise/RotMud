using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RotMud.Core.Domain;
using RotMud.Core.Resets;
using RotMud.Server.Configuration;
using RotMud.Server.Net;

namespace RotMud.Server.Hosting;

/// <summary>The body <c>GET /test/state</c> and <c>POST /test/reset</c> answer.</summary>
/// <param name="Areas">Loaded areas.</param>
/// <param name="Rooms">Rooms in the world.</param>
/// <param name="Characters">Live characters, mobiles included.</param>
/// <param name="Objects">Live objects.</param>
/// <param name="Sessions">Registered connections.</param>
public sealed record TestControlState(int Areas, int Rooms, int Characters, int Objects, int Sessions);

/// <summary>Source-generated JSON for the test-control responses, so the service never reflects.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TestControlState))]
internal sealed partial class TestControlJsonContext : JsonSerializerContext;

/// <summary>
/// The gated test-control routes <c>GET /test/state</c>, <c>POST /test/reset</c>, and
/// <c>POST /test/seed/rng</c>.
/// </summary>
/// <remarks>
/// <para>
/// The surface is for the throwaway k6 host, never a deployment. It is mapped only when
/// <c>RotMud:TestControl:Enabled</c> is true, and the filter refuses unless the host is
/// Development, the remote address is loopback, and the bearer token matches with
/// <see cref="CryptographicOperations.FixedTimeEquals"/>. Every refusal is a 404, so a caller
/// cannot tell a disabled surface from a wrong token.
/// </para>
/// <para>
/// State and reset work is posted to <see cref="MudWorld.EnqueueAction"/> and completed through a
/// task source with a clock deadline, because the live world belongs to the pulse thread. Reset
/// removes every live character and object, reseeds the gameplay generator, and repopulates the
/// areas, because the area reset adds missing instances rather than replacing existing ones.
/// </para>
/// </remarks>
public static class TestControlEndpoints
{
    private const string BearerPrefix = "Bearer ";
    private const int ResetSeed = 0;

    private static readonly TimeSpan CompletionDeadline = TimeSpan.FromSeconds(5);

    /// <summary>Maps the gated test-control route group.</summary>
    /// <param name="endpoints">Endpoint builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapTestControl(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        RouteGroupBuilder group = endpoints.MapGroup("/test");
        group.AddEndpointFilter(AuthorizeAsync);
        group.MapGet("/state", StateAsync);
        group.MapPost("/reset", ResetAsync);
        group.MapPost("/seed/rng", SeedAsync);
        return endpoints;
    }

    /// <summary>
    /// Whether one request may use the test-control surface: enabled, Development, loopback, and
    /// a constant-time bearer-token match.
    /// </summary>
    /// <param name="options">Server options, including the test-control settings.</param>
    /// <param name="isDevelopment">Whether the host environment is Development.</param>
    /// <param name="remoteAddress">Remote address of the request.</param>
    /// <param name="authorization">Authorization header value.</param>
    /// <returns><see langword="true"/> only when every condition holds.</returns>
    public static bool IsAuthorized(
        ServerOptions options,
        bool isDevelopment,
        IPAddress? remoteAddress,
        ReadOnlySpan<char> authorization)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.TestControl.Enabled
            || !isDevelopment
            || remoteAddress is null
            || !IPAddress.IsLoopback(remoteAddress)
            || string.IsNullOrEmpty(options.TestControl.Token)
            || !authorization.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        ReadOnlySpan<char> supplied = authorization[BearerPrefix.Length..];
        byte[] suppliedBytes = Encoding.UTF8.GetBytes(supplied.ToString());
        byte[] expectedBytes = Encoding.UTF8.GetBytes(options.TestControl.Token);

        return CryptographicOperations.FixedTimeEquals(suppliedBytes, expectedBytes);
    }

    /// <summary>Answers the live world counts.</summary>
    /// <param name="world">World to snapshot.</param>
    /// <param name="sessions">Session registry.</param>
    /// <param name="clock">Clock for the pulse deadline.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The counts, or a deadline status.</returns>
    public static async Task<IResult> StateAsync(
        MudWorld world,
        SessionRegistry sessions,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        try
        {
            TestControlState state = await OnPulseAsync(
                world,
                clock,
                () => Snapshot(world, sessions),
                cancellationToken).ConfigureAwait(false);

            return Results.Json(state, TestControlJsonContext.Default.TestControlState);
        }
        catch (TimeoutException)
        {
            return Results.StatusCode(StatusCodes.Status504GatewayTimeout);
        }
        catch (OperationCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status408RequestTimeout);
        }
    }

    /// <summary>Removes every live character and object, reseeds, and resets the areas.</summary>
    /// <param name="world">World to reset.</param>
    /// <param name="sessions">Session registry.</param>
    /// <param name="clock">Clock for the pulse deadline.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The counts after the reset, or a deadline status.</returns>
    public static async Task<IResult> ResetAsync(
        MudWorld world,
        SessionRegistry sessions,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        try
        {
            TestControlState state = await OnPulseAsync(
                world,
                clock,
                () => ResetWorld(world, sessions),
                cancellationToken).ConfigureAwait(false);

            return Results.Json(state, TestControlJsonContext.Default.TestControlState);
        }
        catch (TimeoutException)
        {
            return Results.StatusCode(StatusCodes.Status504GatewayTimeout);
        }
        catch (OperationCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status408RequestTimeout);
        }
        catch (Exception)
        {
            return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>Seeds the gameplay generator from a JSON body <c>{"seed":123}</c>.</summary>
    /// <param name="request">Request carrying the seed.</param>
    /// <param name="world">World whose generator is replaced.</param>
    /// <param name="clock">Clock for the pulse deadline.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>204 when the seed was applied, 400 for a malformed body, or a deadline status.</returns>
    public static async Task<IResult> SeedAsync(
        HttpRequest request,
        MudWorld world,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        int seed;

        try
        {
            using JsonDocument document = await JsonDocument.ParseAsync(
                request.Body,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            if (!document.RootElement.TryGetProperty("seed", out JsonElement value)
                || !value.TryGetInt32(out seed))
            {
                return Results.BadRequest();
            }
        }
        catch (JsonException)
        {
            return Results.BadRequest();
        }

        try
        {
            await OnPulseAsync(
                world,
                clock,
                () =>
                {
                    world.Generator = new Random(seed);
                    return true;
                },
                cancellationToken).ConfigureAwait(false);

            return Results.NoContent();
        }
        catch (TimeoutException)
        {
            return Results.StatusCode(StatusCodes.Status504GatewayTimeout);
        }
        catch (OperationCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status408RequestTimeout);
        }
    }

    private static async ValueTask<object?> AuthorizeAsync(
        EndpointFilterInvocationContext invocation,
        EndpointFilterDelegate next)
    {
        HttpContext context = invocation.HttpContext;
        ServerOptions options = context.RequestServices.GetRequiredService<ServerOptions>();
        IHostEnvironment environment = context.RequestServices.GetRequiredService<IHostEnvironment>();
        string authorization = context.Request.Headers.Authorization.ToString();

        if (!IsAuthorized(options, environment.IsDevelopment(), context.Connection.RemoteIpAddress, authorization))
        {
            return Results.NotFound();
        }

        return await next(invocation).ConfigureAwait(false);
    }

    private static TestControlState ResetWorld(MudWorld world, SessionRegistry sessions)
    {
        // A reset returns the world to its boot shape, so every live instance is released before
        // the areas repopulate. Leaving a mobile or room object behind would make reset_area add a
        // second copy: the C routine fills up to a limit, it does not replace what is there.
        for (int index = world.Characters.Count - 1; index >= 0; index--)
        {
            CharacterDeparture.LeaveWorld(world, world.Characters[index]);
        }

        for (int index = world.GameObjects.Count - 1; index >= 0; index--)
        {
            GameObject item = world.GameObjects[index];
            item.Detach();
            world.RemoveGameObject(item);
        }

        Random random = new(ResetSeed);
        world.Generator = random;

        foreach (Area area in world.Areas)
        {
            AreaReset.ResetArea(world, area, random);
        }

        return Snapshot(world, sessions);
    }

    private static TestControlState Snapshot(MudWorld world, SessionRegistry sessions) =>
        new(world.Areas.Count, world.Rooms.Count, world.Characters.Count, world.GameObjects.Count, sessions.Count);

    private static async Task<T> OnPulseAsync<T>(
        MudWorld world,
        TimeProvider clock,
        Func<T> action,
        CancellationToken cancellationToken)
    {
        TaskCompletionSource<T> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        world.EnqueueAction(() =>
        {
            try
            {
                completion.TrySetResult(action());
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        return await completion.Task
            .WaitAsync(CompletionDeadline, clock, cancellationToken)
            .ConfigureAwait(false);
    }
}
