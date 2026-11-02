namespace RotMud.Scripting.Repl;

/// <summary>What one line did once the session had it.</summary>
/// <remarks>
/// Everything a caller needs to print and nothing it needs to interpret: the output lines the
/// submission produced, the value it evaluated to, and the faults that stopped it.
/// </remarks>
public sealed record ScriptResult
{
    /// <summary>True when the line ran to the end without a fault.</summary>
    public bool Success { get; init; }

    /// <summary>True when the line is unfinished and the session should keep buffering.</summary>
    public bool Incomplete { get; init; }

    /// <summary>True when the line asked the session to close.</summary>
    public bool Exits { get; init; }

    /// <summary>The rendered value of the last expression, or null for a statement.</summary>
    public string? Value { get; init; }

    /// <summary>What the line printed, in order, including <c>Dump</c> output.</summary>
    public IReadOnlyList<string> Output { get; init; } = [];

    /// <summary>The faults, one line each. Empty when the line succeeded.</summary>
    public IReadOnlyList<string> Diagnostics { get; init; } = [];

    /// <summary>Every line the caller should print, the value last.</summary>
    public IReadOnlyList<string> Lines()
    {
        int count = Output.Count + Diagnostics.Count + (Value is null ? 0 : 1);
        if (count == 0)
        {
            return [];
        }

        List<string> lines = new(count);
        lines.AddRange(Output);
        lines.AddRange(Diagnostics);

        if (Value is not null)
        {
            lines.Add(Value);
        }

        return lines;
    }
}
