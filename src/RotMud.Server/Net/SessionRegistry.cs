using System.Collections.Concurrent;
using RotMud.Core.Domain;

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
    private readonly ConcurrentDictionary<long, DescriptorData> _sessionsByCharacter = new();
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

    /// <summary>Asks every open session to close with a close code. Safe from any thread.</summary>
    /// <param name="closeCode">One of the <see cref="WebSocketCloseCode"/> values.</param>
    /// <returns>The number of sessions that were still open and are now closing.</returns>
    /// <remarks>
    /// Called when the host begins shutting down. An upgraded WebSocket is an in-flight Kestrel
    /// request for the life of the connection, and a graceful stop waits for in-flight requests,
    /// so a socket nobody closes keeps the host inside that wait until the shutdown timeout
    /// expires.
    /// </remarks>
    public int CloseAll(int closeCode)
    {
        int closing = 0;

        foreach (DescriptorData session in _sessions.Values)
        {
            if (session.IsClosed)
            {
                continue;
            }

            session.RequestClose(closeCode);
            closing++;
        }

        return closing;
    }

    /// <summary>
    /// Indexes a session by its character so commands can address a recipient.
    /// Call on the pulse thread once the character is attached.
    /// </summary>
    /// <param name="session">Session with a character.</param>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public void BindCharacter(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.Character is Character character)
        {
            _sessionsByCharacter[character.Id] = session;
        }
    }

    /// <summary>Drops the character index for a session. Pulse thread only.</summary>
    /// <param name="session">Session being torn down.</param>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public void UnbindCharacter(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.Character is Character character)
        {
            _sessionsByCharacter.TryRemove(character.Id, out _);
        }

        // A departing session may have been snooping another body. The victim holds the
        // back-pointer, so leaving it behind would keep this descriptor, its character, and its
        // pending buffers alive for the life of the process.
        foreach (DescriptorData other in _sessionsByCharacter.Values)
        {
            if (ReferenceEquals(other.SnoopBy, session))
            {
                other.SnoopBy = null;
            }
        }
    }

    /// <summary>Looks up the session that owns a character.</summary>
    /// <param name="characterId">Runtime character id.</param>
    /// <param name="session">The session, or null when the character has no connection.</param>
    /// <returns>Whether a session was found.</returns>
    public bool TryGetByCharacter(long characterId, out DescriptorData session) =>
        _sessionsByCharacter.TryGetValue(characterId, out session!);

    /// <summary>
    /// Finds the live session already driving a character with the given name. This is
    /// the <c>check_playing</c> scan in <c>comm.c</c>, which compares names rather than
    /// ids because the connecting session has not minted a character yet.
    /// </summary>
    /// <param name="name">Character name to look for.</param>
    /// <param name="session">The session in play, or null when the name is free.</param>
    /// <returns>Whether a session was found.</returns>
    /// <remarks>
    /// The index only holds characters that are in play, so the login states that
    /// <c>check_playing</c> has to skip cannot appear here. A session whose socket has
    /// already asked to close is skipped, because its character is about to be released.
    /// </remarks>
    public bool TryGetPlayingByCharacterName(ReadOnlySpan<char> name, out DescriptorData session)
    {
        foreach (DescriptorData candidate in _sessionsByCharacter.Values)
        {
            if (!candidate.IsClosed
                && candidate.Character is Character character
                && character.Name.AsSpan().Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                session = candidate;
                return true;
            }
        }

        session = null!;
        return false;
    }

    /// <summary>
    /// Copies the registered sessions so the pulse can sweep them without holding
    /// a live view that the socket threads are mutating.
    /// </summary>
    /// <returns>The sessions registered at the moment of the call.</returns>
    public IReadOnlyList<DescriptorData> Snapshot()
    {
        List<DescriptorData> snapshot = new(_sessions.Count);

        foreach (DescriptorData session in _sessions.Values)
        {
            snapshot.Add(session);
        }

        return snapshot;
    }
}
