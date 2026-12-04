namespace RotMud.Scripting.Client;

/// <summary>How the server obtains a C# evaluator.</summary>
public enum ScriptingMode : byte
{
    /// <summary>No evaluator. <c>eval</c> answers that scripting is unavailable.</summary>
    Disabled = 0,

    /// <summary>Forward submissions to a separate JIT process.</summary>
    Sidecar = 1,

    /// <summary>Run Roslyn in the server process. Only the JIT server can use this mode.</summary>
    InProcess = 2,
}

/// <summary>Settings for the JIT scripting sidecar.</summary>
/// <remarks>
/// The sidecar is a local process. It binds loopback, requires the shared token, and holds its
/// own world, so a submission cannot mutate the AOT server's world through this transport.
/// </remarks>
public sealed class ScriptingSidecarOptions
{
    /// <summary>The loopback address the sidecar binds.</summary>
    public string Host { get; set; } = "127.0.0.1";

    /// <summary>The sidecar's TCP port.</summary>
    public int Port { get; set; } = 4041;

    /// <summary>Shared secret the client sends in the hello line.</summary>
    public string Token { get; set; } = "";

    /// <summary>How long one request may take before the connection is abandoned.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>The largest base64 request body the client or server will accept.</summary>
    public int MaxRequestChars { get; set; } = 64 * 1024;
}
