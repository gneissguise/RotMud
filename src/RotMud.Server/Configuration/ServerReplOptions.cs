namespace RotMud.Server.Configuration;

/// <summary>The loopback admin REPL listener, bound from <c>RotMud:Repl</c>.</summary>
/// <remarks>
/// The listener is off by default. Set <c>RotMud__Repl__Enabled=true</c> and a non-empty
/// <c>RotMud__Repl__Token</c> to start it. It binds loopback only and evaluates against the live
/// world through the pulse loop.
/// </remarks>
public sealed class ServerReplOptions
{
    /// <summary>Configuration section name below <c>RotMud</c>.</summary>
    public const string SectionName = "Repl";

    /// <summary>Whether the listener starts with the host.</summary>
    public bool Enabled { get; set; }

    /// <summary>Loopback port. Zero asks the operating system for an ephemeral port.</summary>
    public int Port { get; set; } = 4040;

    /// <summary>Shared secret the client sends in the hello line. Required when enabled.</summary>
    public string Token { get; set; } = "";

    /// <summary>How long one submission may wait for the pulse loop.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>The largest request line, in characters, that the listener accepts.</summary>
    public int MaxRequestChars { get; set; } = 64 * 1024;
}
