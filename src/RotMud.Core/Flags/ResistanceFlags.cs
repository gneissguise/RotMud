namespace RotMud.Core.Flags;

/// <summary>
/// <c>RES_*</c> bits of <c>mob_index_data.res_flags</c>. Same alphabet as
/// <see cref="ImmunityFlags"/>. Values follow <c>rot14-src/src/merc.h</c>.
/// </summary>
[Flags]
public enum ResistanceFlags : ulong
{
    None = 0,
    Summon = 1UL << 0,
    Charm = 1UL << 1,
    Magic = 1UL << 2,
    Weapon = 1UL << 3,
    Bash = 1UL << 4,
    Pierce = 1UL << 5,
    Slash = 1UL << 6,
    Fire = 1UL << 7,
    Cold = 1UL << 8,
    Lightning = 1UL << 9,
    Acid = 1UL << 10,
    Poison = 1UL << 11,
    Negative = 1UL << 12,
    Holy = 1UL << 13,
    Energy = 1UL << 14,
    Mental = 1UL << 15,
    Disease = 1UL << 16,
    Drowning = 1UL << 17,
    Light = 1UL << 18,
    Sound = 1UL << 19,
    Wood = 1UL << 23,
    Silver = 1UL << 24,
    Iron = 1UL << 25,
}
