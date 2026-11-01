namespace RotMud.Server.Net;

/// <summary>
/// Which masked credential prompt a session is waiting at, the port's stand-in for the
/// two <c>password</c> arguments the C reads off the command line.
/// </summary>
/// <remarks>
/// <para>
/// <c>do_password</c> takes <c>password &lt;old&gt; &lt;new&gt;</c> and verifies the old value
/// with <c>crypt</c> inline. Argon2id costs tens of milliseconds, so the port keeps the
/// exchange on the descriptor and does the work on the thread pool instead.
/// </para>
/// <para>
/// <see cref="Busy"/> is the state between a line being handed to the pool and the answer
/// coming back through <c>MudWorld.EnqueueAction</c>. Anything typed in that window is
/// dropped rather than queued, so a player cannot start a second verification on top of the
/// first.
/// </para>
/// </remarks>
public enum PasswordStep
{
    /// <summary>No credential change in progress.</summary>
    None,

    /// <summary>Waiting for the current password, the <c>arg1</c> half of the source.</summary>
    Old,

    /// <summary>Waiting for the new password, the <c>arg2</c> half of the source.</summary>
    New,

    /// <summary>A hash or a write is running on the thread pool; input is ignored.</summary>
    Busy,
}
