namespace RotMud.Core.Domain;

/// <summary>
/// AREA_DATA header fields. Mirrors what <c>#AREADATA</c> and legacy
/// <c>#AREA</c> records supply; runtime counters and OLC state stay in the world
/// model.
/// </summary>
public sealed record AreaHeader
{
    /// <summary>File name from the header or the area list.</summary>
    public required string FileName { get; init; }

    /// <summary>Display name.</summary>
    public required string Name { get; init; }

    /// <summary>Builder list; legacy headers carry none.</summary>
    public string Builders { get; init; } = "None";

    /// <summary>Credits text.</summary>
    public string Credits { get; init; } = "";

    /// <summary>OLC security level, 1 to 9.</summary>
    public int Security { get; init; } = 9;

    /// <summary>Lowest vnum in the area.</summary>
    public int MinVnum { get; init; }

    /// <summary>Highest vnum in the area.</summary>
    public int MaxVnum { get; init; }
}
