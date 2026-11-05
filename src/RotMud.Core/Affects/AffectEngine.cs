// Ported from RoT 1.4 (ROT1_4Src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Core.Affects;

/// <summary>
/// The affect list operations from <c>handler.c</c>: <c>affect_to_char</c>,
/// <c>affect_remove</c>, <c>affect_join</c>, <c>affect_strip</c>, <c>affect_find</c>,
/// <c>affect_check</c>, and <c>affect_modify</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// An affect does two things: it sets a flag bit on one of the character's vectors, and it
/// adds a modifier to one field. Both happen on the way in and are undone on the way out, so
/// the character's live numbers always reflect the affects currently on them. That is why
/// <c>CombatMath.HitRoll</c>, <c>CombatMath.DamRoll</c>, and <c>CombatMath.ArmorRating</c>
/// read the fields directly rather than looking for affects themselves.
/// </para>
/// <para>
/// An object carries affects the same way, in <see cref="GameObject.Affects"/> for the ones a
/// spell laid on this instance and in <see cref="ObjectData.Affects"/> for the ones every copy
/// shares. Wearing an object applies them to the wearer and taking it off undoes them, which is
/// why <see cref="FromData"/> exists: the prototype stores a flat record and the live engine
/// wants the runtime node.
/// </para>
/// </remarks>
public static class AffectEngine
{
    /// <summary>
    /// Adds an affect and applies it, the <c>affect_to_char</c> port.
    /// </summary>
    /// <param name="character">Character receiving the affect.</param>
    /// <param name="affect">Affect to add; the list keeps its own copy.</param>
    /// <returns>The stored affect, which is the one a caller should later remove.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static Affect Add(Character character, Affect affect)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(affect);

