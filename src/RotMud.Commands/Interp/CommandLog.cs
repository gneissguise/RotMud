namespace RotMud.Commands.Interp;

/// <summary>
/// The <c>log</c> column of <c>cmd_table</c> (<c>interp.c:60-62</c>).
/// </summary>
/// <remarks>
/// Recorded for fidelity and for the later logging phase. Nothing reads it yet.
/// </remarks>
public enum CommandLog
{
    /// <summary><c>LOG_NORMAL</c>: log only when log-all or a flagged player runs it.</summary>
    Normal = 0,

    /// <summary><c>LOG_ALWAYS</c>: always log, except at <c>MAX_LEVEL</c>.</summary>
    Always = 1,

    /// <summary><c>LOG_NEVER</c>: never log and never show the line to a snooper.</summary>
    Never = 2,
}
