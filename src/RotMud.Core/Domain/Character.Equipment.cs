using System.Runtime.CompilerServices;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

// Equipment and inventory: the carried list, the wear and unwear ports, and the carry ladder.
public sealed partial class Character
{
    // The cache is an index over the carried list, never a second source of truth. Every caller
    // write to GameObject.WearLoc goes through SetWearLoc; the constructor seeds it and
    // RebuildEquipment repairs the index after a save load or a clone.
    private readonly GameObject?[] _equipment = new GameObject?[WearSlots.Count];

    /// <summary>Head of the carried object list, linked through <see cref="GameObject.NextContent"/> and <see cref="GameObject.PrevContent"/>.</summary>
    public GameObject? Carrying { get; set; }

    /// <summary>Furniture currently occupied.</summary>
    public GameObject? On { get; set; }

    /// <summary>
    /// The object worn in one slot, the <c>get_eq_char</c> cache.
    /// </summary>
    /// <param name="slot">Slot from <see cref="WearSlots"/>.</param>
    /// <returns>The equipped object, or null when the slot is empty.</returns>
    /// <remarks>
    /// The source scans the carried list for a matching wear location. The cache is maintained
    /// by <see cref="Wear"/>, <see cref="Unwear"/>, <see cref="SetWearLoc"/>, and
    /// <see cref="RebuildEquipment"/>, so the lookup is one array index.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public GameObject? GetEquipment(int slot) => WearSlots.IsValid(slot) ? _equipment[slot] : null;

    /// <summary>
    /// Moves an object into a slot and updates the equipment cache.
    /// </summary>
    /// <param name="item">Carried object whose wear location is changing.</param>
    /// <param name="slot">New slot, or <see cref="WearSlots.None"/> to clear it.</param>
    /// <remarks>
    /// This is the only writer callers outside the domain use. The <see cref="GameObject"/>
    /// constructor seeds a new object with <see cref="WearSlots.None"/> and
    /// <see cref="RebuildEquipment"/> normalizes malformed entries. A valid slot already holding
    /// another object displaces that object to <see cref="WearSlots.None"/>, which keeps a
    /// malformed save from leaving two pieces in one slot. The caller must have attached
    /// <paramref name="item"/> to this character first.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void SetWearLoc(GameObject item, int slot)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!ReferenceEquals(item.CarriedBy, this))
        {
            return;
        }

        if (!WearSlots.IsValid(slot))
        {
            slot = WearSlots.None;
        }

        int previous = item.WearLoc;

        if (previous == slot
            && (slot == WearSlots.None || ReferenceEquals(_equipment[slot], item)))
        {
            return;
        }

        if (WearSlots.IsValid(previous) && ReferenceEquals(_equipment[previous], item))
        {
            _equipment[previous] = null;
        }

        item.WearLoc = slot;

        if (!WearSlots.IsValid(slot))
        {
            return;
        }

        if (_equipment[slot] is GameObject displaced && !ReferenceEquals(displaced, item))
        {
            displaced.WearLoc = WearSlots.None;
        }