        Affect stored = affect.Clone();
        character.Affects.Insert(0, stored);
        Modify(character, stored, true);
        return stored;
    }

    /// <summary>
    /// Removes an affect and undoes it, the <c>affect_remove</c> port.
    /// </summary>
    /// <param name="character">Character carrying the affect.</param>
    /// <param name="affect">Affect to remove.</param>
    /// <returns>Whether it was found and removed.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// The flag bits are re-checked afterwards, because a second affect may carry the same
    /// bit and the character must keep it.
    /// </remarks>
    public static bool Remove(Character character, Affect affect)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(affect);

        if (!character.Affects.Remove(affect))
        {
            return false;
        }

        Modify(character, affect, false);
        Check(character, affect.Where, affect.BitVector);
        return true;
    }

    /// <summary>
    /// Removes the affect at a known index and undoes it, for a caller already walking the list.
    /// </summary>
    /// <param name="character">Character carrying the affect.</param>
    /// <param name="index">Position in <see cref="Character.Affects"/>.</param>
    /// <returns>Whether an affect was removed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// <see cref="Remove"/> scans for the reference, which a tick that expires several buffs turns
    /// into a quadratic walk. The aging loop already has the index, so it removes by it.
    /// </remarks>
    public static bool RemoveAt(Character character, int index)
    {
        ArgumentNullException.ThrowIfNull(character);

        if ((uint)index >= (uint)character.Affects.Count)
        {
            return false;
        }

        Affect affect = character.Affects[index];
        character.Affects.RemoveAt(index);
        Modify(character, affect, false);
        Check(character, affect.Where, affect.BitVector);
        return true;
    }

    /// <summary>
    /// Adds an affect to an object, the <c>affect_to_obj</c> port.
    /// </summary>
    /// <param name="item">Object receiving the affect.</param>
    /// <param name="affect">Affect to add; the list keeps its own copy.</param>
    /// <returns>The stored affect, which is the one a caller should later remove.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// Nothing is applied to anybody here: an object affect changes the wearer only when the
    /// object is worn, so this is a list insert and the equip path does the arithmetic.
    /// </remarks>
    public static Affect AddToObject(GameObject item, Affect affect)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(affect);

        Affect stored = affect.Clone();
        item.Affects.Insert(0, stored);
        ApplyObjectBits(item, stored, add: true);

        return stored;
    }

    /// <summary>Removes an affect from an object, the <c>affect_remove_obj</c> port.</summary>
    /// <param name="item">Object losing the affect.</param>
    /// <param name="affect">Affect to remove.</param>
    /// <returns>Whether it was found and removed.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static bool RemoveFromObject(GameObject item, Affect affect)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(affect);

        if (!item.Affects.Remove(affect))
        {
            return false;
        }

        bool worn = item.CarriedBy is not null && item.WearLoc != WearSlots.None;

        if (worn)
        {
            Modify(item.CarriedBy!, affect, add: false);
        }

        ApplyObjectBits(item, affect, add: false);

        if (worn)
        {
            Check(item.CarriedBy!, affect.Where, affect.BitVector);
        }

        return true;
    }

    /// <summary>
    /// Sets or clears the bits an object affect carries on the object itself.
    /// </summary>
    /// <param name="item">Object being changed.</param>
    /// <param name="affect">Affect arriving or leaving.</param>
    /// <param name="add">Whether the affect is arriving or leaving.</param>
    /// <remarks>
    /// A <c>TO_OBJECT</c> affect owns an extra flag, which is how <c>bless</c> decides that an
    /// object is already blessed without scanning the affect list. A <c>TO_WEAPON</c> affect
    /// reaches the weapon flags in <c>value[4]</c> instead, and only on an actual weapon.
    /// </remarks>
    private static void ApplyObjectBits(GameObject item, Affect affect, bool add)
    {
        if (affect.BitVector == 0)
        {
            return;
        }

        switch (affect.Where)
        {
            case AffectWhere.Object:
                ExtraFlags flags = (ExtraFlags)affect.BitVector;
                item.ExtraFlags = add ? item.ExtraFlags | flags : item.ExtraFlags & ~flags;
                break;

            case AffectWhere.Weapon:
                if (item.ItemType == ItemTypes.Weapon && item.Value.Length > 4)
                {
                    int bits = (int)affect.BitVector;
                    item.Value[4] = add ? item.Value[4] | bits : item.Value[4] & ~bits;
                }

                break;

            default:
                break;
        }
    }

    /// <summary>Finds an object's first affect of a given skill.</summary>
    /// <param name="item">Object to scan.</param>
    /// <param name="skill">Skill slot that created the affect.</param>
    /// <returns>The affect, or null when the object does not carry it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public static Affect? FindOnObject(GameObject item, int skill)
    {
        ArgumentNullException.ThrowIfNull(item);

        foreach (Affect affect in item.Affects)
        {
            if (affect.Type == skill)
            {
                return affect;
            }
        }

        return null;
    }

    /// <summary>
    /// Turns a stored prototype affect into the runtime node the engine works with.
    /// </summary>
    /// <param name="data">Record read from an area file.</param>
    /// <returns>A live affect with the same fields.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
    /// <remarks>
    /// The prototype's duration is -1 for a permanent apply, and the equip path never ages it,
    /// so the value is carried through untouched.
    /// </remarks>
    public static Affect FromData(AffectData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        return new Affect
        {
            Where = data.Where,
            Type = data.Type,
            Level = data.Level,
            Duration = data.Duration,
            Location = data.Location,
            Modifier = data.Modifier,
            BitVector = data.BitVector,
        };
    }

    /// <summary>Finds the first affect of a given skill, the <c>affect_find</c> port.</summary>
    /// <param name="character">Character to scan.</param>
    /// <param name="skill">Skill slot that created the affect.</param>
    /// <returns>The affect, or null when the character does not have it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static Affect? Find(Character character, int skill)
    {
        ArgumentNullException.ThrowIfNull(character);

        foreach (Affect affect in character.Affects)
        {
            if (affect.Type == skill)
            {
                return affect;
            }
        }

        return null;
    }

    /// <summary>Whether a character carries an affect of a given skill, the <c>is_affected</c> port.</summary>
    /// <param name="character">Character to scan.</param>
    /// <param name="skill">Skill slot that created the affect.</param>
    /// <returns>Whether any affect has that type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static bool IsAffected(Character character, int skill) => Find(character, skill) is not null;

    /// <summary>Removes every affect of a given skill, the <c>affect_strip</c> port.</summary>
    /// <param name="character">Character to strip.</param>
    /// <param name="skill">Skill slot to strip.</param>
    /// <returns>How many affects were removed.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static int Strip(Character character, int skill)
    {
        ArgumentNullException.ThrowIfNull(character);

        int removed = 0;

        for (int index = character.Affects.Count - 1; index >= 0; index--)
        {
            Affect affect = character.Affects[index];

            if (affect.Type == skill && character.Affects.Remove(affect))
            {
                Modify(character, affect, false);
                Check(character, affect.Where, affect.BitVector);
                removed++;
            }
        }

        return removed;
    }

    /// <summary>
    /// Adds an affect or strengthens the one already there, the <c>affect_join</c> port.
    /// </summary>
    /// <param name="character">Character receiving the affect.</param>
    /// <param name="affect">Affect to add.</param>
    /// <returns>The stored affect.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// The level averages with the old one, the durations and modifiers add, and the old
    /// affect is removed before the merged one goes on. Averaging the level is why a long
    /// string of small hits does not raise an effect's power indefinitely.
    /// </remarks>
    public static Affect Join(Character character, Affect affect)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(affect);

        Affect existing = affect.Clone();
        Affect? old = Find(character, affect.Type);

        if (old is not null)
        {
            existing.Level = (affect.Level + old.Level) / 2;
            existing.Duration += old.Duration;
            existing.Modifier += old.Modifier;
            Remove(character, old);
        }

        return Add(character, existing);
    }

    /// <summary>
    /// Re-applies a flag bit if any affect or worn object still carries it, the
    /// <c>affect_check</c> port.
    /// </summary>
    /// <param name="character">Character to re-check.</param>
    /// <param name="where">Vector the removed affect targeted.</param>
    /// <param name="vector">Bit that was cleared.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// Only character affects are scanned; equipment affects join this scan when object
    /// affects land.
    /// </remarks>
    public static void Check(Character character, AffectWhere where, ulong vector)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (where is AffectWhere.Object or AffectWhere.Weapon || vector == 0)
        {
            return;
        }

        foreach (Affect affect in character.Affects)
        {
            if (affect.Where == where && affect.BitVector == vector)
            {
                SetBit(character, where, vector);
                return;
            }
        }
    }

    /// <summary>
    /// Applies or unapplies one affect's flag bit and modifier, the <c>affect_modify</c> port.
    /// </summary>
    /// <param name="character">Character to change.</param>
    /// <param name="affect">Affect being added or removed.</param>
    /// <param name="add">Whether the affect is arriving or leaving.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void Modify(Character character, Affect affect, bool add)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(affect);

        int modifier = add ? affect.Modifier : -affect.Modifier;

        if (add)
        {
            SetBit(character, affect.Where, affect.BitVector);
        }
        else
        {
            ClearBit(character, affect.Where, affect.BitVector);
        }

        switch (affect.Location)
        {
            case ApplyLocations.Strength:
                AddModStat(character, Stats.Strength, modifier);
                break;

            case ApplyLocations.Dexterity:
                AddModStat(character, Stats.Dexterity, modifier);
                break;

            case ApplyLocations.Intelligence:
                AddModStat(character, Stats.Intelligence, modifier);
                break;

            case ApplyLocations.Wisdom:
                AddModStat(character, Stats.Wisdom, modifier);
                break;

            case ApplyLocations.Constitution:
                AddModStat(character, Stats.Constitution, modifier);
                break;

            case ApplyLocations.Sex:
                character.Sex += modifier;

                // Lifting a sex change that lands outside the three sexes returns the character to
                // their own, which is the guard the source keeps on the removal side only.
                if (!add && character.Sex is < 0 or > 2)
                {
                    character.Sex = character.IsNpc ? 0 : character.TrueSex;
                }

                break;

            case ApplyLocations.Mana:
                character.Vitals.MaxMana = (short)Math.Clamp(character.Vitals.MaxMana + modifier, short.MinValue, short.MaxValue);
                break;

            case ApplyLocations.Hit:
                character.Vitals.MaxHit = (short)Math.Clamp(character.Vitals.MaxHit + modifier, short.MinValue, short.MaxValue);
                break;

            case ApplyLocations.Move:
                character.Vitals.MaxMove = (short)Math.Clamp(character.Vitals.MaxMove + modifier, short.MinValue, short.MaxValue);
                break;

            case ApplyLocations.ArmorClass:
                for (int slot = 0; slot < character.ArmorClass.Length; slot++)
                {
                    character.ArmorClass[slot] += modifier;
                }

                break;

            case ApplyLocations.HitRoll:
                character.HitRoll += modifier;
                break;

            case ApplyLocations.DamRoll:
                character.DamRoll += modifier;
                break;

            case ApplyLocations.Saves:
            case ApplyLocations.SavingRod:
            case ApplyLocations.SavingPetrification:
            case ApplyLocations.SavingBreath:
            case ApplyLocations.SavingSpell:
                character.SavingThrow += modifier;
                break;

            case ApplyLocations.None:
            case ApplyLocations.Class:
            case ApplyLocations.Level:
            case ApplyLocations.Age:
            case ApplyLocations.Height:
            case ApplyLocations.Weight:
            case ApplyLocations.Gold:
            case ApplyLocations.Experience:
            case ApplyLocations.SpellAffect:
                break;

            default:
                break;
        }
    }

    /// <summary>
    /// Sets a bit on the vector an affect targets.
    /// </summary>
    /// <param name="character">Character to change.</param>
    /// <param name="where">Vector to change.</param>
    /// <param name="vector">Bits to set.</param>
    public static void SetBit(Character character, AffectWhere where, ulong vector)
    {
        ArgumentNullException.ThrowIfNull(character);

        switch (where)
        {
            case AffectWhere.Affects:
                character.AffectedBy |= (AffectedBy)vector;
                break;

            case AffectWhere.Immune:
                character.Immunity |= (ImmunityFlags)vector;
                break;

            case AffectWhere.Resist:
                character.Resistance |= (ResistanceFlags)vector;
                break;

            case AffectWhere.Vulnerable:
                character.Vulnerability |= (VulnerabilityFlags)vector;
                break;

            case AffectWhere.Shields:
                character.ShieldedBy |= (ShieldFlags)vector;
                break;

            default:
                break;
        }
    }

    /// <summary>
    /// Clears a bit on the vector an affect targets.
    /// </summary>
    /// <param name="character">Character to change.</param>
    /// <param name="where">Vector to change.</param>
    /// <param name="vector">Bits to clear.</param>
    public static void ClearBit(Character character, AffectWhere where, ulong vector)
    {
        ArgumentNullException.ThrowIfNull(character);

        switch (where)
        {
            case AffectWhere.Affects:
                character.AffectedBy &= ~(AffectedBy)vector;
                break;

            case AffectWhere.Immune:
                character.Immunity &= ~(ImmunityFlags)vector;
                break;

            case AffectWhere.Resist:
                character.Resistance &= ~(ResistanceFlags)vector;
                break;

            case AffectWhere.Vulnerable:
                character.Vulnerability &= ~(VulnerabilityFlags)vector;
                break;

            case AffectWhere.Shields:
                character.ShieldedBy &= ~(ShieldFlags)vector;
                break;

            default:
                break;
        }
    }

    private static void AddModStat(Character character, int stat, int modifier)
    {
        if (character.ModStats.Length == Stats.Count)
        {
            character.ModStats[stat] += modifier;
        }
    }
}
