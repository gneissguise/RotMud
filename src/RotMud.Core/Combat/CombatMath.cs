// Ported from RoT 1.4 (rot14-src/src/fight.c and rot14-src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Core.Combat;

/// <summary>How a victim reacts to a damage class, the <c>IS_*</c> answers of <c>check_immune</c>.</summary>
public enum DamageResponse
{
    /// <summary><c>IS_NORMAL</c>: no modifier.</summary>
    Normal = 0,

    /// <summary><c>IS_IMMUNE</c>: the blow does nothing.</summary>
    Immune = 1,

    /// <summary><c>IS_RESISTANT</c>: the blow loses a third.</summary>
    Resistant = 2,

    /// <summary><c>IS_VULNERABLE</c>: the blow gains a half.</summary>
    Vulnerable = 3,
}

/// <summary>
/// The arithmetic of a fight: attack rolls, armour, weapon skill, and immunities. Nothing
/// here sends text or rolls a message, so every rule is testable on its own.
/// </summary>
/// <remarks>
/// <para>
/// Ported from <c>one_hit</c> (<c>fight.c:526</c>), <c>check_immune</c>
/// (<c>handler.c:268</c>), <c>get_skill</c> (<c>handler.c:405</c>), and
/// <c>get_weapon_sn</c>/<c>get_weapon_skill</c> (<c>handler.c:525</c>).
/// </para>
/// <para>
/// <see cref="HitRoll"/>, <see cref="DamRoll"/>, and <see cref="ArmorRating"/> are the
/// <c>GET_HITROLL</c>, <c>GET_DAMROLL</c>, and <c>GET_AC</c> macros of <c>merc.h:2178</c>.
/// <c>affect_modify</c> writes <c>APPLY_HITROLL</c>, <c>APPLY_DAMROLL</c>, and
/// <c>APPLY_AC</c> straight into <c>ch-&gt;hitroll</c>, <c>ch-&gt;damroll</c>, and
/// <c>ch-&gt;armor[]</c>, so <see cref="Character.HitRoll"/>, <see cref="Character.DamRoll"/>,
/// and <see cref="Character.ArmorClass"/> already carry equipment and spells; what the macros
/// add on top is the strength and dexterity column of <c>str_app</c> and <c>dex_app</c>.
/// </para>
/// </remarks>
public static class CombatMath
{
    /// <summary><c>AC_PIERCE</c>: armour slot index in <c>char_data.armor</c>.</summary>
    public const int ArmorPierce = 0;

    /// <summary><c>AC_BASH</c>.</summary>
    public const int ArmorBash = 1;

    /// <summary><c>AC_SLASH</c>.</summary>
    public const int ArmorSlash = 2;

    /// <summary><c>AC_EXOTIC</c>.</summary>
    public const int ArmorExotic = 3;

    /// <summary>Every armour slot at its starting value, the <c>100</c> in <c>raw_kill</c>.</summary>
    public const int StartingArmor = 100;

    /// <summary>
    /// <c>interpolate</c> from <c>db.c:3627</c>: a straight line between a level zero value
    /// and a level 32 value.
    /// </summary>
    /// <param name="level">Character level.</param>
    /// <param name="valueAtZero">Value at level zero.</param>
    /// <param name="valueAtThirtyTwo">Value at level 32.</param>
    /// <returns>The interpolated value, truncated toward zero as C does.</returns>
    public static int Interpolate(int level, int valueAtZero, int valueAtThirtyTwo) =>
        valueAtZero + (level * (valueAtThirtyTwo - valueAtZero) / 32);

