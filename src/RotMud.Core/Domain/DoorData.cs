using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// EXIT_DATA: one door in a room. The target stays a vnum here; the cyclic room
/// graph is wired in Phase 2.
/// </summary>
public sealed record DoorData
{
    /// <summary>Door slots per room, matching <c>exit[12]</c>.</summary>
    public const int DirectionCount = 12;

    /// <summary>Direction index 0 to 11. Directions 0 to 5 are north to down.</summary>
    public required int Direction { get; init; }

    /// <summary>Keywords used to open, close, and look through the door.</summary>
    public required string Keywords { get; init; }

    /// <summary>Description shown by <c>look</c> in this direction.</summary>
    public required string Description { get; init; }

    /// <summary>State bits derived from the file's numeric lock value.</summary>
    public ExitFlags ExitInfo { get; init; }

    /// <summary>Key vnum, or 0 when the door needs no key.</summary>
    public int Key { get; init; }

    /// <summary>Target room vnum, or 0 before the post-load exit fixup.</summary>
    public int ToVnum { get; init; }
}
