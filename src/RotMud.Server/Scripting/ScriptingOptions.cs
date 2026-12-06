namespace RotMud.Server.Scripting;

/// <summary>How the server obtains an evaluator.</summary>
public enum ScriptingMode : byte
{
    /// <summary>No evaluator. <c>eval</c> answers that scripting is unavailable.</summary>
    Disabled = 0,

    /// <summary>Run the scripting interpreter over the live world in the server process.</summary>
    InProcess = 2,
}
