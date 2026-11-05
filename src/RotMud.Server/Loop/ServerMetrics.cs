using RotMud.Core.Domain;
using RotMud.Server.Net;

namespace RotMud.Server.Loop;

/// <summary>
/// Counts the pulse loop publishes after every step, for readers that are not the loop.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="MudWorld.Areas"/>, <see cref="MudWorld.Rooms"/>, and <see cref="MudWorld.Characters"/>
/// are plain lists that only the pulse thread may touch, and <see cref="SessionRegistry"/> is
/// thread safe but its values are not. A request handler that reads them directly is doing an
/// unsynchronized read of a live collection: benign for a count today, and an
/// <see cref="InvalidOperationException"/> the day somebody writes a <c>foreach</c>.
/// </para>
/// <para>
/// The loop copies the numbers once per pulse instead, and every off-thread reader takes the copy.
/// A health check is allowed to be one pulse stale; it is not allowed to observe a half-built list.
/// </para>
/// </remarks>
public sealed class ServerMetrics
{
    private int _areas;
    private int _rooms;
    private int _characters;
    private int _connections;

    /// <summary>Areas registered with the world.</summary>
    public int Areas => Volatile.Read(ref _areas);

    /// <summary>Rooms the world holds.</summary>
    public int Rooms => Volatile.Read(ref _rooms);

    /// <summary>Characters in play, players and mobiles together.</summary>
    public int Characters => Volatile.Read(ref _characters);

    /// <summary>Registered connections.</summary>
    public int Connections => Volatile.Read(ref _connections);

    /// <summary>Copies the live counts. Pulse thread only.</summary>
    /// <param name="world">World the loop drives.</param>
    /// <param name="sessions">Registry of live sessions.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public void Publish(MudWorld world, SessionRegistry sessions)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sessions);

        Volatile.Write(ref _areas, world.Areas.Count);
        Volatile.Write(ref _rooms, world.Rooms.Count);
        Volatile.Write(ref _characters, world.Characters.Count);
        Volatile.Write(ref _connections, sessions.Count);
    }
}
