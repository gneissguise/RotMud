using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_wear</c> port from <c>act_obj.c:2506</c> and its <c>wear_obj</c> helper, shared
/// by the <c>wear</c>, <c>wield</c>, and <c>hold</c> table rows.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The slot ladder is the source's order: light, finger, neck, torso, face, head, legs,
/// feet, hands, arms, shield, about, waist, wrist, wield, hold, float. A slot that is
/// already full is cleared first when the player named the object, and refused when
/// <c>wear all</c> is running, which is what <c>fReplace</c> means.
/// </para>
/// <para>
/// A shield and a two-handed weapon cannot share a body that needs two hands, and the class
/// exemption is the source's: mage and wizard are never refused, and cleric, priest, and strider
/// stop being refused at level 50, 25, and 50. An exempt character levitates the piece in front
/// of them instead of wearing it.
/// </para>
/// <para>
/// Wielding a weapon ends with a verdict on the wearer's skill with it, which is the one place
/// the source tells a player where they stand. Hand to hand never reaches it, and an exotic
/// weapon reads the level based figure the mobile branch uses.
/// </para>
/// </remarks>
public static class WearCommand
{
    /// <summary>Runs <c>wear</c>, <c>wield</c>, or <c>hold</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object name, or <c>all</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Wear, wield, or hold what?");
            return;
        }

        if (word.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            GameObject? item = character.Carrying;

            while (item is not null)
            {
                GameObject? next = item.NextContent;

                if (item.WearLoc == WearSlots.None && Visibility.CanSeeObject(character, item))
                {
                    WearOne(context, character, item, false);
                }

                item = next;
            }

            return;
        }

        GameObject? found = ObjectSearch.FindCarriedUnworn(character, word);

        if (found is null)
        {
            SendToCharacter.WriteLine(context, "You do not have that item.");
            return;
        }

        WearOne(context, character, found, true);
    }

    /// <summary>
    /// Puts one already-carried object in the first slot it accepts, the <c>wear_obj</c> call
    /// <c>mpoload</c> makes when its third argument is <c>W</c>.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object the character is already carrying.</param>
    /// <remarks>
    /// The MobProg statement needs the ladder without the keyword search, because it loaded the
    /// object a moment earlier and knows exactly which one it means.
    /// </remarks>
    internal static void Wear(in CommandContext context, GameObject item) =>
        WearOne(context, context.Character, item, replace: true);

    /// <summary>
    /// Puts one object in the right slot, the <c>wear_obj</c> ladder.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character getting dressed.</param>
    /// <param name="item">Object to wear.</param>
    /// <param name="replace">Whether an occupied slot may be cleared.</param>
    private static void WearOne(
        in CommandContext context,
        Character character,
        GameObject item,
        bool replace)
    {
        if (IsTooHighLevel(character, item))
        {
            SendToCharacter.WriteLine(
                context,
                "You must be level " + VerbText.Number(item.Level) + " to use this object.");
            Act.Write(context, "$n tries to use $p, but is too inexperienced.", ActTarget.ToRoom, null, item);
            return;
        }

        if (!character.CanUse(item))
        {
            // The source zaps the piece inside equip_char, after the wear line; the port
            // refuses before the ladder because Character.Wear owns the check and the ladder
            // would otherwise have to repeat it at seven call sites. The two lines are
            // equip_char's own (handler.c:1722), which differ from the pair group_gain writes
            // when a kill reveals that a worn piece is misaligned.
            Act.Write(context, "{RYou are {Yzapped {Rby $p and drop it.{x", ActTarget.ToChar, null, item);
            Act.Write(context, "{R$n is {Yzapped {Rby $p and drops it.{x", ActTarget.ToRoom, null, item);

            if (character.InRoom is Room room)
            {
                item.MoveToRoom(room);
            }

            return;
        }

        WearFlags flags = item.WearFlags;

        if (item.ItemType == ItemTypes.Light)
        {
            if (!ClearSlot(context, character, WearSlots.Light, replace))
            {
                return;
            }

            Act.Write(context, "$n lights $p and holds it.", ActTarget.ToRoom, null, item);
            Act.Write(context, "You light $p and hold it.", ActTarget.ToChar, null, item);
            WearAndAnnounce(context, character, item, WearSlots.Light);
            return;
        }

        if (TryPair(context, character, item, flags, WearFlags.WearFinger, WearSlots.FingerLeft, WearSlots.FingerRight, "finger", "on", sided: true, replace))
        {
            return;
        }

        if (TryPair(context, character, item, flags, WearFlags.WearNeck, WearSlots.NeckFirst, WearSlots.NeckSecond, "neck", "around", sided: false, replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearBody, WearSlots.Body, "on", "torso", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearFace, WearSlots.Face, "on", "face", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearHead, WearSlots.Head, "on", "head", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearLegs, WearSlots.Legs, "on", "legs", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearFeet, WearSlots.Feet, "on", "feet", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearHands, WearSlots.Hands, "on", "hands", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearArms, WearSlots.Arms, "on", "arms", replace))
        {
            return;
        }

        if (TryShield(context, character, item, flags, replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearAbout, WearSlots.About, "about", "torso", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearWaist, WearSlots.Waist, "about", "waist", replace))
        {
            return;
        }

        if (TryPair(context, character, item, flags, WearFlags.WearWrist, WearSlots.WristLeft, WearSlots.WristRight, "wrist", "around", sided: true, replace))
        {
            return;
        }

        if ((flags & WearFlags.Wield) != 0)
        {
            if (item.TotalWeight > AttributeTables.WieldWeight(character.GetCurrentStat(Stats.Strength)) * 10)
            {
                SendToCharacter.WriteLine(context, "It is too heavy for you to wield.");
                return;
            }

            if (!CheckTwoHandsForWield(context, character, item))
            {
                return;
            }

            if (!ClearSlot(context, character, WearSlots.Wield, replace))
            {
                return;
            }

            Act.Write(context, "$n wields $p.", ActTarget.ToRoom, null, item);
            Act.Write(context, "You wield $p.", ActTarget.ToChar, null, item);
            WearAndAnnounce(context, character, item, WearSlots.Wield);
            WriteWeaponSkill(context, character, item);
            return;
        }

        if ((flags & WearFlags.Hold) != 0)
        {
            if (!ClearSlot(context, character, WearSlots.Hold, replace))
            {
                return;
            }

            Act.Write(context, "$n holds $p in $s hand.", ActTarget.ToRoom, null, item);
            Act.Write(context, "You hold $p in your hand.", ActTarget.ToChar, null, item);
            WearAndAnnounce(context, character, item, WearSlots.Hold);
            return;
        }

        if ((flags & WearFlags.WearFloat) != 0)
        {
            if (!ClearSlot(context, character, WearSlots.Float, replace))
            {
                return;
            }

            Act.Write(context, "$n releases $p to float next to $m.", ActTarget.ToRoom, null, item);
            Act.Write(context, "You release $p and it floats next to you.", ActTarget.ToChar, null, item);
            WearAndAnnounce(context, character, item, WearSlots.Float);
            return;
        }

        if (replace)
        {
            SendToCharacter.WriteLine(context, "You can't wear, wield, or hold that.");
        }
    }

    /// <summary>
    /// Equips the piece and reports a quest point it paid out, the <c>ITEM_QUESTPOINT</c> block
    /// at the top of <c>equip_char</c> (<c>handler.c:1731</c>).
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character wearing the piece.</param>
    /// <param name="item">Object being worn.</param>
    /// <param name="slot">Slot it goes into.</param>
    /// <returns>Whether the object was equipped.</returns>
    /// <remarks>
    /// The award itself happens inside <see cref="Character.Wear"/>, because that is what
    /// <c>equip_char</c> is. The two lines are written here, because Core has no sink, and the
    /// banked point is what says the award happened.
    /// </remarks>
    private static bool WearAndAnnounce(
        in CommandContext context,
        Character character,
        GameObject item,
        int slot)
    {
        int before = character.QuestPoints;

        if (!character.Wear(item, slot))
        {
            return false;
        }

        if (character.QuestPoints > before)
        {
            Act.Write(context, "{YYou gained a {RQuest Point {Yfrom $p!{x", ActTarget.ToChar, null, item);
            Act.Write(context, "{Y$n gained a {RQuest Point {Yfrom $p!{x", ActTarget.ToRoom, null, item);
        }

        return true;
    }

    /// <summary>
    /// The shield branch of the ladder, with the two-handed and off-hand refusals.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character wearing the piece.</param>
    /// <param name="item">Object being worn.</param>
    /// <param name="flags">The object's wear bits.</param>
    /// <param name="replace">Whether the player agreed to replace what is there.</param>
    /// <returns>Whether the ladder handled the object.</returns>
    /// <remarks>
    /// The source clears the shield slot before it tests the hands, so a refused shield has
    /// already cost the wearer the one they had. That order is kept. An exempt character does
    /// not wear a shield around a two-handed weapon or a second weapon: it levitates in front of
    /// them instead, which is the source's own wording.
    /// </remarks>
    private static bool TryShield(
        in CommandContext context,
        Character character,
        GameObject item,
        WearFlags flags,
        bool replace)
    {
        if ((flags & WearFlags.WearShield) == 0)
        {
            return false;
        }

        if (!ClearSlot(context, character, WearSlots.Shield, replace))
        {
            return true;
        }

        GameObject? weapon = character.GetEquipment(WearSlots.Wield);
        GameObject? offHand = character.GetEquipment(WearSlots.WieldSecondary);

        bool tied = weapon is not null
            && character.Size < Sizes.Large
            && HasTwoHands(weapon);

        if (tied && !MayUseBothHands(character))
        {
            SendToCharacter.WriteLine(context, "Your hands are tied up with your weapon!");
            return true;
        }

        if (offHand is not null && !MayUseBothHands(character))
        {
            SendToCharacter.WriteLine(context, "You cannot use a shield while using 2 weapons.");
            return true;
        }

        if ((tied || offHand is not null) && MayUseBothHands(character))
        {
            Act.Write(context, "$n levitates $p in front of $m.", ActTarget.ToRoom, null, item);
            Act.Write(context, "You levitate $p in front of you.", ActTarget.ToChar, null, item);
        }
        else
        {
            Act.Write(context, "$n wears $p as a shield.", ActTarget.ToRoom, null, item);
            Act.Write(context, "You wear $p as a shield.", ActTarget.ToChar, null, item);
        }

        WearAndAnnounce(context, character, item, WearSlots.Shield);
        return true;
    }

    /// <summary>
    /// The verdict <c>wear_obj</c> prints after a weapon is wielded.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character holding the weapon.</param>
    /// <param name="item">Weapon just wielded.</param>
    /// <remarks>
    /// Seven bands, and the boundaries are the source's own: a hundred is a perfect fit, then
    /// above eighty five, seventy, fifty, twenty five, and one, and the last line is for a
    /// character who cannot tell one end from the other. Hand to hand returns before the roll,
    /// which is why a bare fist never carries a comment.
    /// </remarks>
    private static void WriteWeaponSkill(in CommandContext context, Character character, GameObject item)
    {
        if (CombatMath.WeaponSkillSlot(character) == CombatSkills.HandToHand)
        {
            return;
        }

        int skill = CombatMath.WeaponSkillPercent(character);

        ReadOnlySpan<char> message =
            skill >= 100 ? "$p feels like a part of you!"
            : skill > 85 ? "You feel quite confident with $p."
            : skill > 70 ? "You are skilled with $p."
            : skill > 50 ? "Your skill with $p is adequate."
            : skill > 25 ? "$p feels a little clumsy in your hands."
            : skill > 1 ? "You fumble and almost drop $p."
            : "You don't even know which end is up on $p.";

        Act.Write(context, message, ActTarget.ToChar, null, item);
    }

    /// <summary>
    /// The two-handed check on the wield branch, which refuses or levitates the shield.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character wielding.</param>
    /// <param name="item">Weapon being wielded.</param>
    /// <returns>Whether the wield may go ahead.</returns>
    /// <remarks>
    /// The source tests a mobile out of this ladder, so a mobile wielding through a reset is
    /// never refused. A second held weapon is refused even for an exempt character, because two
    /// hands cannot hold a two-hander and a second blade at once; an exempt character with only a
    /// shield to unhand levitates the shield instead, which leaves it worn.
    /// </remarks>
    private static bool CheckTwoHandsForWield(in CommandContext context, Character character, GameObject item)
    {
        if (character.IsNpc
            || character.Size >= Sizes.Large
            || !HasTwoHands(item))
        {
            return true;
        }

        GameObject? shield = character.GetEquipment(WearSlots.Shield);
        GameObject? offHand = character.GetEquipment(WearSlots.WieldSecondary);

        if (shield is null && offHand is null)
        {
            return true;
        }

        if (!MayUseBothHands(character) || offHand is not null)
        {
            SendToCharacter.WriteLine(context, "You need two hands free for that weapon.");
            return false;
        }

        Act.Write(context, "$n levitates $p in front of $m.", ActTarget.ToRoom, null, shield);
        Act.Write(context, "You levitate $p in front of you.", ActTarget.ToChar, null, shield);
        return true;
    }

    /// <summary>
    /// The class and level exemption from the two-handed ladder.
    /// </summary>
    /// <param name="character">Character wielding or wearing.</param>
    /// <returns>Whether the character may keep both hands busy.</returns>
    /// <remarks>
    /// Mage and wizard are exempt at any level, and cleric, priest, and strider stop being
    /// refused at 50, 25, and 50. Every other class is refused outright, whatever its level.
    /// </remarks>
    private static bool MayUseBothHands(Character character)
    {
        ReadOnlySpan<char> name = ClassTable.NameOf(character.Class);

        if (name.Equals("mage", StringComparison.OrdinalIgnoreCase)
            || name.Equals("wizard", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (name.Equals("cleric", StringComparison.OrdinalIgnoreCase))
        {
            return character.Level >= 50;
        }

        if (name.Equals("priest", StringComparison.OrdinalIgnoreCase))
        {
            return character.Level >= 25;
        }

        return name.Equals("strider", StringComparison.OrdinalIgnoreCase) && character.Level >= 50;
    }

    private static bool HasTwoHands(GameObject item) =>
        item.Value.Length > 4 && ((WeaponFlags)item.Value[4] & WeaponFlags.TwoHands) != 0;

    private static bool TrySingle(
        in CommandContext context,
        Character character,
        GameObject item,
        WearFlags flags,
        WearFlags required,
        int slot,
        string preposition,
        string where,
        bool replace)
    {
        if ((flags & required) == 0)
        {
            return false;
        }

        if (!ClearSlot(context, character, slot, replace))
        {
            // The slot could not be cleared, so the caller must not try a later slot.
            return true;
        }

        // The source writes two lines: $s on the room line and "your" on the actor's.
        Act.Write(context, "$n wears $p " + preposition + " $s " + where + ".", ActTarget.ToRoom, null, item);
        Act.Write(context, "You wear $p " + preposition + " your " + where + ".", ActTarget.ToChar, null, item);
        WearAndAnnounce(context, character, item, slot);
        return true;
    }

    private static bool TryPair(
        in CommandContext context,
        Character character,
        GameObject item,
        WearFlags flags,
        WearFlags required,
        int firstSlot,
        int secondSlot,
        string where,
        string preposition,
        bool sided,
        bool replace)
    {
        if ((flags & required) == 0)
        {
            return false;
        }

        if (character.GetEquipment(firstSlot) is not null && character.GetEquipment(secondSlot) is not null)
        {
            if (!ClearSlot(context, character, firstSlot, replace)
                && !ClearSlot(context, character, secondSlot, replace))
            {
                return true;
            }
        }

        int slot = character.GetEquipment(firstSlot) is null ? firstSlot : secondSlot;

        // Fingers and wrists name the side; both neck slots share the source's around-neck line.
        string side = sided ? (slot == firstSlot ? "left " : "right ") : string.Empty;

        Act.Write(context, "$n wears $p " + preposition + " $s " + side + where + ".", ActTarget.ToRoom, null, item);
        Act.Write(context, "You wear $p " + preposition + " your " + side + where + ".", ActTarget.ToChar, null, item);
        WearAndAnnounce(context, character, item, slot);
        return true;
    }

    /// <summary>
    /// Clears a slot if it is occupied, the <c>remove_obj</c> helper.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character involved.</param>
    /// <param name="slot">Slot to clear.</param>
    /// <param name="replace">Whether the player agreed to replace what is there.</param>
    /// <returns>Whether the slot is free afterwards.</returns>
    private static bool ClearSlot(in CommandContext context, Character character, int slot, bool replace) =>
        Unwear(context, character, slot, replace);

    /// <summary>
    /// Takes whatever is in a slot off, the <c>remove_obj</c> port, including its
    /// <c>ITEM_NOREMOVE</c> refusal.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character involved.</param>
    /// <param name="slot">Slot to clear.</param>
    /// <param name="replace">Whether removal was asked for or is collateral.</param>
    /// <returns>Whether the slot is free afterwards.</returns>
    internal static bool Unwear(in CommandContext context, Character character, int slot, bool replace)
    {
        if (character.GetEquipment(slot) is not GameObject worn)
        {
            return true;
        }

        if (!replace)
        {
            return false;
        }

        if ((worn.ExtraFlags & ExtraFlags.NoRemove) != 0 && !character.IsImmortal)
        {
            Act.Write(context, "You can't remove $p.", ActTarget.ToChar, null, worn);
            return false;
        }

        character.Unwear(worn);
        Act.Write(context, "$n stops using $p.", ActTarget.ToRoom, null, worn);
        Act.Write(context, "You stop using $p.", ActTarget.ToChar, null, worn);

        // A demon stone is the demon's anchor: taking it off sends the creature home. The
        // source only checks this for a player, so a mobile wearing one keeps its demon.
        if (!character.IsNpc
            && worn.ItemType == ItemTypes.DemonStone
            && character.Pet is Character pet
            && pet.Prototype?.Vnum == MobVnums.Demon)
        {
            Act.Write(context, "$N slowly fades away.", ActTarget.ToChar, pet);
            Followers.NukePet(context, character);
        }

        // Losing a strength boost can leave the weapon in hand too heavy to lift, which
        // affect_modify answers by dropping it.
        WeaponCheck.DropIfTooHeavy(context, character);

        return true;
    }

    private static bool IsTooHighLevel(Character character, GameObject item) =>
        character.Level < item.Level
        && (character.Class < Levels.TierClassMinimum
            ? item.Level > 19
            : item.Level > 27);
}
