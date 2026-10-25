namespace RotMud.Core.Flags;

/// <summary>
/// <c>EX_*</c> bits of <c>exit_data.exit_info</c>. Bits 3 and 4 are unused in
/// <c>ROT1_4Src/src/merc.h</c>. The loader derives these from the door's
/// numeric lock value, and <c>D</c> resets add <see cref="Closed"/> and
/// <see cref="Locked"/> at boot.
/// </summary>
[Flags]
public enum ExitFlags : ulong
{
    None = 0,
    IsDoor = 1UL << 0,
    Closed = 1UL << 1,
    Locked = 1UL << 2,
    PickProof = 1UL << 5,
    NoPass = 1UL << 6,
    Easy = 1UL << 7,
    Hard = 1UL << 8,
    Infuriating = 1UL << 9,
    NoClose = 1UL << 10,
    NoLock = 1UL << 11,
}
