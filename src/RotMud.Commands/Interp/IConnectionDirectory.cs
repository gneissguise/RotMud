using RotMud.Core.Domain;

namespace RotMud.Commands.Interp;

/// <summary>
/// One live connection, as much of it as a command may see.
/// </summary>
/// <param name="Id">Connection number, matching <c>descriptor_data.descriptor</c>.</param>
/// <param name="Character">Character driving the connection, or null before login.</param>
/// <param name="State">Login or play state, matching the <c>CON_*</c> number.</param>
/// <param name="Host">Remote address as the transport recorded it.</param>
public sealed record SessionInfo(long Id, Character? Character, int State, string Host)
{
    /// <summary>
    /// The name a staff listing prints: the character's, or <c>(none)</c> when the
    /// connection has not reached a character yet.
    /// </summary>
    public string DisplayName => Character?.Name ?? "(none)";
}

/// <summary>
/// Read-only view of the live connections, the <c>descriptor_list</c> the staff
/// commands walk.
/// </summary>
/// <remarks>
/// <para>
/// The command layer cannot see the transport, so everything that has to count,
/// list, or find a connection asks this instead. The implementation lives in
/// <c>RotMud.Server</c> and reads the same registry the socket threads write.
/// </para>
/// <para>
/// <see cref="Snapshot"/> copies because the registry is mutated by socket threads:
/// a command that walked a live view would race a connecting or departing client.
/// </para>
/// </remarks>
public interface IConnectionDirectory
{
    /// <summary>Copies the connections that exist at the moment of the call.</summary>
    /// <returns>One entry per connection, in no particular order.</returns>
    IReadOnlyList<SessionInfo> Snapshot();

    /// <summary>
    /// Whether a character is driving a live connection, the <c>ch-&gt;desc != NULL</c> test.
    /// </summary>
    /// <param name="character">Character to look for.</param>
    /// <returns>Whether the character has a session.</returns>
    bool HasSession(Character character);

    /// <summary>
    /// Points a watcher's connection at a target's output, the assignment
    /// <c>victim-&gt;desc-&gt;snoop_by = ch-&gt;desc</c>.
    /// </summary>
    /// <param name="watcher">Staff member reading the stream.</param>
    /// <param name="target">Character whose input is being read.</param>
    /// <returns>What the transport refused, if anything.</returns>
    SnoopResult Snoop(Character watcher, Character target);

    /// <summary>Drops every snoop a watcher holds, the <c>snoop_by == ch-&gt;desc</c> sweep.</summary>
    /// <param name="watcher">Staff member whose snoops end.</param>
    void ClearSnoops(Character watcher);

    /// <summary>
    /// Moves a staff member's connection into a mobile, the three-way pointer swap
    /// <c>switch</c> performs.
    /// </summary>
    /// <param name="staff">Player giving up their body.</param>
    /// <param name="mobile">Mobile being entered.</param>
    /// <returns>Whether the swap happened.</returns>
    bool SwitchInto(Character staff, Character mobile);

    /// <summary>Moves a connection back out of a puppet body, the <c>return</c> swap.</summary>
    /// <param name="body">Puppet body being left.</param>
    /// <returns>Whether the swap happened.</returns>
    bool ReturnToBody(Character body);

    /// <summary>
    /// Closes a connection by its session id, the <c>close_socket</c> a staff member reaches
    /// with <c>disconnect &lt;number&gt;</c>.
    /// </summary>
    /// <param name="sessionId">Connection number from <see cref="Snapshot"/>.</param>
    /// <returns>Whether a session with that number was found.</returns>
    /// <remarks>
    /// This is the only way to drop a connection that has not finished login, because such a
    /// session has no character for <c>ICommandSink.CloseSession</c> to address.
    /// </remarks>
    bool Disconnect(long sessionId);
}

/// <summary>What <see cref="IConnectionDirectory.Snoop"/> found.</summary>
public enum SnoopResult
{
    /// <summary>The snoop is in place.</summary>
    Started = 0,

    /// <summary>The target has no connection, so there is no input to read.</summary>
    NoSession = 1,

    /// <summary>Somebody is already snooping on the target.</summary>
    Busy = 2,

    /// <summary>The target already sits in the watcher's snoop chain.</summary>
    Loop = 3,
}
