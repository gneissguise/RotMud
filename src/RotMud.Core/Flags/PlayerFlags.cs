namespace RotMud.Core.Flags;

/// <summary>
/// <c>PLR_*</c> bits of the shared <c>char_data.act</c> field. The C engine
/// selects this interpretation when <c>IS_NPC</c> is false. Gaps at bits 10,
/// 14, 18, 19, 21, and 26 are unused in <c>rot14-src/src/merc.h</c>.
/// </summary>
[Flags]
public enum PlayerFlags : ulong
{
    None = 0,
    IsNpc = 1UL << 0, // PLR_IS_NPC; never set for a real player
    Colour = 1UL << 1,
    AutoAssist = 1UL << 2,
    AutoExit = 1UL << 3,
    AutoLoot = 1UL << 4,
    AutoSac = 1UL << 5,
    AutoGold = 1UL << 6,
    AutoSplit = 1UL << 7,
    NoTran = 1UL << 8,
    AutoPeek = 1UL << 9,
    NoRestore = 1UL << 11,
    NoTitle = 1UL << 12,
    HolyLight = 1UL << 13,
    CanLoot = 1UL << 15,
    NoSummon = 1UL << 16,
    NoFollow = 1UL << 17,
    Permit = 1UL << 20,
    Log = 1UL << 22,
    Deny = 1UL << 23,
    Freeze = 1UL << 24,
    Twit = 1UL << 25,
    Key = 1UL << 27, // PLR_KEY is macro bb; bit 26 is unused
    NoClan = 1UL << 28,
    Reroll = 1UL << 29,
    Married = 1UL << 30,
    SetTitle = 1UL << 31,
    Loner = 1UL << 32, // PLR_LONER is macro gg, written as token g
}
