namespace RotMud.Core.Flags;

/// <summary>
/// Extra subset of the <c>ITEM_*</c> macros, read into
/// <c>obj_index_data.extra_flags</c>. Bit 23 (<c>X</c>) is unused. Values follow
/// <c>rot14-src/src/merc.h</c>.
/// </summary>
[Flags]
public enum ExtraFlags : ulong
{
    None = 0,
    Glow = 1UL << 0,
    Hum = 1UL << 1,
    Dark = 1UL << 2,
    Lock = 1UL << 3,
    Evil = 1UL << 4,
    Invis = 1UL << 5,
    Magic = 1UL << 6,
    NoDrop = 1UL << 7,
    Bless = 1UL << 8,
    AntiGood = 1UL << 9,
    AntiEvil = 1UL << 10,
    AntiNeutral = 1UL << 11,
    NoRemove = 1UL << 12,
    Inventory = 1UL << 13,
    NoPurge = 1UL << 14,
    RotDeath = 1UL << 15,
    VisDeath = 1UL << 16,
    NoSac = 1UL << 17,
    NonMetal = 1UL << 18,
    NoLocate = 1UL << 19,
    MeltDrop = 1UL << 20,
    HadTimer = 1UL << 21,
    SellExtract = 1UL << 22,
    BurnProof = 1UL << 24,
    NoUncurse = 1UL << 25,
    Quest = 1UL << 26,
    Forced = 1UL << 27,
    QuestPoint = 1UL << 28,
}
