namespace RotMud.Core.Flags;

/// <summary>
/// <c>ROOM_*</c> bits of <c>room_index_data.room_flags</c>. Bits 1, 4 to 8, and
/// the unused letters between <c>T</c> and <c>X</c> have no member. Values
/// follow <c>rot14-src/src/merc.h</c>.
/// </summary>
[Flags]
public enum RoomFlags : ulong
{
    None = 0,
    Dark = 1UL << 0,
    NoMob = 1UL << 2,
    Indoors = 1UL << 3,
    Private = 1UL << 9,
    Safe = 1UL << 10,
    Solitary = 1UL << 11,
    PetShop = 1UL << 12,
    NoRecall = 1UL << 13,
    ImpOnly = 1UL << 14,
    GodsOnly = 1UL << 15,
    HeroesOnly = 1UL << 16,
    NewbiesOnly = 1UL << 17,
    Law = 1UL << 18,
    Nowhere = 1UL << 19,
    Locked = 1UL << 23,
}
