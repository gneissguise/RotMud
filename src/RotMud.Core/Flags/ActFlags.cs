namespace RotMud.Core.Flags;

/// <summary>
/// <c>ACT_*</c> bits of the shared <c>char_data.act</c> field. Mobiles use these
/// names; players reuse the same bits as <see cref="PlayerFlags"/>, selected by
/// <c>IS_NPC</c>. Values follow the letter tokens in <c>ROT1_4Src/src/merc.h</c>.
/// </summary>
[Flags]
public enum ActFlags : ulong
{
    None = 0,
    IsNpc = 1UL << 0,
    Sentinel = 1UL << 1,
    Scavenger = 1UL << 2,
    Key = 1UL << 3,
    Ranger = 1UL << 4,
    Aggressive = 1UL << 5,
    StayArea = 1UL << 6,
    Wimpy = 1UL << 7,
    Pet = 1UL << 8,
    Train = 1UL << 9,
    Practice = 1UL << 10,
    Druid = 1UL << 11,
    NoBody = 1UL << 12,
    NoBodyDrop = 1UL << 13, // ACT_NB_DROP
    Undead = 1UL << 14,
    Vampire = 1UL << 15,
    Cleric = 1UL << 16,
    Mage = 1UL << 17,
    Thief = 1UL << 18,
    Warrior = 1UL << 19,
    NoAlign = 1UL << 20,
    NoPurge = 1UL << 21,
    Outdoors = 1UL << 22,
    IsSatan = 1UL << 23,
    Indoors = 1UL << 24,
    IsPriest = 1UL << 25,
    IsHealer = 1UL << 26,
    Gain = 1UL << 27,
    UpdateAlways = 1UL << 28,
    IsChanger = 1UL << 29,
}
