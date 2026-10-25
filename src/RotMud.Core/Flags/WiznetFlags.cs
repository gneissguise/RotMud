namespace RotMud.Core.Flags;

/// <summary>
/// <c>WIZ_*</c> bits of <c>char_data.wiznet</c>. Bits 20 to 51 are unused.
/// Values follow <c>ROT1_4Src/src/merc.h</c>.
/// </summary>
[Flags]
public enum WiznetFlags : ulong
{
    None = 0,
    On = 1UL << 0,
    Ticks = 1UL << 1,
    Logins = 1UL << 2,
    Sites = 1UL << 3,
    Links = 1UL << 4,
    Deaths = 1UL << 5,
    Resets = 1UL << 6,
    MobDeaths = 1UL << 7,
    Flags = 1UL << 8,
    Penalties = 1UL << 9,
    Saccing = 1UL << 10,
    Levels = 1UL << 11,
    Secure = 1UL << 12,
    Switches = 1UL << 13,
    Snoops = 1UL << 14,
    Restore = 1UL << 15,
    Load = 1UL << 16,
    Newbie = 1UL << 17,
    Prefix = 1UL << 18,
    Spam = 1UL << 19,
}
