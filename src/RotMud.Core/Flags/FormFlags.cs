namespace RotMud.Core.Flags;

/// <summary>
/// <c>FORM_*</c> bits of <c>mob_index_data.form</c>. Bits 5, 19, and 20 are
/// unused. Values follow <c>rot14-src/src/merc.h</c>.
/// </summary>
[Flags]
public enum FormFlags : ulong
{
    None = 0,
    Edible = 1UL << 0,
    Poison = 1UL << 1,
    Magical = 1UL << 2,
    InstantDecay = 1UL << 3,
    Other = 1UL << 4,
    Animal = 1UL << 6,
    Sentient = 1UL << 7,
    Undead = 1UL << 8,
    Construct = 1UL << 9,
    Mist = 1UL << 10,
    Intangible = 1UL << 11,
    Biped = 1UL << 12,
    Centaur = 1UL << 13,
    Insect = 1UL << 14,
    Spider = 1UL << 15,
    Crustacean = 1UL << 16,
    Worm = 1UL << 17,
    Blob = 1UL << 18,
    Mammal = 1UL << 21,
    Bird = 1UL << 22,
    Reptile = 1UL << 23,
    Snake = 1UL << 24,
    Dragon = 1UL << 25,
    Amphibian = 1UL << 26,
    Fish = 1UL << 27,
    ColdBlood = 1UL << 28,
}