    /// <summary>
    /// The attack roll a character starts from, the first half of <c>one_hit</c>.
    /// </summary>
    /// <param name="attacker">Character attacking.</param>
    /// <returns>The thac0 before hitroll and weapon skill are applied.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attacker"/> is null.</exception>
    /// <remarks>
    /// A mobile picks its columns from its class act bits, with 20 and -4 as the plain
    /// fighter default. Players read <c>class_table</c>. Below zero the value is halved, and
    /// below -5 it is halved again after the -5 step, which is the curve that keeps a very
    /// high level attacker from becoming unbeatable.
    /// </remarks>
    public static int Thac0(Character attacker)
    {
        ArgumentNullException.ThrowIfNull(attacker);

        int atZero;
        int atThirtyTwo;

        if (attacker.IsNpc)
        {
            atZero = 20;
            atThirtyTwo = -4;

            if ((attacker.Act & ActFlags.Vampire) != 0)
            {
                atThirtyTwo = -30;
            }
            else if ((attacker.Act & ActFlags.Druid) != 0)
            {
                atThirtyTwo = 0;
            }
            else if ((attacker.Act & ActFlags.Ranger) != 0)
            {
                atThirtyTwo = -4;
            }
            else if ((attacker.Act & ActFlags.Warrior) != 0)
            {
                atThirtyTwo = -10;
            }
            else if ((attacker.Act & ActFlags.Thief) != 0)
            {
                atThirtyTwo = -4;
            }
            else if ((attacker.Act & ActFlags.Cleric) != 0)
            {
                atThirtyTwo = 2;
            }
            else if ((attacker.Act & ActFlags.Mage) != 0)
            {
                atThirtyTwo = 6;
            }
        }
        else
        {
            atZero = ClassTable.AttackAtZero(attacker.Class);
            atThirtyTwo = ClassTable.AttackAtThirtyTwo(attacker.Class);
        }

        int thac0 = Interpolate(attacker.Level, atZero, atThirtyTwo);

        if (thac0 < 0)
        {
            thac0 /= 2;
        }

        if (thac0 < -5)
        {
            thac0 = -5 + ((thac0 + 5) / 2);
        }

        return thac0;
    }

    /// <summary>
    /// The attack roll bonus a character swings with, the <c>GET_HITROLL</c> macro from
    /// <c>merc.h:2181</c>: the character's own hit roll plus <c>str_app[STR].tohit</c>.
    /// </summary>
    /// <param name="attacker">Character swinging.</param>
    /// <returns>The hit roll, strength included.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attacker"/> is null.</exception>
    public static int HitRoll(Character attacker)
    {
        ArgumentNullException.ThrowIfNull(attacker);

        return attacker.HitRoll + AttributeTables.HitRollBonus(attacker.GetCurrentStat(Stats.Strength));
    }

    /// <summary>
    /// The damage roll bonus a character swings with, the <c>GET_DAMROLL</c> macro from
    /// <c>merc.h:2183</c>: the character's own damage roll plus <c>str_app[STR].todam</c>.
    /// </summary>
    /// <param name="attacker">Character swinging.</param>
    /// <returns>The damage roll, strength included.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attacker"/> is null.</exception>
    public static int DamRoll(Character attacker)
    {
        ArgumentNullException.ThrowIfNull(attacker);

        return attacker.DamRoll + AttributeTables.DamageRollBonus(attacker.GetCurrentStat(Stats.Strength));
    }

    /// <summary>
    /// One armour slot as a hit roll tests it, the <c>GET_AC</c> macro and the
    /// <c>victim_ac</c> half of <c>one_hit</c>.
    /// </summary>
    /// <param name="victim">Character being hit.</param>
    /// <param name="slot">Slot from <see cref="ArmorPierce"/> to <see cref="ArmorExotic"/>.</param>
    /// <returns>The armour rating, or the exotic slot when the index is unknown.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="victim"/> is null.</exception>
    /// <remarks>
    /// The dexterity term is added here rather than by the caller because the source adds it
    /// before the <c>/10</c> the caller applies, and the two orders differ across the
    /// truncation on a negative rating. A sleeping or otherwise unaware defender loses the
    /// term, which is <c>IS_AWAKE</c> in <c>merc.h:2177</c>.
    /// </remarks>
    public static int ArmorRating(Character victim, int slot)
    {
        ArgumentNullException.ThrowIfNull(victim);

        if ((uint)slot >= (uint)victim.ArmorClass.Length)
        {
            slot = ArmorExotic;
        }

        int armor = (uint)slot < (uint)victim.ArmorClass.Length
            ? victim.ArmorClass[slot]
            : StartingArmor;

        return armor
            + (victim.IsAwake ? AttributeTables.DefensiveBonus(victim.GetCurrentStat(Stats.Dexterity)) : 0);
    }

