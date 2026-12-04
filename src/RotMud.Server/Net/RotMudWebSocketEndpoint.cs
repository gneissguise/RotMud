using System.Net.WebSockets;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Configuration;
using RotMud.Server.Diagnostics;
using RotMud.Server.Loop;
using RotMud.Server.Persistence;

namespace RotMud.Server.Net;

/// <summary>
/// The <c>/ws</c> endpoint: origin check, ban check, session creation, and the hand-off to the
/// connection loop.
/// </summary>
/// <remarks>
/// <para>
/// The endpoint decides whether a socket may become a session and, if it may, creates the
/// descriptor and posts the pulse-thread registration. Everything after that, frame assembly,
/// the line and frame limits, the control frames, the send loop, the drain timeouts, and the
/// close handshake, lives in <see cref="SessionConnectionLoop"/> over an
/// <see cref="IClientSocket"/>, so a test can drive it without a port.
/// </para>
/// </remarks>
public static class RotMudWebSocketEndpoint
{
    private const string LogCategory = "RotMud.Server.Net";

    /// <summary>Maps the WebSocket endpoint.</summary>
    /// <param name="endpoints">Application endpoint builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static IEndpointRouteBuilder MapRotMudWebSocket(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.Map(WebConstants.EndpointPath, HandleAsync);
        return endpoints;
    }

    private static async Task HandleAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        IServiceProvider services = context.RequestServices;
        ServerOptions options = services.GetRequiredService<ServerOptions>();
        SessionRegistry registry = services.GetRequiredService<SessionRegistry>();
        LoginFlow login = services.GetRequiredService<LoginFlow>();
        GameLoop loop = services.GetRequiredService<GameLoop>();
        TimeProvider clock = services.GetRequiredService<TimeProvider>();
        RotMudTelemetry telemetry = services.GetRequiredService<RotMudTelemetry>();
        ILogger logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(LogCategory);

        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();

        if (!OriginPolicy.IsAllowed(context.Request, options))
        {
            await CloseAsync(socket, WebSocketCloseCode.OriginRejected);
            return;
        }

        string remote = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        BanStore bans = services.GetRequiredService<BanStore>();
        CharacterSaver saver = services.GetRequiredService<CharacterSaver>();

        if (bans.Current.Matches(remote, BanFlags.All))
        {
            // check_ban(dnew->host, BAN_ALL) drops the connection before a descriptor exists.
            await CloseAsync(socket, WebSocketCloseCode.PolicyViolation);
            return;
        }

        ConnectionChannel channel = new();
        OutboundBuffer output = new();
        DescriptorData session = new(registry.NextId(), channel, output, remote);
        ICommandSink sink = services.GetRequiredService<ICommandSink>();
        session.MarkActivity(clock.GetUtcNow());

        registry.Add(session);

        MudWorld world = loop.World;
        world.EnqueueAction(() =>
        {
            loop.AddConnection(channel);
            login.Begin(session);
        });

        logger.LogInformation(
            "Connection {ConnectionId} opened from {RemoteAddress}.",
            session.Id,
            session.RemoteAddress);

        SessionConnectionLoop connection = new(
            new WebSocketClientSocket(socket),
            world,
            sink,
            session,
            channel,
            clock,
            registry,
            loop,
            saver,
            logger,
            telemetry: telemetry);

        await connection.RunAsync(context.RequestAborted);
    }

    private static async Task CloseAsync(WebSocket socket, int closeCode)
    {
        if (socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }

        int code = closeCode == 0 ? WebSocketCloseCode.Normal : closeCode;

        try
        {
            // A peer that keeps the TCP connection open but never answers the close would
            // otherwise hold this request, and therefore Kestrel's graceful stop, open.
            using CancellationTokenSource closing =
                new(SessionConnectionTimeouts.Default.CloseHandshake);

            await socket.CloseOutputAsync((WebSocketCloseStatus)code, null, closing.Token);
        }
        catch (WebSocketException)
        {
        }
        catch (OperationCanceledException)
        {
        }
    }
}
