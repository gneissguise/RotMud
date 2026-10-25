namespace RotMud.Core.Flags;

/// <summary>
/// <c>PART_*</c> bits of <c>mob_index_data.parts</c>. Bits 17 to 19 and 25 to 51
/// are unused. Values follow <c>ROT1_4Src/src/merc.h</c>.
/// </summary>
[Flags]
public enum PartFlags : ulong
{
    None = 0,
    Head = 1UL << 0,
    Arms = 1UL << 1,
    Legs = 1UL << 2,
    Heart = 1UL << 3,
    Brains = 1UL << 4,
    Guts = 1UL << 5,
    Hands = 1UL << 6,
    Feet = 1UL << 7,
    Fingers = 1UL << 8,
    Ear = 1UL << 9,
    Eye = 1UL << 10,
    LongTongue = 1UL << 11,
    EyeStalks = 1UL << 12,
    Tentacles = 1UL << 13,
    Fins = 1UL << 14,
    Wings = 1UL << 15,
    Tail = 1UL << 16,
    Claws = 1UL << 20,
    Fangs = 1UL << 21,
    Horns = 1UL << 22,
    Scales = 1UL << 23,
    Tusks = 1UL << 24,
}
