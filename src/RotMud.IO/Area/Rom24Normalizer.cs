using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.IO.Area;

/// <summary>
/// Normalizes the ROM 2.4 flag differences that ROT 1.4 moved or dropped:
/// sanctuary and the unused <c>affected_by</c> gap bits. ROM and ROT use the
/// same letter-bit encoding but assign different meanings in places.
/// </summary>
/// <remarks>
/// <para>
/// ROT moved sanctuary out of <c>affected_by</c> into <c>shielded_by</c>. A ROM
/// file stores it in <c>affected_by</c> as <c>AFF_SANCTUARY</c> (<c>H</c>,
/// <c>1 &lt;&lt; 7</c>). The normalizer moves that bit to
/// <see cref="ShieldFlags.Sanctuary"/> and clears the four bits ROT leaves
/// unused in <c>affected_by</c>, so a legacy bit cannot alias an unrelated ROT
/// effect.
/// </para>
/// <para>
/// ROM has no stun column. Stun is runtime state on the character, initialized
/// to 0 when the character is created in Phase 2.2; area records do not carry a
/// stun field.
/// </para>
/// </remarks>
public static class Rom24Normalizer
{
    private const ulong SanctuaryBit = 1UL << 7;

    private const ulong UnusedAffectedMask =
        (1UL << 1) | SanctuaryBit | (1UL << 13) | (1UL << 14);

    /// <summary>
    /// Classifies a legacy <c>#AREA</c> format string. A string that starts with
    /// ROM is a ROM 2.4 flavor; everything else is ROT.
    /// </summary>
    public static AreaFlavor DetectFlavor(ReadOnlySpan<char> formatString)
        => formatString.TrimStart().StartsWith("ROM", StringComparison.OrdinalIgnoreCase)
            ? AreaFlavor.Rom24
            : AreaFlavor.Rot14;

    /// <summary>
    /// Returns a normalized copy of <paramref name="area"/>. ROT areas are
    /// returned unchanged; ROM areas get normalized mobile records.
    /// </summary>
    public static AreaFile Normalize(AreaFile area)
    {
        ArgumentNullException.ThrowIfNull(area);

        if (area.Flavor != AreaFlavor.Rom24 || area.Mobiles.Count == 0)
        {
            return area;
        }

        List<MobileData> mobiles = new(area.Mobiles.Count);
        foreach (MobileData mobile in area.Mobiles)
        {
            ulong affected = (ulong)mobile.AffectedBy;
            ulong shielded = (ulong)mobile.ShieldedBy;

            if ((affected & SanctuaryBit) != 0)
            {
                shielded |= (ulong)ShieldFlags.Sanctuary;
            }

            affected &= ~UnusedAffectedMask;

            mobiles.Add(mobile with
            {
                AffectedBy = (AffectedBy)affected,
                ShieldedBy = (ShieldFlags)shielded,
            });
        }

        return area with { Mobiles = mobiles };
    }
}
