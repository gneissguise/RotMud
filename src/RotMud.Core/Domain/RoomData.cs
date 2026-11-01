using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// ROOM_INDEX_DATA: a room prototype. Exit targets stay vnums; the cyclic room
/// graph is wired in Phase 2.
/// </summary>
/// <remarks>
/// The fields the OLC room editor writes are settable, because <c>redit</c> edits the
/// index in place the way the C does. The vnum is the record's identity and stays fixed.
/// </remarks>
public sealed record RoomData
{
    /// <summary>Room vnum.</summary>
    public required int Vnum { get; init; }

    /// <summary>Room title.</summary>
    public required string Name { get; set; }

    /// <summary>Description shown by <c>look</c>.</summary>
    public required string Description { get; set; }

    /// <summary><c>ROOM_*</c> bits, including the loader's vnum hacks.</summary>
    public RoomFlags Flags { get; set; }

    /// <summary>Sector type number.</summary>
    public int SectorType { get; set; }

    /// <summary>Healing rate from an <c>H</c> block, default 100.</summary>
    public int HealRate { get; set; } = 100;

    /// <summary>Mana rate from an <c>M</c> block, default 100.</summary>
    public int ManaRate { get; set; } = 100;

    /// <summary>Clan number from <c>clan_lookup</c>.</summary>
    public int Clan { get; set; }

    /// <summary>Owner string from an <c>O</c> block.</summary>
    public string Owner { get; set; } = "";

    /// <summary>Door slots indexed by direction; unused slots are null.</summary>
    public DoorData?[] Exits { get; init; } = new DoorData?[DoorData.DirectionCount];

    /// <summary>Extra descriptions from <c>E</c> blocks.</summary>
    public List<ExtraDescription> ExtraDescriptions { get; init; } = [];

    /// <summary>Resets attached to this room by the <c>#RESETS</c> section.</summary>
    public List<ResetData> Resets { get; init; } = [];
}
