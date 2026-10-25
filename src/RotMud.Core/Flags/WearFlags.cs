namespace RotMud.Core.Flags;

/// <summary>
/// Wear subset of the <c>ITEM_*</c> macros, read into
/// <c>obj_index_data.wear_flags</c>. <see cref="Take"/> is bit 0; the remaining
/// members are wear locations. Values follow <c>ROT1_4Src/src/merc.h</c>.
/// </summary>
[Flags]
public enum WearFlags : ulong
{
    None = 0,
    Take = 1UL << 0,
    WearFinger = 1UL << 1,
    WearNeck = 1UL << 2,
    WearBody = 1UL << 3,
    WearHead = 1UL << 4,
    WearLegs = 1UL << 5,
    WearFeet = 1UL << 6,
    WearHands = 1UL << 7,
    WearArms = 1UL << 8,
    WearShield = 1UL << 9,
    WearAbout = 1UL << 10,
    WearWaist = 1UL << 11,
    WearWrist = 1UL << 12,
    Wield = 1UL << 13,
    Hold = 1UL << 14,
    NoSac = 1UL << 15,
    WearFloat = 1UL << 16,
    WearFace = 1UL << 17,
}