    /// <summary>
    /// What one piece of armour contributes to one of the four armour slots, the
    /// <c>apply_ac</c> port from <c>handler.c:1629</c>.
    /// </summary>
    /// <param name="level">Wearer's level, used only by a clan object.</param>
    /// <param name="item">Object being worn.</param>
    /// <param name="wearSlot">Slot the object occupies, from <see cref="WearSlots"/>.</param>
    /// <param name="armorSlot">One of the four <c>AC_*</c> slots.</param>
    /// <returns>The amount to subtract from that armour slot, or zero.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <remarks>
    /// Only armour contributes. A body covering counts triple, a head or an about-cloak
    /// double, and everything else face value, all read out of the object's own
    /// <c>value[AC_*]</c> array. A clan-forged piece ignores its values and scales with the
    /// wearer instead, which is how clan armour keeps pace with the level it is worn at.
    /// </remarks>
    public static int ApplyArmorBonus(int level, GameObject item, int wearSlot, int armorSlot)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.ItemType != ItemTypes.Armor
            || (uint)armorSlot >= (uint)item.Value.Length)
        {
            return 0;
        }

        // A clan piece is worth the same on any body: five points a slot, four for exotic.
        if (item.Clan != 0)
        {
            return armorSlot == ArmorExotic ? level / 6 : (level / 6) + 5;
        }

        int value = item.Value[armorSlot];

        return wearSlot switch
        {
            WearSlots.Body => 3 * value,
            WearSlots.Head or WearSlots.About or WearSlots.Face => 2 * value,
            WearSlots.Legs
                or WearSlots.Feet
                or WearSlots.Hands
                or WearSlots.Arms
                or WearSlots.Shield
                or WearSlots.FingerLeft
                or WearSlots.FingerRight
                or WearSlots.NeckFirst
                or WearSlots.NeckSecond
                or WearSlots.Waist
                or WearSlots.WristLeft
                or WearSlots.WristRight
                or WearSlots.Hold => value,
            _ => 0,
        };
    }

    /// <summary>
    /// The armour slot a damage class tests, the <c>switch (dam_type)</c> in <c>one_hit</c>.
    /// </summary>
    /// <param name="damageClass">Damage class of the blow.</param>
    /// <returns>One of the four <c>AC_*</c> slots.</returns>
    public static int ArmorSlotFor(int damageClass) => damageClass switch
    {
        DamageClass.Pierce => ArmorPierce,
        DamageClass.Bash => ArmorBash,
        DamageClass.Slash => ArmorSlash,
        _ => ArmorExotic,
    };

    /// <summary>
    /// The armour total a player's <c>consider</c> compares, the sum of all four slots.
    /// </summary>
    /// <param name="character">Character to evaluate.</param>
    /// <returns>The sum of the four ratings.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// <c>do_consider</c> writes the four <c>GET_AC</c> terms out by hand, so the dexterity
    /// term lands four times in its answer. That is the source's arithmetic, not a slip here.
    /// </remarks>
    public static int ArmorTotal(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return ArmorRating(character, ArmorPierce)
            + ArmorRating(character, ArmorBash)
            + ArmorRating(character, ArmorSlash)
            + ArmorRating(character, ArmorExotic);
    }

    /// <summary>
    /// The skill a character's held weapon practises, the <c>get_weapon_sn</c> port.
    /// </summary>
    /// <param name="character">Character whose wielded object decides the skill.</param>
    /// <returns>
    /// A weapon skill slot, <see cref="CombatSkills.HandToHand"/> when nothing usable is
    /// wielded, or -1 for an exotic weapon.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static int WeaponSkillSlot(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        GameObject? wield = character.GetEquipment(WearSlots.Wield);

        if (wield is null || wield.ItemType != ItemTypes.Weapon)
        {
            return CombatSkills.HandToHand;
        }

        return WeaponTypes.SkillOf(wield.Value.Length > 0 ? wield.Value[0] : WeaponTypes.Exotic);
    }

    /// <summary>
    /// How well a character fights with the weapon in hand, the <c>get_weapon_skill</c>
    /// port, already clamped to the hundred point scale.
    /// </summary>
    /// <param name="character">Character to evaluate.</param>
    /// <returns>A percentage from 0 to 100.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static int WeaponSkillPercent(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return WeaponSkillPercent(character, WeaponSkillSlot(character));
    }

    /// <summary>
    /// How well a character fights with one weapon type, the two argument
    /// <c>get_weapon_skill</c> port that <c>disarm</c> needs.
    /// </summary>
    /// <param name="character">Character to evaluate.</param>
    /// <param name="slot">Weapon skill slot, or -1 for an exotic weapon.</param>
    /// <returns>A percentage from 0 to 100.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// Disarm compares three of these: the attacker's skill with their own weapon, the
    /// victim's skill with theirs, and the attacker's skill with the victim's weapon. A
    /// mobile derives all three from its level, a player reads the learned table.
    /// </remarks>
    public static int WeaponSkillPercent(Character character, int slot)
    {
        ArgumentNullException.ThrowIfNull(character);

        int skill;

        if (character.IsNpc)
        {
            if (slot == -1)
            {
                skill = 3 * character.Level;
            }
            else if (slot == CombatSkills.HandToHand)
            {
                skill = 40 + (2 * character.Level);
            }
            else
            {
                skill = 40 + (5 * character.Level / 2);
            }
        }
        else
        {
            skill = slot == -1 ? 3 * character.Level : character.GetLearned(slot);
        }

        return Math.Clamp(skill, 0, 100);
    }

    /// <summary>
    /// A character's chance with one skill, the <c>get_skill</c> port
    /// (<c>handler.c:405</c>).
    /// </summary>
    /// <param name="character">Character to evaluate.</param>
    /// <param name="skill">Skill slot from <see cref="CombatSkills"/>.</param>
    /// <returns>A percentage from 0 to 100.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// A player below the skill's level for their class has no chance at all, and above it
    /// uses the learned table. A mobile derives the chance from its level and its class act
    /// bits instead, because it has no learned table. Daze knocks a spell in half and a
    /// skill down to two thirds, and a drunk character above ten loses a tenth of whatever is
    /// left, both as the source does.
    /// </remarks>
    public static int SkillPercent(Character character, int skill)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (skill < 0 || skill >= SkillTable.Count)
        {
            return 0;
        }

        int percent;

        if (!character.IsNpc)
        {
            percent = character.Level < SkillTable.LevelOf(skill, character.Class)
                ? 0
                : character.GetLearned(skill);
        }
        else
        {
            percent = MobileSkill(character, skill);
        }

        if (character.Daze > 0)
        {
            percent = SkillTable.IsSpell(skill) ? percent / 2 : 2 * percent / 3;
        }

        if (character.Conditions[Conditions.Drunk] > 10)
        {
            percent = 9 * percent / 10;
        }

        return Math.Clamp(percent, 0, 100);
    }

    /// <summary>
    /// Whether two characters fight as one group, the <c>is_same_group</c> port
    /// (<c>act_comm.c:3232</c>).
    /// </summary>
    /// <param name="first">First character.</param>
    /// <param name="second">Second character.</param>
    /// <returns>Whether both resolve to the same leader.</returns>
    public static bool IsSameGroup(Character? first, Character? second)
    {
        if (first is null || second is null)
        {
            return false;
        }

        return ReferenceEquals(first.Leader ?? first, second.Leader ?? second);
    }

    /// <summary>
    /// How a victim answers a damage class, the <c>check_immune</c> port
    /// (<c>handler.c:268</c>).
    /// </summary>
    /// <param name="victim">Character being hit.</param>
    /// <param name="damageClass">Damage class of the blow.</param>
    /// <returns>The reaction the damage pipeline applies.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="victim"/> is null.</exception>
    /// <remarks>
    /// The weapon and magic bits are tested first and give the default answer; a class
    /// specific bit then replaces it outright. Because the specific chain returns its own
    /// result, a vulnerability can outrank a broad immunity, which is the source's
    /// behaviour rather than an oversight.
    /// </remarks>
    public static DamageResponse CheckImmunity(Character victim, int damageClass)
    {
        ArgumentNullException.ThrowIfNull(victim);

        if (damageClass == DamageClass.None)
        {
            return DamageResponse.Normal;
        }

        DamageResponse response = DamageResponse.Normal;

        if (DamageClass.IsWeaponAttack(damageClass))
        {
            if ((victim.Immunity & ImmunityFlags.Weapon) != 0)
            {
                response = DamageResponse.Immune;
            }
            else if ((victim.Resistance & ResistanceFlags.Weapon) != 0)
            {
                response = DamageResponse.Resistant;
            }
            else if ((victim.Vulnerability & VulnerabilityFlags.Weapon) != 0)
            {
                response = DamageResponse.Vulnerable;
            }
        }
        else
        {
            if ((victim.Immunity & ImmunityFlags.Magic) != 0)
            {
                response = DamageResponse.Immune;
            }
            else if ((victim.Resistance & ResistanceFlags.Magic) != 0)
            {
                response = DamageResponse.Resistant;
            }
            else if ((victim.Vulnerability & VulnerabilityFlags.Magic) != 0)
            {
                response = DamageResponse.Vulnerable;
            }
        }

        if (!TryGetBits(damageClass, out ImmunityFlags immunityBit, out ResistanceFlags resistBit, out VulnerabilityFlags vulnerabilityBit))
        {
            return response;
        }

        // The specific bit chain starts empty and replaces the broad answer outright when it
        // fires, which is why a vulnerability can outrank an immunity: the source returns the
        // specific result, not a blend of the two.
        if ((victim.Immunity & immunityBit) != 0)
        {
            return DamageResponse.Immune;
        }

        if ((victim.Resistance & resistBit) != 0)
        {
            return DamageResponse.Resistant;
        }

        return (victim.Vulnerability & vulnerabilityBit) != 0
            ? DamageResponse.Vulnerable
            : response;
    }

    /// <summary>Whether a character is good, evil, or neither, the <c>IS_GOOD</c> family.</summary>
    /// <param name="character">Character to test.</param>
    /// <returns>The alignment band.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static AlignmentBand AlignmentOf(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return character.Alignment switch
        {
            >= 350 => AlignmentBand.Good,
            <= -350 => AlignmentBand.Evil,
            _ => AlignmentBand.Neutral,
        };
    }

    private static int MobileSkill(Character mobile, int skill)
    {
        if (SkillTable.IsSpell(skill))
        {
            return 40 + mobile.Level;
        }

        if (skill == CombatSkills.Sneak || skill == CombatSkills.Hide)
        {
            return mobile.Level + 20;
        }

        if (skill == CombatSkills.Dodge && (mobile.Offense & OffenseFlags.Dodge) != 0)
        {
            return mobile.Level;
        }

        if (skill == CombatSkills.Parry && (mobile.Offense & OffenseFlags.Parry) != 0)
        {
            return mobile.Level;
        }

        if (skill == CombatSkills.ShieldBlock)
        {
            return 10 + mobile.Level;
        }

        if (skill == CombatSkills.SecondAttack && HasAnyAct(
            mobile,
            ActFlags.Warrior | ActFlags.Thief | ActFlags.Ranger | ActFlags.Druid))
        {
            return 10 + (3 * (mobile.Level / 2));
        }

        if (skill == CombatSkills.ThirdAttack && (mobile.Act & ActFlags.Warrior) != 0)
        {
            return (2 * mobile.Level) - 40;
        }

        if (skill == CombatSkills.HandToHand)
        {
            return 40 + mobile.Level;
        }

        if (skill == CombatSkills.Trip && (mobile.Offense & OffenseFlags.Trip) != 0)
        {
            return 10 + (3 * (mobile.Level / 2));
        }

        if (skill == CombatSkills.Bash && (mobile.Offense & OffenseFlags.Bash) != 0)
        {
            return 10 + (3 * (mobile.Level / 2));
        }

        if (skill == CombatSkills.Stun
            && (mobile.Offense & OffenseFlags.Bash) != 0
            && (mobile.Act & ActFlags.Warrior) != 0)
        {
            return mobile.Level / 2;
        }

        if (skill == CombatSkills.Disarm && HasAnyAct(
            mobile,
            ActFlags.Warrior | ActFlags.Thief | ActFlags.Vampire))
        {
            return 20 + (3 * (mobile.Level / 2));
        }

        if (skill == CombatSkills.Berserk && (mobile.Offense & OffenseFlags.Berserk) != 0)
        {
            return 3 * (mobile.Level / 2);
        }

        if (skill == CombatSkills.Kick)
        {
            return 10 + (3 * (mobile.Level / 2));
        }

        if (skill == CombatSkills.Backstab && HasAnyAct(
            mobile,
            ActFlags.Thief | ActFlags.Ranger | ActFlags.Vampire))
        {
            return 20 + mobile.Level;
        }

        if (skill == CombatSkills.DualWield && HasAnyAct(
            mobile,
            ActFlags.Thief | ActFlags.Ranger | ActFlags.Warrior))
        {
            return 20 + mobile.Level;
        }

        if (skill == CombatSkills.Circle && (mobile.Act & ActFlags.Thief) != 0)
        {
            return 10 + mobile.Level;
        }

        if (skill == CombatSkills.Rescue)
        {
            return mobile.Level / 4;
        }

        if (skill == CombatSkills.Recall)
        {
            return 40 + (mobile.Level / 2);
        }

        if (skill == CombatSkills.Sword
            || skill == CombatSkills.Dagger
            || skill == CombatSkills.Spear
            || skill == CombatSkills.Mace
            || skill == CombatSkills.Axe
            || skill == CombatSkills.Flail
            || skill == CombatSkills.Whip
            || skill == CombatSkills.Polearm)
        {
            return 40 + (5 * (mobile.Level / 2) / 2);
        }

        return 0;
    }

    private static bool HasAnyAct(Character character, ActFlags flags) => (character.Act & flags) != 0;

    private static bool TryGetBits(
        int damageClass,
        out ImmunityFlags immunity,
        out ResistanceFlags resistance,
        out VulnerabilityFlags vulnerability)
    {
        switch (damageClass)
        {
            case DamageClass.Bash:
                immunity = ImmunityFlags.Bash;
                resistance = ResistanceFlags.Bash;
                vulnerability = VulnerabilityFlags.Bash;
                return true;

            case DamageClass.Pierce:
                immunity = ImmunityFlags.Pierce;
                resistance = ResistanceFlags.Pierce;
                vulnerability = VulnerabilityFlags.Pierce;
                return true;

            case DamageClass.Slash:
                immunity = ImmunityFlags.Slash;
                resistance = ResistanceFlags.Slash;
                vulnerability = VulnerabilityFlags.Slash;
                return true;

            case DamageClass.Fire:
                immunity = ImmunityFlags.Fire;
                resistance = ResistanceFlags.Fire;
                vulnerability = VulnerabilityFlags.Fire;
                return true;

            case DamageClass.Cold:
                immunity = ImmunityFlags.Cold;
                resistance = ResistanceFlags.Cold;
                vulnerability = VulnerabilityFlags.Cold;
                return true;

            case DamageClass.Lightning:
                immunity = ImmunityFlags.Lightning;
                resistance = ResistanceFlags.Lightning;
                vulnerability = VulnerabilityFlags.Lightning;
                return true;

            case DamageClass.Acid:
                immunity = ImmunityFlags.Acid;
                resistance = ResistanceFlags.Acid;
                vulnerability = VulnerabilityFlags.Acid;
                return true;

            case DamageClass.Poison:
                immunity = ImmunityFlags.Poison;
                resistance = ResistanceFlags.Poison;
                vulnerability = VulnerabilityFlags.Poison;
                return true;

            case DamageClass.Negative:
                immunity = ImmunityFlags.Negative;
                resistance = ResistanceFlags.Negative;
                vulnerability = VulnerabilityFlags.Negative;
                return true;

            case DamageClass.Holy:
                immunity = ImmunityFlags.Holy;
                resistance = ResistanceFlags.Holy;
                vulnerability = VulnerabilityFlags.Holy;
                return true;

            case DamageClass.Energy:
                immunity = ImmunityFlags.Energy;
                resistance = ResistanceFlags.Energy;
                vulnerability = VulnerabilityFlags.Energy;
                return true;

            case DamageClass.Mental:
                immunity = ImmunityFlags.Mental;
                resistance = ResistanceFlags.Mental;
                vulnerability = VulnerabilityFlags.Mental;
                return true;

            case DamageClass.Disease:
                immunity = ImmunityFlags.Disease;
                resistance = ResistanceFlags.Disease;
                vulnerability = VulnerabilityFlags.Disease;
                return true;

            case DamageClass.Drowning:
                immunity = ImmunityFlags.Drowning;
                resistance = ResistanceFlags.Drowning;
                vulnerability = VulnerabilityFlags.Drowning;
                return true;

            case DamageClass.Light:
                immunity = ImmunityFlags.Light;
                resistance = ResistanceFlags.Light;
                vulnerability = VulnerabilityFlags.Light;
                return true;

            case DamageClass.Charm:
                immunity = ImmunityFlags.Charm;
                resistance = ResistanceFlags.Charm;
                vulnerability = VulnerabilityFlags.Charm;
                return true;

            case DamageClass.Sound:
                immunity = ImmunityFlags.Sound;
                resistance = ResistanceFlags.Sound;
                vulnerability = VulnerabilityFlags.Sound;
                return true;

            default:
                immunity = ImmunityFlags.None;
                resistance = ResistanceFlags.None;
                vulnerability = VulnerabilityFlags.None;
                return false;
        }
    }
}

/// <summary>The three bands <c>IS_GOOD</c>, <c>IS_EVIL</c>, and <c>IS_NEUTRAL</c> select.</summary>
public enum AlignmentBand
{
    /// <summary><c>IS_EVIL</c>: below -350.</summary>
    Evil = 0,

    /// <summary><c>IS_NEUTRAL</c>: between -350 and 350.</summary>
    Neutral = 1,

    /// <summary><c>IS_GOOD</c>: above 350.</summary>
    Good = 2,
}
