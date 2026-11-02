namespace RotMud.Scripting.Repl;

/// <summary>The session command a line asked for instead of C#.</summary>
/// <remarks>
/// The spelling is a port decision: ROT 1.4 has no REPL, so nothing in <c>ROT1_4Src/</c> answers
/// these. They follow the colon convention every interactive C# prompt uses, and
/// <c>docs/scripting/repl-guide.md</c> records the list.
/// </remarks>
public enum ScriptDirective
{
    /// <summary>The line is C#, not a session command.</summary>
    None = 0,

    /// <summary><c>:help</c> lists the session commands and the ambient names.</summary>
    Help,

    /// <summary><c>:reset</c> throws the session's variables away.</summary>
    Reset,

    /// <summary><c>:globals</c> describes the ambient names.</summary>
    Globals,

    /// <summary><c>:quit</c> asks the owner to close the session.</summary>
    Quit,
}
