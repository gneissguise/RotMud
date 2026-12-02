namespace RotMud.Server.Repl;

/// <summary>Settings for the loopback C# session, bound from <c>RotMud:Repl</c>.</summary>
/// <remarks>
/// It is off by default. The listener evaluates C# inside the running world and only admits an
/// immortal who proves the account password, so an operator turns it on deliberately rather than
/// inheriting it with a deployment. <c>docs/operations/runbook.md</c> records that.
/// </remarks>
public sealed class ReplOptions
{
    /// <summary>The port <c>rot14-src</c> has no equivalent for, chosen once and kept.</summary>
    public const int DefaultPort = 4040;

    /// <summary>Whether the listener starts with the host.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Port to bind on <c>127.0.0.1</c>. Zero asks the operating system for a free port, which is
    /// what a test wants; a deployment sets the default.
    /// </summary>
    public int Port { get; set; } = DefaultPort;

    /// <summary>How many sessions may be open at once.</summary>
    public int MaxSessions { get; set; } = 4;

    /// <summary>How many name and password attempts one connection gets before it is closed.</summary>
    public int MaxLoginAttempts { get; set; } = 3;

    /// <summary>How long one connection may sit at the name and password prompts.</summary>
    public TimeSpan LoginTimeout { get; set; } = TimeSpan.FromSeconds(30);
}
