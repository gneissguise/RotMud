using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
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
/// Deferred with the systems they need: the two-handed and shield interaction, the weapon
/// skill comment after a wield, the class and level proficiency ladder, <c>ITEM_NOREMOVE</c>
/// on removal is kept, and shields report nothing special. The level check and the wield
/// weight check are kept because they only need the tables the port already has.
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

        GameObject? found = ObjectSearch.FindCarried(character, word);

        if (found is null)
        {
            SendToCharacter.WriteLine(context, "You do not have that item.");
            return;
        }

        WearOne(context, character, found, true);
    }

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
            // would otherwise have to repeat it at seven call sites.
            Act.Write(context, "{cYou are {Wzapped{c by $p.{x", ActTarget.ToChar, null, item);
            Act.Write(context, "$n is {Wzapped{x by $p.", ActTarget.ToRoom, null, item);

            if (character.InRoom is Room room)
            {
                item.MoveToRoom(room);
            }

            return;
        }

        WearFlags flags = item.WearFlags;

        if (item.Prototype.ItemType == ItemTypes.Light)
        {
            if (!ClearSlot(context, character, WearSlots.Light, replace))
            {
                return;
            }

            Act.Write(context, "$n lights $p and holds it.", ActTarget.ToRoom, null, item);
            Act.Write(context, "You light $p and hold it.", ActTarget.ToChar, null, item);
            character.Wear(item, WearSlots.Light);
            return;
        }

        if (TryPair(context, character, item, flags, WearFlags.WearFinger, WearSlots.FingerLeft, WearSlots.FingerRight, "finger", "on", replace))
        {
            return;
        }

        if (TryPair(context, character, item, flags, WearFlags.WearNeck, WearSlots.NeckFirst, WearSlots.NeckSecond, "neck", "around", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearBody, WearSlots.Body, "on your torso", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearFace, WearSlots.Face, "on your face", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearHead, WearSlots.Head, "on your head", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearLegs, WearSlots.Legs, "on your legs", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearFeet, WearSlots.Feet, "on your feet", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearHands, WearSlots.Hands, "on your hands", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearArms, WearSlots.Arms, "on your arms", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearShield, WearSlots.Shield, "as a shield", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearAbout, WearSlots.About, "about your torso", replace))
        {
            return;
        }

        if (TrySingle(context, character, item, flags, WearFlags.WearWaist, WearSlots.Waist, "about your waist", replace))
        {
            return;
        }

        if (TryPair(context, character, item, flags, WearFlags.WearWrist, WearSlots.WristLeft, WearSlots.WristRight, "wrist", "around", replace))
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

            if (!ClearSlot(context, character, WearSlots.Wield, replace))
            {
                return;
            }

            Act.Write(context, "$n wields $p.", ActTarget.ToRoom, null, item);
            Act.Write(context, "You wield $p.", ActTarget.ToChar, null, item);
            character.Wear(item, WearSlots.Wield);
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
            character.Wear(item, WearSlots.Hold);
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
            character.Wear(item, WearSlots.Float);
            return;
        }

        if (replace)
        {
            SendToCharacter.WriteLine(context, "You can't wear, wield, or hold that.");
        }
    }

    private static bool TrySingle(
        in CommandContext context,
        Character character,
        GameObject item,
        WearFlags flags,
        WearFlags required,
        int slot,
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

        Act.Write(context, "$n wears $p " + where + ".", ActTarget.ToRoom, null, item);
        Act.Write(context, "You wear $p " + where + ".", ActTarget.ToChar, null, item);
        character.Wear(item, slot);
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
        string side = slot == firstSlot ? "left" : "right";

        Act.Write(context, "$n wears $p " + preposition + " $s " + side + " " + where + ".", ActTarget.ToRoom, null, item);
        Act.Write(context, "You wear $p " + preposition + " your " + side + " " + where + ".", ActTarget.ToChar, null, item);
        character.Wear(item, slot);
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
            && worn.Prototype.ItemType == ItemTypes.DemonStone
            && character.Pet is Character pet
            && pet.Prototype?.Vnum == MobVnums.Demon)
        {
            Act.Write(context, "$N slowly fades away.", ActTarget.ToChar, pet);
            Followers.NukePet(context, character);
        }

        return true;
    }

    private static bool IsTooHighLevel(Character character, GameObject item) =>
        character.Level < item.Level
        && (character.Class < Levels.TierClassMinimum
            ? item.Level > 19
            : item.Level > 27);
}
