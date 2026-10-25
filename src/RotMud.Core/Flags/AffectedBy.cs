namespace RotMud.Core.Flags;

/// <summary>
/// <c>AFF_*</c> bits of <c>char_data.affected_by</c>. Sanctuary and the
/// protections live in <see cref="ShieldFlags"/>, not here. Bits 1, 7, 13, and
/// 14 are unused in <c>ROT1_4Src/src/merc.h</c>.
/// </summary>
[Flags]
public enum AffectedBy : ulong
{
    None = 0,
    Blind = 1UL << 0,
    DetectEvil = 1UL << 2,
    DetectInvis = 1UL << 3,
    DetectMagic = 1UL << 4,
    DetectHidden = 1UL << 5,
    DetectGood = 1UL << 6,
    FaerieFire = 1UL << 8,
    Infrared = 1UL << 9,
    Curse = 1UL << 10,
    FarSight = 1UL << 11,
    Poison = 1UL << 12,
    Sneak = 1UL << 15,
    Hide = 1UL << 16,
    Sleep = 1UL << 17,
    Charm = 1UL << 18,
    Flying = 1UL << 19,
    PassDoor = 1UL << 20,
    Haste = 1UL << 21,
    Calm = 1UL << 22,
    Plague = 1UL << 23,
    Weaken = 1UL << 24,
    DarkVision = 1UL << 25,
    Berserk = 1UL << 26,
    Swim = 1UL << 27,
    Regeneration = 1UL << 28,
    Slow = 1UL << 29,
}
