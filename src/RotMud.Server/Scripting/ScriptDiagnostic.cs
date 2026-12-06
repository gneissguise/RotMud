namespace RotMud.Server.Scripting;

/// <summary>A parse or evaluation fault that the session reports instead of throwing.</summary>
public sealed class ScriptRuntimeException : Exception
{
    /// <summary>Creates a fault.</summary>
    /// <param name="message">Line to show the operator.</param>
    public ScriptRuntimeException(string message)
        : base(message)
    {
    }
}

/// <summary>A lexical or syntax fault, with the position the lexer reached.</summary>
public sealed class ScriptParseException : Exception
{
    /// <summary>Creates a parse fault.</summary>
    /// <param name="line">One-based line.</param>
    /// <param name="column">One-based column.</param>
    /// <param name="message">What was wrong.</param>
    public ScriptParseException(int line, int column, string message)
        : base($"line {line}, column {column}: {message}")
    {
        Line = line;
        Column = column;
    }

    /// <summary>One-based line.</summary>
    public int Line { get; }

    /// <summary>One-based column.</summary>
    public int Column { get; }
}
