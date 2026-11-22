using System.Net.WebSockets;

namespace RotMud.Server.Net;

/// <summary>
/// The socket operations one connection loop needs.
/// </summary>
/// <remarks>
/// A narrow seam over <see cref="WebSocket"/> so frame assembly, the line limit, the control
/// frames, the drain timeouts, and the close handshake can run against a scripted socket in a
/// test. Production wraps the accepted <see cref="WebSocket"/> in
/// <see cref="WebSocketClientSocket"/>.
/// </remarks>
public interface IClientSocket
{
    /// <summary>Current socket state, used to decide whether a close may be attempted.</summary>
    WebSocketState State { get; }

    /// <summary>Receives one fragment.</summary>
    /// <param name="buffer">Destination buffer.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The fragment, including its message type and end-of-message flag.</returns>
    ValueTask<ValueWebSocketReceiveResult> ReceiveAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken);

    /// <summary>Sends one whole message.</summary>
    /// <param name="buffer">Payload.</param>
    /// <param name="messageType">Text or binary.</param>
    /// <param name="endOfMessage">Whether this is the last fragment.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the payload is handed to the transport.</returns>
    ValueTask SendAsync(
        ReadOnlyMemory<byte> buffer,
        WebSocketMessageType messageType,
        bool endOfMessage,
        CancellationToken cancellationToken);

    /// <summary>Starts the close handshake.</summary>
    /// <param name="status">Close code.</param>
    /// <param name="description">Optional description.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the close frame is sent.</returns>
    ValueTask CloseOutputAsync(
        WebSocketCloseStatus status,
        string? description,
        CancellationToken cancellationToken);
}

/// <summary>The production adapter over an accepted <see cref="WebSocket"/>.</summary>
public sealed class WebSocketClientSocket : IClientSocket
{
    private readonly WebSocket _socket;

    /// <summary>Wraps one accepted socket.</summary>
    /// <param name="socket">Accepted WebSocket.</param>
    /// <exception cref="ArgumentNullException"><paramref name="socket"/> is null.</exception>
    public WebSocketClientSocket(WebSocket socket)
    {
        ArgumentNullException.ThrowIfNull(socket);

        _socket = socket;
    }

    /// <inheritdoc/>
    public WebSocketState State => _socket.State;

    /// <inheritdoc/>
    public ValueTask<ValueWebSocketReceiveResult> ReceiveAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken) =>
        _socket.ReceiveAsync(buffer, cancellationToken);

    /// <inheritdoc/>
    public ValueTask SendAsync(
        ReadOnlyMemory<byte> buffer,
        WebSocketMessageType messageType,
        bool endOfMessage,
        CancellationToken cancellationToken) =>
        _socket.SendAsync(buffer, messageType, endOfMessage, cancellationToken);

    /// <inheritdoc/>
    public ValueTask CloseOutputAsync(
        WebSocketCloseStatus status,
        string? description,
        CancellationToken cancellationToken) =>
        new(_socket.CloseOutputAsync(status, description, cancellationToken));
}
