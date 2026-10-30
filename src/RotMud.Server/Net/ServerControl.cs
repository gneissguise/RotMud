using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Server.Persistence;

namespace RotMud.Server.Net;

/// <summary>
/// The host side of the staff commands that lock or stop the server.
/// </summary>
/// <remarks>
/// <para>
/// This is the only place that turns <c>merc_down</c> into something the host acts on.
/// The order is the source's: write the farewell to every descriptor, save every
/// character that has one, close the socket, and only then let the process stop.
/// </para>
/// <para>
/// The two lock flags are plain integers read with <see cref="Volatile"/> because the
/// login path reads them from the pulse thread while a verb on the same thread writes
/// them; the volatile access is what makes the intent explicit rather than relying on
/// the fact that both happen to run in the same place.
/// </para>
/// </remarks>
public sealed class ServerControl : IServerControl
{
    private readonly SessionRegistry _sessions;
    private readonly PromptWriter _writer;
    private readonly CharacterSaver _saver;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<ServerControl>? _logger;

    private int _wizardLock;
    private int _newPlayerLock;
    private int _rebootCounter = BootRebootCounter;

    /// <summary>
    /// Countdown a fresh server starts with, the <c>reboot_counter = 1440</c> in <c>db.c</c>.
    /// </summary>
    public const int BootRebootCounter = 1440;

    /// <summary>Creates the control surface.</summary>
    /// <param name="sessions">Session index, used to reach every connection.</param>
    /// <param name="writer">Output writer, used for the farewell line and the commit.</param>
    /// <param name="saver">Persistence queue that takes the final snapshots.</param>
    /// <param name="lifetime">Host lifetime, stopped once every session is closed.</param>
    /// <param name="logger">Server log, or null to drop the halt notice.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public ServerControl(
        SessionRegistry sessions,
        PromptWriter writer,
        CharacterSaver saver,
        IHostApplicationLifetime lifetime,
        ILogger<ServerControl>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(lifetime);

        _sessions = sessions;
        _writer = writer;
        _saver = saver;
        _lifetime = lifetime;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool WizardLock => Volatile.Read(ref _wizardLock) != 0;

    /// <inheritdoc />
    public bool NewPlayerLock => Volatile.Read(ref _newPlayerLock) != 0;

    /// <inheritdoc />
    public void SetWizardLock(bool locked) => Volatile.Write(ref _wizardLock, locked ? 1 : 0);

    /// <inheritdoc />
    public void SetNewPlayerLock(bool locked) => Volatile.Write(ref _newPlayerLock, locked ? 1 : 0);

    /// <inheritdoc />
    public int RebootCounter => Volatile.Read(ref _rebootCounter);

    /// <inheritdoc />
    public void SetRebootCounter(int ticks) => Volatile.Write(ref _rebootCounter, ticks);

    /// <inheritdoc />
    public void Halt(ServerHalt halt, ReadOnlySpan<char> message)
    {
        _logger?.LogWarning("Server halt requested: {Halt}.", halt);

        foreach (DescriptorData session in _sessions.Snapshot())
        {
            if (session.IsClosed)
            {
                continue;
            }

            if (!message.IsEmpty)
            {
                _writer.WriteLine(session, message);
            }

            // Snapshotting is pulse-thread work and this verb runs there; the worker
            // performs the write.
            if (session.Character is Character character)
            {
                _saver.Save(character);
            }

            // Commit before the transport closes, the same way quit does.
            _writer.Commit(session);
            session.RequestClose(WebSocketCloseCode.Normal);
        }

        _lifetime.StopApplication();
    }
}