        _equipment[slot] = item;
    }

    /// <summary>
    /// Rebuilds the equipment cache from the carried list, the repair path after a save load or
    /// a staff clone.
    /// </summary>
    /// <remarks>
    /// The first object carrying a slot wins, which is the order the source's <c>get_eq_char</c>
    /// scan returned. A later duplicate is normalized to <see cref="WearSlots.None"/> so the cache
    /// and the objects cannot disagree.
    /// </remarks>
    public void RebuildEquipment()
    {
        Array.Clear(_equipment);

        for (GameObject? item = Carrying; item is not null; item = item.NextContent)
        {
            int slot = item.WearLoc;

            if (!WearSlots.IsValid(slot))
            {
                item.WearLoc = WearSlots.None;
                continue;
            }

            if (_equipment[slot] is not null)
            {
                item.WearLoc = WearSlots.None;
                continue;
            }

            _equipment[slot] = item;
        }
    }

    /// <summary>
    /// Whether a character may use an object at all, the <c>clan_can_use</c>,
    /// <c>class_can_use</c>, and alignment tests at the top of <c>equip_char</c>.
    /// </summary>
    /// <param name="item">Object being considered.</param>
    /// <returns><see langword="true"/> when the object may be worn.</returns>
    /// <remarks>
    /// <para>
    /// An immortal passes everything, which is the source's <c>level &lt; LEVEL_IMMORTAL</c>
    /// gate around the whole block. A mobile has no clan or class to compare, so only the
    /// alignment flags apply to one.
    /// </para>
    /// <para>
    /// A clan or class of zero on the object means "anybody", and is why the two tests are
    /// written as plain equality rather than as a range check.
    /// </para>
    /// </remarks>
    public bool CanUse(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (Level >= Levels.Immortal)
        {
            return true;
        }

        ExtraFlags flags = item.ExtraFlags;
        AlignmentBand alignment = CombatMath.AlignmentOf(this);

        if (((flags & ExtraFlags.AntiEvil) != 0 && alignment == AlignmentBand.Evil)
            || ((flags & ExtraFlags.AntiGood) != 0 && alignment == AlignmentBand.Good)
            || ((flags & ExtraFlags.AntiNeutral) != 0 && alignment == AlignmentBand.Neutral))
        {
            return false;
        }

        return IsNpc
            || ((item.Clan == 0 || Clan == item.Clan)
                && (item.Prototype.Class == 0 || Class == item.Prototype.Class));
    }

    /// <summary>
    /// Puts an object in a slot, the <c>equip_char</c> port from <c>handler.c:1696</c>.
    /// </summary>
    /// <param name="item">Object to wear; it must already be carried.</param>
    /// <param name="slot">Slot from <see cref="WearSlots"/>.</param>
    /// <returns>Whether the object was equipped.</returns>
    /// <remarks>
    /// <para>
    /// Three things happen, in this order: the armour contribution of the piece is subtracted
    /// from the four armour slots, the slot is taken, and every affect the object carries is
    /// applied to the wearer. An enchanted object skips its prototype's list, because the
    /// instance list is then the whole truth.
    /// </para>
    /// <para>
    /// An object the wearer may not use is refused rather than equipped; the calling verb is
    /// what says so and drops it, because the source's zap writes to the room.
    /// </para>
    /// <para>
    /// An <c>ITEM_QUESTPOINT</c> object pays out here, before it is worn: the flag is cleared
    /// and the point banked. The wearer and the room are told by the calling verb, for the same
    /// reason the zap is.
    /// </para>
    /// </remarks>
    public bool Wear(GameObject item, int slot)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!CanUse(item))
        {
            return false;
        }

        if (!WearSlots.IsValid(slot)
            || !ReferenceEquals(item.CarriedBy, this)
            || GetEquipment(slot) is not null)
        {
            return false;
        }

        if ((item.ExtraFlags & ExtraFlags.QuestPoint) != 0 && !IsNpc)
        {
            item.ExtraFlags &= ~ExtraFlags.QuestPoint;
            QuestPoints++;
        }

        for (int armorSlot = 0; armorSlot < ArmorClass.Length; armorSlot++)
        {
            ArmorClass[armorSlot] -= CombatMath.ApplyArmorBonus(Level, item, slot, armorSlot);
        }

        SetWearLoc(item, slot);

        if (!item.Enchanted)
        {
            foreach (AffectData data in item.Prototype.Affects)
            {
                if (data.Location == ApplyLocations.SpellAffect)
                {
                    continue;
                }

                AffectEngine.Modify(this, AffectEngine.FromData(data), true);
            }
        }

        foreach (Affect affect in item.Affects)
        {
            if (affect.Location == ApplyLocations.SpellAffect)
            {
                AffectEngine.Add(this, affect);
            }
            else
            {
                AffectEngine.Modify(this, affect, true);
            }
        }

        if (item.ItemType == ItemTypes.Light && item.Value[2] != 0 && InRoom is not null)
        {
            InRoom.Light++;
        }

        return true;
    }

    /// <summary>
    /// Drops the wielded weapon when a strength change has left it too heavy, the check at the
    /// end of <c>affect_modify</c> (<c>handler.c:1078</c>).
    /// </summary>
    /// <returns>The weapon that was dropped, or null when the character can still lift it.</returns>
    /// <remarks>
    /// <para>
    /// The source runs this after every affect it applies, whatever the location, which is why a
    /// plain strength change is enough to cost a warrior their weapon. The threshold is
    /// <c>str_app[STR].wield * 10</c>, the same one <c>wear_obj</c> reads before a wield.
    /// </para>
    /// <para>
    /// A mobile never drops anything and a character with empty hands has nothing to check. The
    /// two lines the source writes need a sink, so the caller writes them and Core does not.
    /// </para>
    /// </remarks>
    public GameObject? DropOverweightWeapon()
    {
        if (IsNpc)
        {
            return null;
        }

        GameObject? wield = GetEquipment(WearSlots.Wield);

        if (wield is null
            || wield.TotalWeight <= AttributeTables.WieldWeight(GetCurrentStat(Stats.Strength)) * 10)
        {
            return null;
        }

        Unwear(wield);
        InRoom?.AddObject(wield);

        return wield;
    }

    /// <summary>
    /// Takes an object out of its slot, the <c>unequip_char</c> port from <c>handler.c:1765</c>.
    /// </summary>
    /// <param name="item">Object to remove.</param>
    /// <returns>Whether the object was worn.</returns>
    /// <remarks>
    /// The undo is exact rather than approximate: the armour contribution goes back, every
    /// affect the object laid on the wearer is removed, and the flag bits are re-checked
    /// afterwards so a bit another affect still carries survives. A spell affect the object
    /// created is removed by matching type, level, and location, which is how the source finds
    /// the character affect it made on equip.
    /// </remarks>
    public bool Unwear(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.WearLoc == WearSlots.None)
        {
            return false;
        }

        int slot = item.WearLoc;

        for (int armorSlot = 0; armorSlot < ArmorClass.Length; armorSlot++)
        {
            ArmorClass[armorSlot] += CombatMath.ApplyArmorBonus(Level, item, slot, armorSlot);
        }

        SetWearLoc(item, WearSlots.None);

        if (!item.Enchanted)
        {
            foreach (AffectData data in item.Prototype.Affects)
            {
                Affect affect = AffectEngine.FromData(data);

                if (affect.Location == ApplyLocations.SpellAffect)
                {
                    StripSpellAffects(affect);
                    continue;
                }

                AffectEngine.Modify(this, affect, false);
                AffectEngine.Check(this, affect.Where, affect.BitVector);
            }
        }

        foreach (Affect affect in item.Affects)
        {
            if (affect.Location == ApplyLocations.SpellAffect)
            {
                StripSpellAffects(affect);
                continue;
            }

            AffectEngine.Modify(this, affect, false);
            AffectEngine.Check(this, affect.Where, affect.BitVector);
        }

        if (item.ItemType == ItemTypes.Light
            && item.Value[2] != 0
            && InRoom is { } room
            && room.Light > 0)
        {
            room.Light--;
        }

        return true;
    }

    /// <summary>
    /// Removes the character affects an equipped object created for a spell affect template.
    /// </summary>
    /// <param name="template">Prototype or instance affect carrying the spell's type and level.</param>
    /// <remarks>
    /// The source walks the character's affect list looking for the same type, level, and
    /// <c>APPLY_SPELL_AFFECT</c> location, and removes each match. The list is collected first
    /// because removal mutates it.
    /// </remarks>
    private void StripSpellAffects(Affect template)
    {
        List<Affect> matches = [];

        foreach (Affect affect in Affects)
        {
            if (affect.Type == template.Type
                && affect.Level == template.Level
                && affect.Location == ApplyLocations.SpellAffect)
            {
                matches.Add(affect);
            }
        }

        foreach (Affect match in matches)
        {
            AffectEngine.Remove(this, match);
        }
    }

    /// <summary>Number of inventory slots the carried objects occupy, the <c>carry_number</c> total.</summary>
    public int CarryNumber
    {
        get
        {
            int number = 0;

            for (GameObject? item = Carrying; item is not null; item = item.NextContent)
            {
                number += item.TotalNumber;
            }

            return number;
        }
    }

    /// <summary>Total carried weight, the <c>get_carry_weight</c> port.</summary>
    public int CarryWeight
    {
        get
        {
            int weight = 0;

            for (GameObject? item = Carrying; item is not null; item = item.NextContent)
            {
                weight += item.TotalWeight;
            }

            return weight;
        }
    }

    /// <summary>
    /// How many objects the character can carry, the <c>can_carry_n</c> port.
    /// </summary>
    /// <remarks>
    /// Immortals are unlimited for practical purposes and a pet carries nothing, which are
    /// the source's two exceptions. Otherwise it is
    /// <c>MAX_WEAR + 2 * dex + level</c>.
    /// </remarks>
    public int CarryCapacityNumber
    {
        get
        {
            if (IsImmortal)
            {
                return 1000;
            }

            if (IsNpc && (Act & ActFlags.Pet) != 0)
            {
                return 0;
            }

            return WearSlots.Count + (2 * GetCurrentStat(Stats.Dexterity)) + Level;
        }
    }

    /// <summary>
    /// How much weight the character can carry, the <c>can_carry_w</c> port. Immortals and
    /// pets follow the same exceptions as <see cref="CarryCapacityNumber"/>.
    /// </summary>
    public int CarryCapacityWeight
    {
        get
        {
            if (IsImmortal)
            {
                return 10_000_000;
            }

            if (IsNpc && (Act & ActFlags.Pet) != 0)
            {
                return 0;
            }

            return (AttributeTables.CarryCapacity(GetCurrentStat(Stats.Strength)) * 10) + (Level * 25);
        }
    }

    /// <summary>
    /// Which carry limit taking one more of an object would break, the pair of tests
    /// <c>do_get</c> and its five copies each spelled out.
    /// </summary>
    /// <param name="item">Object being taken.</param>
    /// <returns><see cref="CarryLimit.None"/> when the pickup fits.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public CarryLimit CheckCarry(GameObject item) => CheckCarry(item, 1);

    /// <summary>
    /// Which carry limit taking <paramref name="count"/> of an object would break.
    /// </summary>
    /// <param name="item">Object being taken.</param>
    /// <param name="count">How many of it, for a shop's quantity or a container's contents.</param>
    /// <returns><see cref="CarryLimit.None"/> when the pickup fits.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <remarks>
    /// The count and the per-item figures multiply in <see cref="long"/>, because both are
    /// unbounded integers and a wrapped product would pass the gate it is meant to stop. The
    /// slot count is tested before the weight, as the source does.
    /// </remarks>
    public CarryLimit CheckCarry(GameObject item, long count)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (CarryNumber + (count * item.TotalNumber) > CarryCapacityNumber)
        {
            return CarryLimit.Count;
        }

        if (CarryWeight + (count * item.TotalWeight) > CarryCapacityWeight)
        {
            return CarryLimit.Weight;
        }

        return CarryLimit.None;
    }

    /// <summary>Links a carried object, mirroring <c>obj_to_char</c>.</summary>
    /// <param name="item">Detached object to carry.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void AddCarried(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        // obj_to_char unlinks the object from a room or container first, so a pick-up does
        // not leave it listed twice.
        item.Detach();
        GameObject? head = Carrying;
        item.NextContent = head;
        item.PrevContent = null;

        if (head is not null)
        {
            head.PrevContent = item;
        }

        Carrying = item;
        item.CarriedBy = this;
    }

    /// <summary>Unlinks a carried object, the <c>obj_from_char</c> port from <c>handler.c:1583</c>.</summary>
    /// <param name="item">Object currently carried by this character.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <remarks>
    /// <c>obj_from_char</c> reaches <c>unequip_char</c> before it unlinks, so an object that
    /// leaves the inventory leaves its slot too. Without that step a misaligned piece zapped to
    /// the floor, or any other drop that skips the verb, keeps its <see cref="GameObject.WearLoc"/>
    /// and still contributes its affects to the wearer; the next pick-up then looks already worn.
    /// </remarks>
    public void RemoveCarried(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!ReferenceEquals(item.CarriedBy, this))
        {
            return;
        }

        if (item.WearLoc != WearSlots.None)
        {
            Unwear(item);
        }

        if (item.PrevContent is GameObject previous)
        {
            previous.NextContent = item.NextContent;
        }
        else
        {
            Carrying = item.NextContent;
        }

        if (item.NextContent is GameObject next)
        {
            next.PrevContent = item.PrevContent;
        }

        item.NextContent = null;
        item.PrevContent = null;
        item.CarriedBy = null;
    }
}
