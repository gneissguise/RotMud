namespace RotMud.Core.Flags;

/// <summary>
/// <c>SHD_*</c> bits of <c>char_data.shielded_by</c>. ROT moved sanctuary and
/// the protections out of <c>affected_by</c> into this vector; legacy ROM
/// <c>AFF_SANCTUARY</c> (bit 7) maps to <see cref="Sanctuary"/>.
/// </summary>
[Flags]
public enum ShieldFlags : ulong
{
    None = 0,
    ProtectVoodoo = 1UL << 0,
    Invisible = 1UL << 1,
    Ice = 1UL << 2,
    Fire = 1UL << 3,
    Shock = 1UL << 4,
    Sanctuary = 1UL << 7,
    ProtectEvil = 1UL << 13,
    ProtectGood = 1UL << 14,
}
