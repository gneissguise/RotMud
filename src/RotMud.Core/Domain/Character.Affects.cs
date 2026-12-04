using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

// The two affect vectors and the live affect list. Mutated through AffectEngine only.
public sealed partial class Character
{
    /// <summary>The <c>affected_by</c> vector.</summary>
    public AffectedBy AffectedBy { get; set; }

    /// <summary>The <c>shielded_by</c> vector, including sanctuary.</summary>
    public ShieldFlags ShieldedBy { get; set; }

    /// <summary>
    /// The live affect list, in the source's newest-first order.
    /// </summary>
    /// <remarks>
    /// Every entry holds a duration that counts down and a modifier that is already folded
    /// into <see cref="HitRoll"/>, <see cref="DamRoll"/>, <see cref="ArmorClass"/>, and
    /// <see cref="ModStats"/>, so nothing else needs to scan this list to find them.
    /// Mutated only through <c>RotMud.Core.Affects.AffectEngine</c>.
    /// </remarks>
    public List<Affect> Affects { get; } = [];

    /// <summary>
    /// Saving throw modifier, matching <c>char_data.saving_throw</c>. A lower value is better
    /// and the sign is inverted, which is why bless stores a negative modifier.
    /// </summary>
    public int SavingThrow { get; set; }

    /// <summary>
    /// Whether the weapon-drop check is already running for this character.
    /// </summary>
    /// <remarks>
    /// Transient runtime state. Dropping a weapon unwears it, and unwearing unapplies the
    /// weapon's affects, which is the re-entry the source guards against with a file-scope depth
    /// counter. Keeping the flag on the character makes the guard follow the character rather
    /// than the thread. It is never written to the save document.
    /// </remarks>
    public bool SuppressWeaponDrop { get; set; }
}
