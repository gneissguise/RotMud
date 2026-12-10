namespace RotMud.IO.Lexing;

/// <summary>
/// Raised when an area file does not match the ROT 1.4 grammar. The C loader
/// calls <c>bug()</c> and then <c>exit(1)</c> for the same conditions, which
/// aborts the whole process; this port reports the source location instead.
/// </summary>
public sealed class AreaFormatException : FormatException
{
    /// <summary>Creates an exception for malformed input with no source location.</summary>
    public AreaFormatException()
        : this("Malformed area input.", null, 0, 0)
    {
    }

    /// <summary>Creates an exception carrying a message and no source location.</summary>
    /// <param name="message">Description of the fault.</param>
    public AreaFormatException(string message)
        : this(message, null, 0, 0)
    {
    }

    /// <summary>Wraps an inner failure, such as an overflow reading a number.</summary>
    /// <param name="message">Description of the fault.</param>
    /// <param name="innerException">Underlying exception.</param>
    public AreaFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates an exception reporting the file position of the fault.</summary>
    /// <param name="message">Description of the fault.</param>
    /// <param name="sourceName">Area file being read, or null when unknown.</param>
    /// <param name="line">1-based line number, or zero when unknown.</param>
    /// <param name="column">1-based column number, or zero when unknown.</param>
    public AreaFormatException(string message, string? sourceName, int line, int column)
        : base(Format(message, sourceName, line, column))
    {
        SourceName = sourceName;
        Line = line;
        Column = column;
    }

    /// <summary>Area file the cursor was reading, when the caller supplied one.</summary>
    public string? SourceName { get; }

    /// <summary>1-based line of the cursor when the failure was detected.</summary>
    public int Line { get; }

    /// <summary>1-based column of the cursor when the failure was detected.</summary>
    public int Column { get; }

    private static string Format(string message, string? sourceName, int line, int column)
        => sourceName is null
            ? $"{message} (line {line}, column {column})"
            : $"{sourceName}({line},{column}): {message}";
}
