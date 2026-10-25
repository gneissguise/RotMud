namespace RotMud.Server.Net;

/// <summary>Recognised client control messages.</summary>
public enum ClientControlKind
{
    /// <summary>A type the server does not handle. Ignored per the protocol contract.</summary>
    Unknown = 0,

    /// <summary><c>client.hello</c>, declaring protocol version and client name.</summary>
    Hello = 1,

    /// <summary><c>client.resize</c>, reporting the terminal size.</summary>
    Resize = 2,

    /// <summary><c>client.pong</c>, the heartbeat reply.</summary>
    Pong = 3,
}

/// <summary>One decoded client control message.</summary>
/// <param name="Kind">Message type.</param>
/// <param name="Protocol">Declared protocol version, for <see cref="ClientControlKind.Hello"/>.</param>
/// <param name="ClientName">Declared client name, for <see cref="ClientControlKind.Hello"/>.</param>
/// <param name="Columns">Terminal columns, for <see cref="ClientControlKind.Resize"/>.</param>
/// <param name="Rows">Terminal rows, for <see cref="ClientControlKind.Resize"/>.</param>
/// <param name="Nonce">Heartbeat nonce, for <see cref="ClientControlKind.Pong"/>.</param>
public readonly record struct ClientControlMessage(
    ClientControlKind Kind,
    int Protocol,
    string? ClientName,
    int Columns,
    int Rows,
    long Nonce);

/// <summary>Outcome of parsing a binary control frame.</summary>
public enum ControlReadResult
{
    /// <summary>The frame parsed. The type may still be unknown.</summary>
    Ok = 0,

    /// <summary>The frame was not a valid single JSON object, or repeated a field.</summary>
    Malformed = 1,

    /// <summary>The frame exceeded <see cref="WebConstants.MaxControlBytes"/>.</summary>
    TooLarge = 2,
}
