namespace RotMud.Core.Domain;

/// <summary>
/// AREA_DATA header fields. Mirrors what <c>#AREADATA</c> and legacy
/// <c>#AREA</c> records supply; runtime counters and OLC state stay in the world
/// model.
/// </summary>
/// <remarks>
/// Every column is settable because <c>aedit</c> edits the header in place: <c>name</c>,
/// <c>credits</c>, <c>filename</c>, <c>builder</c>, <c>security</c>, <c>age</c>, and the two vnum
/// bounds all write here, and <see cref="Area"/> reads through to this record rather than caching.
/// </remarks>
public sealed record AreaHeader
{
    /// <summary>File name from the header or the area list.</summary>
    public required string FileName { get; set; }

    /// <summary>Display name.</summary>
    public required string Name { get; set; }

    /// <summary>Builder list; legacy headers carry none.</summary>
    public string Builders { get; set; } = "None";

    /// <summary>Credits text.</summary>
    public string Credits { get; set; } = "";

    /// <summary>OLC security level, 1 to 9.</summary>
    public int Security { get; set; } = 9;

    /// <summary>Lowest vnum in the area.</summary>
    public int MinVnum { get; set; }

    /// <summary>Highest vnum in the area.</summary>
    public int MaxVnum { get; set; }
}
