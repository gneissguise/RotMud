using System.Collections.Concurrent;

namespace RotMud.Server.Net;

/// <summary>
/// Maps a <see cref="ConnectionChannel"/> back to its <see cref="DescriptorData"/>.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="GameLoop"/> takes its dispatcher and flush hooks as
/// <see cref="ConnectionChannel"/> delegates, so this table is the bridge
/// between the transport's session object and the loop's connection list.
/// </para>
/// <para>
/// Registration and removal are thread safe because the accept loop and the
/// pulse loop both touch the table. Membership in
/// <see cref="GameLoop.Connections"/> is still changed only from the pulse
/// thread, through <c>MudWorld.EnqueueAction</c>.
/// </para>
/// </remarks>
public sealed class SessionRegistry
{
    private readonly ConcurrentDictionary<ConnectionChannel, DescriptorData> _sessions = new();
    private long _lastId;

    /// <summary>Number of registered sessions.</summary>
    public int Count => _sessions.Count;

    /// <summary>Allocates the next monotonic connection id.</summary>
    /// <returns>A new id.</returns>
    public long NextId() => Interlocked.Increment(ref _lastId);

    /// <summary>Registers a session.</summary>
    /// <param name="session">Session to register.</param>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public void Add(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _sessions[session.Channel] = session;
    }

    /// <summary>Looks up the session for a connection.</summary>
    /// <param name="channel">Connection to find.</param>
    /// <param name="session">The session, or null when the connection is not registered.</param>
    /// <returns>Whether the connection was registered.</returns>
    public bool TryGet(ConnectionChannel channel, out DescriptorData session) =>
        _sessions.TryGetValue(channel, out session!);

    /// <summary>Removes a session.</summary>
    /// <param name="channel">Connection to remove.</param>
    /// <param name="session">The removed session, or null when it was not registered.</param>
    /// <returns>Whether a session was removed.</returns>
    public bool Remove(ConnectionChannel channel, out DescriptorData? session) =>
        _sessions.Remove(channel, out session);
}
