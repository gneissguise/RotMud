namespace RotMud.Server.Net;

/// <summary>
/// Wire protocol limits and constants from <c>docs/protocol/websocket.md</c>.
/// </summary>
public static class WebConstants
{
    /// <summary>Endpoint the browser terminal upgrades on.</summary>
    public const string EndpointPath = "/ws";

    /// <summary>Protocol version advertised by <c>server.hello</c>.</summary>
    public const int ProtocolVersion = 1;

    /// <summary>Largest accepted text or binary frame, in bytes.</summary>
    public const int MaxFrameBytes = 8 * 1024;

    /// <summary>Largest accepted binary control frame, in bytes.</summary>
    public const int MaxControlBytes = 4 * 1024;

    /// <summary>Largest number of lines accepted in one text frame.</summary>
    public const int MaxLinesPerFrame = 64;

    /// <summary>Outbound backlog that marks a connection as a slow consumer.</summary>
    public const int MaxOutboundBacklogBytes = 1024 * 1024;

    /// <summary>How long a frame may be left unhandled before the transport warns.</summary>
    public static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(30);

    /// <summary>Idle period after which a connection is closed with <see cref="WebSocketCloseCode.Idle"/>.</summary>
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(90);
}

/// <summary>
/// Close codes used by the transport. Codes in the 4000 range are
/// application defined.
/// </summary>
public static class WebSocketCloseCode
{
    /// <summary>Normal closure.</summary>
    public const int Normal = 1000;

    /// <summary>Server going away.</summary>
    public const int GoingAway = 1001;

    /// <summary>Invalid UTF-8 or a NUL byte in a text frame.</summary>
    public const int InvalidPayload = 1007;

    /// <summary>Policy violation: too many lines or an oversized control message.</summary>
    public const int PolicyViolation = 1008;

    /// <summary>Internal server error.</summary>
    public const int InternalError = 1011;

    /// <summary>Idle timeout.</summary>
    public const int Idle = 4000;

    /// <summary>Protocol violation, such as an unsupported version.</summary>
    public const int ProtocolViolation = 4001;

    /// <summary>Slow consumer: outbound backlog exceeded the limit.</summary>
    public const int SlowConsumer = 4002;

    /// <summary>Origin header rejected by the allowlist.</summary>
    public const int OriginRejected = 4003;

    /// <summary>Session replaced: the same character connected from elsewhere.</summary>
    public const int Replaced = 4004;
}
