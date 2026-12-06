using RotMud.Server.Scripting;

namespace RotMud.Server.Configuration;

/// <summary>How the host obtains an evaluator, bound from <c>RotMud:Scripting</c>.</summary>
/// <remarks>
/// The app defaults to <see cref="ScriptingMode.Disabled"/>. Set
/// <see cref="ScriptingMode.InProcess"/> to evaluate against the live world on the pulse loop.
/// </remarks>
public sealed class ServerScriptingOptions
{
    /// <summary>The evaluator implementation.</summary>
    public ScriptingMode Mode { get; set; } = ScriptingMode.Disabled;
}
