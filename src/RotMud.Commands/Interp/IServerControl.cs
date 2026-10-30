namespace RotMud.Commands.Interp;

/// <summary>Which halt a staff command asked the host for.</summary>
/// <remarks>
/// The source separates the two only by the line it announces: <c>do_shutdown</c>
/// echoes <c>Shutdown by NAME.</c> while <c>reboot_rot</c> writes its own sentence
/// to every buffer. The port keeps the distinction because the log line says which
/// one happened, and because a restart is the one case an operator wants to audit.
/// </remarks>
public enum ServerHalt
{
    /// <summary>The process ends and stays down.</summary>
    Shutdown = 0,

    /// <summary>The process ends so that it can be started again.</summary>
    Reboot = 1,
}

/// <summary>
/// The process-level switches a staff command may flip: the <c>wizlock</c> and
/// <c>newlock</c> globals and the <c>merc_down</c> halt.
/// </summary>
/// <remarks>
/// <para>
/// The command layer may not reference the host, so the verbs that lock or stop the
/// server ask this instead, exactly as <see cref="IConnectionDirectory"/> stands in
/// for the descriptor list. The implementation lives in <c>RotMud.Server</c>.
/// </para>
/// <para>
/// A context with no control behind it refuses the command rather than pretending it
/// worked, which keeps a unit test from having to host a web server to check a verb.
/// </para>
/// </remarks>
public interface IServerControl
{
    /// <summary>Whether new logins are refused at the door, the <c>wizlock</c> global.</summary>
    bool WizardLock { get; }

    /// <summary>Whether new characters are refused, the <c>newlock</c> global.</summary>
    bool NewPlayerLock { get; }

    /// <summary>Sets the <c>wizlock</c> global.</summary>
    /// <param name="locked">Whether the game is locked to new logins.</param>
    void SetWizardLock(bool locked);

    /// <summary>Sets the <c>newlock</c> global.</summary>
    /// <param name="locked">Whether the game is locked to new characters.</param>
    void SetNewPlayerLock(bool locked);

    /// <summary>
    /// The scheduled reboot countdown in ticks, the source's <c>reboot_counter</c>.
    /// </summary>
    /// <remarks>
    /// <c>db.c</c> boots this to 1440 and <c>do_reboot</c> sets or cancels it, but nothing in
    /// ROT 1.4 ever decrements it, so the schedule never fires. The port keeps the field and
    /// the four words that read and write it, and records the same gap rather than inventing
    /// a tick handler the source does not have.
    /// </remarks>
    int RebootCounter { get; }

    /// <summary>Sets the reboot countdown, or <c>-1</c> to cancel the schedule.</summary>
    /// <param name="ticks">Ticks until the reboot, or -1 for inactive.</param>
    void SetRebootCounter(int ticks);

    /// <summary>
    /// Announces, saves every player, closes every session, then stops the host. This
    /// is the tail of <c>do_shutdown</c> and <c>reboot_rot</c>.
    /// </summary>
    /// <param name="halt">Which halt this is.</param>
    /// <param name="message">
    /// Line every connection sees before it is closed, or empty to close silently.
    /// </param>
    /// <remarks>
    /// Called from a verb, so it runs on the pulse thread, which is the only thread
    /// allowed to snapshot a character for saving.
    /// </remarks>
    void Halt(ServerHalt halt, ReadOnlySpan<char> message);
}
