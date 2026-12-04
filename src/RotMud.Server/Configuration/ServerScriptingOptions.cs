using RotMud.Scripting.Client;

namespace RotMud.Server.Configuration;

/// <summary>How the host obtains a C# evaluator, bound from <c>RotMud:Scripting</c>.</summary>
/// <remarks>
/// The main app defaults to <see cref="ScriptingMode.Disabled"/> because it is Native AOT and does
/// not link Roslyn. Set <see cref="ScriptingMode.Sidecar"/> to use the optional JIT process. A
/// JIT host may select <see cref="ScriptingMode.InProcess"/>.
/// </remarks>
public sealed class ServerScriptingOptions
{
    /// <summary>The evaluator implementation.</summary>
    public ScriptingMode Mode { get; set; } = ScriptingMode.Disabled;

    /// <summary>The sidecar address, token, and timeout, used when <see cref="Mode"/> is sidecar.</summary>
    public ScriptingSidecarOptions Sidecar { get; set; } = new();
}
