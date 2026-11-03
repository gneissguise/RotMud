// Ported from RoT 1.4 (ROT1_4Src/src/olc_act.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>
/// The object editor's value vocabulary: <c>show_obj_values</c> (<c>olc_act.c:2197</c>) and
/// <c>set_obj_values</c> (<c>:2378</c>), reached through the five <c>v0</c> to <c>v4</c> rows.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each item type reads its five slots differently, and the wording is the source's own, down to
/// the two sentences that spell "amount" as "amout". A row the type does not use answers its help
/// entry instead, which is why a bare <c>v0</c> prints help rather than the block; with the shipped
/// corpus that entry is missing, because <c>olc.hlp</c> is not in <c>area.lst</c> and the source
/// does not load it either.
/// </para>
/// <para>
/// Two slot sets are not symmetric with the source on purpose. A pit shows the container block but
/// has no setter, because <c>set_obj_values</c> has no <c>ITEM_PIT</c> case and falls through its
/// outer default; and money shows gold alone while setting gold and silver, because
/// <c>show_obj_values</c> prints one line. Both are the source's own shape.
/// </para>
/// </remarks>
internal static class ObjectValues
{
    /// <summary>The hour count a light reads as never burning out.</summary>
    private const int EternalLight = 999;

    /// <summary>
    /// Appends the worded block for an object's type, the <c>show_obj_values</c> port.
    /// </summary>
    /// <param name="text">Builder holding the record dump.</param>
    /// <param name="world">World, for the container key's description.</param>
    /// <param name="item">Object being shown.</param>
    internal static void Append(StringBuilder text, MudWorld world, ObjectData item)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(item);

        switch (item.ItemType)
        {
            case ItemTypes.Light:
                text.Append(item.Value[2] is -1 or EternalLight
                    ? "[v2] Light:  Infinite[-1]\n\r"
                    : "[v2] Light:  [" + Number(item.Value[2]) + "]\n\r");
                break;

            case ItemTypes.Wand:
            case ItemTypes.Staff:
                text.Append("[v0] Level:          [").Append(Number(item.Value[0])).Append("]\n\r");
                text.Append("[v1] Charges Total:  [").Append(Number(item.Value[1])).Append("]\n\r");
                text.Append("[v2] Charges Left:   [").Append(Number(item.Value[2])).Append("]\n\r");
                text.Append("[v3] Spell:          ").Append(Spell(item.Value[3])).Append('\n').Append('\r');
                break;

            case ItemTypes.Portal:
                text.Append("[v0] Charges:        [").Append(Number(item.Value[0])).Append("]\n\r");
                text.Append("[v1] Exit Flags:     ").Append(Flags(FlagTable.Exit, item.Value[1]))
                    .Append('\n').Append('\r');
                text.Append("[v2] Portal Flags:   ").Append(Flags(FlagTable.Portal, item.Value[2]))
                    .Append('\n').Append('\r');
                text.Append("[v3] Goes to (vnum): [").Append(Number(item.Value[3])).Append("]\n\r");
                break;

            case ItemTypes.Furniture:
                text.Append("[v0] Max people:      [").Append(Number(item.Value[0])).Append("]\n\r");
                text.Append("[v1] Max weight:      [").Append(Number(item.Value[1])).Append("]\n\r");
                text.Append("[v2] Furniture Flags: ").Append(Flags(FlagTable.Furniture, item.Value[2]))
                    .Append('\n').Append('\r');
                text.Append("[v3] Heal bonus:      [").Append(Number(item.Value[3])).Append("]\n\r");
                text.Append("[v4] Mana bonus:      [").Append(Number(item.Value[4])).Append("]\n\r");
                break;

            case ItemTypes.Scroll:
            case ItemTypes.Potion:
            case ItemTypes.Pill:
                text.Append("[v0] Level:  [").Append(Number(item.Value[0])).Append("]\n\r");

                for (int slot = 1; slot < 5; slot++)
                {
                    text.Append("[v").Append(Number(slot)).Append("] Spell:  ")
                        .Append(Spell(item.Value[slot])).Append('\n').Append('\r');
                }

                break;

            case ItemTypes.Armor:
                text.Append("[v0] Ac pierce       [").Append(Number(item.Value[0])).Append("]\n\r");
                text.Append("[v1] Ac bash         [").Append(Number(item.Value[1])).Append("]\n\r");
                text.Append("[v2] Ac slash        [").Append(Number(item.Value[2])).Append("]\n\r");
                text.Append("[v3] Ac exotic       [").Append(Number(item.Value[3])).Append("]\n\r");
                break;

            case ItemTypes.Weapon:
                text.Append("[v0] Weapon class:   ").Append(Flags(FlagTable.WeaponClass, item.Value[0]))
                    .Append('\n').Append('\r');
                text.Append("[v1] Number of dice: [").Append(Number(item.Value[1])).Append("]\n\r");
                text.Append("[v2] Type of dice:   [").Append(Number(item.Value[2])).Append("]\n\r");
                text.Append("[v3] Type:           ").Append(AttackTable.NameOf(item.Value[3]))
                    .Append('\n').Append('\r');
                text.Append("[v4] Special type:   ").Append(Flags(FlagTable.WeaponFlag, item.Value[4]))
                    .Append('\n').Append('\r');
                break;

            case ItemTypes.Container:
            case ItemTypes.Pit:
                text.Append("[v0] Weight:     [").Append(Number(item.Value[0])).Append(" kg]\n\r");
                text.Append("[v1] Flags:      [").Append(Flags(FlagTable.Container, item.Value[1]))
                    .Append("]\n\r");
                text.Append("[v2] Key:     ").Append(KeyName(world, item.Value[2]))
                    .Append(" [").Append(Number(item.Value[2])).Append("]\n\r");
                text.Append("[v3] Capacity    [").Append(Number(item.Value[3])).Append("]\n\r");
                text.Append("[v4] Weight Mult [").Append(Number(item.Value[4])).Append("]\n\r");
                break;

            case ItemTypes.DrinkContainer:
                LiquidBlock(text, item, poisoned: true);
                break;

            case ItemTypes.Fountain:
                LiquidBlock(text, item, poisoned: false);
                break;

            case ItemTypes.Food:
                text.Append("[v0] Food hours: [").Append(Number(item.Value[0])).Append("]\n\r");
                text.Append("[v1] Full hours: [").Append(Number(item.Value[1])).Append("]\n\r");
                text.Append("[v3] Poisoned:   ").Append(item.Value[3] != 0 ? "Yes" : "No")
                    .Append('\n').Append('\r');
                break;

            case ItemTypes.Money:
                text.Append("[v0] Gold:   [").Append(Number(item.Value[0])).Append("]\n\r");
                break;

            default:
                // A type with no value vocabulary prints nothing, which is the source's
                // default case falling straight through to the end of the routine.
                break;
        }
    }

    /// <summary>
    /// Writes the worded block on its own, the <c>show_obj_values</c> call that follows every
    /// successful row.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object being edited.</param>
    internal static void Show(in CommandContext context, ObjectData item)
    {
        StringBuilder text = new();

        Append(text, context.World, item);

        if (text.Length > 0)
        {
            SendToCharacter.Write(context, text.ToString());
        }
    }

    /// <summary>
    /// Sets one slot in the type's own vocabulary, the <c>set_obj_values</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object being edited.</param>
    /// <param name="slot">Slot index, zero through four.</param>
    /// <param name="argument">Value as typed.</param>
    /// <returns>Whether a slot was written.</returns>
    /// <remarks>
    /// The source answers <c>TRUE</c> for "handled" even when the type has no vocabulary, so a
    /// pit accepts a row it ignores; the port reports the narrower question of whether anything
    /// changed, because that is what marks an area dirty.
    /// </remarks>
    internal static bool TrySet(
        in CommandContext context,
        ObjectData item,
        int slot,
        ReadOnlySpan<char> argument)
    {
        int[] value = item.Value;

        switch (item.ItemType)
        {
            case ItemTypes.Light:
                if (slot != 2)
                {
                    return Ask(context, "ITEM_LIGHT");
                }

                value[2] = Number(argument);
                Confirm(context, "HOURS OF LIGHT SET.");
                break;

            case ItemTypes.Wand:
            case ItemTypes.Staff:
                switch (slot)
                {
                    case 0:
                        value[0] = Number(argument);
                        Confirm(context, "SPELL LEVEL SET.");
                        break;
                    case 1:
                        value[1] = Number(argument);
                        Confirm(context, "TOTAL NUMBER OF CHARGES SET.");
                        break;
                    case 2:
                        value[2] = Number(argument);
                        Confirm(context, "CURRENT NUMBER OF CHARGES SET.");
                        break;
                    case 3:
                        value[3] = SkillTable.Lookup(argument);
                        Confirm(context, "SPELL TYPE SET.", blank: false);
                        break;
                    default:
                        return Ask(context, "ITEM_STAFF_WAND");
                }

                break;

            case ItemTypes.Scroll:
            case ItemTypes.Potion:
            case ItemTypes.Pill:
                if (slot == 0)
                {
                    value[0] = Number(argument);
                    Confirm(context, "SPELL LEVEL SET.");
                    break;
                }

                if (slot is < 1 or > 4)
                {
                    return Ask(context, "ITEM_SCROLL_POTION_PILL");
                }

                value[slot] = SkillTable.Lookup(argument);
                Confirm(context, "SPELL TYPE " + Number(slot) + " SET.");
                break;

            case ItemTypes.Armor:
                if (slot is < 0 or > 3)
                {
                    return Ask(context, "ITEM_ARMOR");
                }

                value[slot] = Number(argument);
                Confirm(context, "AC " + ArmorWord(slot) + " SET.");
                break;

            case ItemTypes.Weapon:
                switch (slot)
                {
                    case 0:
                        Confirm(context, "WEAPON CLASS SET.");
                        value[0] = ParseOrNothing(FlagTable.WeaponClass, argument);
                        break;
                    case 1:
                        value[1] = Number(argument);
                        Confirm(context, "NUMBER OF DICE SET.");
                        break;
                    case 2:
                        value[2] = Number(argument);
                        Confirm(context, "TYPE OF DICE SET.");
                        break;
                    case 3:
                        value[3] = AttackTable.Lookup(argument);
                        Confirm(context, "WEAPON TYPE SET.");
                        break;
                    case 4:
                        Confirm(context, "SPECIAL WEAPON TYPE TOGGLED.");
                        value[4] = Toggled(FlagTable.WeaponFlag, value[4], argument);
                        break;
                    default:
                        return Ask(context, "ITEM_WEAPON");
                }

                break;

            case ItemTypes.Portal:
                switch (slot)
                {
                    case 0:
                        value[0] = Number(argument);
                        Confirm(context, "CHARGES SET.");
                        break;
                    case 1:
                        Confirm(context, "EXIT FLAGS SET.");
                        value[1] = ParseOrNothing(FlagTable.Exit, argument);
                        break;
                    case 2:
                        Confirm(context, "PORTAL FLAGS SET.");
                        value[2] = ParseOrNothing(FlagTable.Portal, argument);
                        break;
                    case 3:
                        value[3] = Number(argument);
                        Confirm(context, "EXIT VNUM SET.");
                        break;
                    default:
                        return Ask(context, "ITEM_PORTAL");
                }

                break;

            case ItemTypes.Furniture:
                switch (slot)
                {
                    case 0:
                        value[0] = Number(argument);
                        Confirm(context, "NUMBER OF PEOPLE SET.");
                        break;
                    case 1:
                        value[1] = Number(argument);
                        Confirm(context, "MAX WEIGHT SET.");
                        break;
                    case 2:
                        Confirm(context, "FURNITURE FLAGS TOGGLED.");
                        value[2] = Toggled(FlagTable.Furniture, value[2], argument);
                        break;
                    case 3:
                        value[3] = Number(argument);
                        Confirm(context, "HEAL BONUS SET.");
                        break;
                    case 4:
                        value[4] = Number(argument);
                        Confirm(context, "MANA BONUS SET.");
                        break;
                    default:
                        return Ask(context, "ITEM_FURNITURE");
                }

                break;

            case ItemTypes.Container:
                switch (slot)
                {
                    case 0:
                        value[0] = Number(argument);
                        Confirm(context, "WEIGHT CAPACITY SET.");
                        break;
                    case 1:
                        if (!FlagTables.TryParse(FlagTable.Container, argument, out ulong flags))
                        {
                            return Ask(context, "ITEM_CONTAINER");
                        }

                        value[1] ^= (int)flags;
                        Confirm(context, "CONTAINER TYPE SET.");
                        break;
                    case 2:
                        if (!TryKey(context, argument, out int key))
                        {
                            return false;
                        }

                        value[2] = key;
                        Confirm(context, "CONTAINER KEY SET.");
                        break;
                    case 3:
                        value[3] = Number(argument);
                        Confirm(context, "CONTAINER MAX WEIGHT SET.", blank: false);
                        break;
                    case 4:
                        value[4] = Number(argument);
                        Confirm(context, "WEIGHT MULTIPLIER SET.");
                        break;
                    default:
                        return Ask(context, "ITEM_CONTAINER");
                }

                break;

            case ItemTypes.DrinkContainer:
                switch (slot)
                {
                    case 0:
                        value[0] = Number(argument);
                        Confirm(context, "MAXIMUM AMOUT OF LIQUID HOURS SET.");
                        break;
                    case 1:
                        value[1] = Number(argument);
                        Confirm(context, "CURRENT AMOUNT OF LIQUID HOURS SET.");
                        break;
                    case 2:
                        value[2] = LiquidOf(argument);
                        Confirm(context, "LIQUID TYPE SET.");
                        break;
                    case 3:
                        value[3] = value[3] == 0 ? 1 : 0;
                        Confirm(context, "POISON VALUE TOGGLED.");
                        break;
                    default:
                        return Ask(context, "ITEM_DRINK");
                }

                break;

            case ItemTypes.Fountain:
                switch (slot)
                {
                    case 0:
                        value[0] = Number(argument);
                        Confirm(context, "MAXIMUM AMOUT OF LIQUID HOURS SET.");
                        break;
                    case 1:
                        value[1] = Number(argument);
                        Confirm(context, "CURRENT AMOUNT OF LIQUID HOURS SET.");
                        break;
                    case 2:
                        value[2] = LiquidOf(argument);
                        Confirm(context, "LIQUID TYPE SET.");
                        break;
                    default:
                        return Ask(context, "ITEM_FOUNTAIN");
                }

                break;

            case ItemTypes.Food:
                switch (slot)
                {
                    case 0:
                        value[0] = Number(argument);
                        Confirm(context, "HOURS OF FOOD SET.");
                        break;
                    case 1:
                        value[1] = Number(argument);
                        Confirm(context, "HOURS OF FULL SET.");
                        break;
                    case 3:
                        value[3] = value[3] == 0 ? 1 : 0;
                        Confirm(context, "POISON VALUE TOGGLED.");
                        break;
                    default:
                        return Ask(context, "ITEM_FOOD");
                }

                break;

            case ItemTypes.Money:
                switch (slot)
                {
                    case 0:
                        value[0] = Number(argument);
                        Confirm(context, "GOLD AMOUNT SET.");
                        break;
                    case 1:
                        value[1] = Number(argument);
                        Confirm(context, "SILVER AMOUNT SET.");
                        break;
                    default:
                        return Ask(context, "ITEM_MONEY");
                }

                break;

            default:
                // The source's outer default writes nothing and still prints the block, which
                // for a type with no vocabulary is nothing at all.
                Show(context, item);
                return false;
        }

        Show(context, item);
        return true;
    }

    /// <summary>
    /// The help entry a type answers for a row it does not use, which is
    /// <c>set_obj_values</c>'s own <c>do_help</c> call.
    /// </summary>
    /// <param name="itemType">Item type being edited.</param>
    /// <param name="topic">Help keyword, for example <c>ITEM_LIGHT</c>.</param>
    /// <returns>Whether the type has a value vocabulary at all.</returns>
    /// <remarks>
    /// A pit is deliberately absent: <c>set_obj_values</c> has no <c>ITEM_PIT</c> case, so a row
    /// on one falls through the outer default and answers nothing.
    /// </remarks>
    internal static bool TryHelpTopic(int itemType, out string topic)
    {
        topic = itemType switch
        {
            ItemTypes.Light => "ITEM_LIGHT",
            ItemTypes.Wand or ItemTypes.Staff => "ITEM_STAFF_WAND",
            ItemTypes.Scroll or ItemTypes.Potion or ItemTypes.Pill => "ITEM_SCROLL_POTION_PILL",
            ItemTypes.Armor => "ITEM_ARMOR",
            ItemTypes.Weapon => "ITEM_WEAPON",
            ItemTypes.Portal => "ITEM_PORTAL",
            ItemTypes.Furniture => "ITEM_FURNITURE",
            ItemTypes.Container => "ITEM_CONTAINER",
            ItemTypes.DrinkContainer => "ITEM_DRINK",
            ItemTypes.Fountain => "ITEM_FOUNTAIN",
            ItemTypes.Food => "ITEM_FOOD",
            ItemTypes.Money => "ITEM_MONEY",
            _ => "",
        };

        return topic.Length > 0;
    }

    /// <summary>Writes a confirmation line and, usually, the blank line the source adds after it.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="message">Line as the source spells it.</param>
    /// <param name="blank">Whether the source ends with two breaks rather than one.</param>
    private static void Confirm(in CommandContext context, string message, bool blank = true)
    {
        SendToCharacter.WriteLine(context, message);

        if (blank)
        {
            SendToCharacter.WriteBreak(context);
        }
    }

    /// <summary>Answers a row the type does not use with its help entry.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="topic">Help keyword for the type.</param>
    /// <returns><see langword="false"/>, so the caller stops.</returns>
    private static bool Ask(in CommandContext context, string topic)
    {
        HelpCommand.Execute(context, topic);
        return false;
    }

    /// <summary>
    /// Checks a container's key, the three-way test <c>set_obj_values</c> makes.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Vnum as typed.</param>
    /// <param name="key">The vnum, once it is acceptable.</param>
    /// <returns>Whether the key was accepted.</returns>
    private static bool TryKey(in CommandContext context, ReadOnlySpan<char> argument, out int key)
    {
        key = Number(argument);

        if (key == 0)
        {
            return true;
        }

        if (context.World.GetObjectPrototype(key) is not ObjectData prototype)
        {
            Confirm(context, "THERE IS NO SUCH ITEM.");
            return false;
        }

        if (prototype.ItemType != ItemTypes.Key)
        {
            Confirm(context, "THAT ITEM IS NOT A KEY.");
            return false;
        }

        return true;
    }

    /// <summary>Appends a drink container's or a fountain's liquid block.</summary>
    /// <param name="text">Builder holding the block.</param>
    /// <param name="item">Object being shown.</param>
    /// <param name="poisoned">Whether the type carries the poison slot.</param>
    private static void LiquidBlock(StringBuilder text, ObjectData item, bool poisoned)
    {
        text.Append("[v0] Liquid Total: [").Append(Number(item.Value[0])).Append("]\n\r");
        text.Append("[v1] Liquid Left:  [").Append(Number(item.Value[1])).Append("]\n\r");
        text.Append("[v2] Liquid:       ").Append(Liquids.NameOf(item.Value[2]))
            .Append('\n').Append('\r');

        if (poisoned)
        {
            text.Append("[v3] Poisoned:     ").Append(item.Value[3] != 0 ? "Yes" : "No")
                .Append('\n').Append('\r');
        }
    }

    /// <summary>The keyword a spell slot names, the source's <c>skill_table[].name</c>.</summary>
    /// <param name="slot">Skill slot, or -1 for none.</param>
    /// <returns>The spell's name, or <c>none</c>.</returns>
    private static string Spell(int slot) => slot == -1 ? "none" : SkillTable.NameOf(slot).ToString();

    /// <summary>The description of a container's key vnum, the source's <c>get_obj_index</c>.</summary>
    /// <param name="world">World holding the object prototypes.</param>
    /// <param name="vnum">Key vnum, or zero for no lock.</param>
    /// <returns>The piece's short description, or <c>none</c>.</returns>
    private static string KeyName(MudWorld world, int vnum) =>
        world.GetObjectPrototype(vnum)?.ShortDescription ?? "none";

    /// <summary>Names the bits of a flag vector, the source's <c>flag_string</c>.</summary>
    /// <param name="table">Table to read.</param>
    /// <param name="value">Stored slot.</param>
    /// <returns>The names, or <c>none</c>.</returns>
    /// <remarks>
    /// A failed parse stores -1, which the source's <c>flag_string</c> then reads as "every bit
    /// set" and prints every name; the unchecked conversion reproduces that.
    /// </remarks>
    private static string Flags(FlagTable table, int value) => FlagTables.Format(table, (ulong)value);

    /// <summary>Resolves a builder's words to a mask, or -1 when nothing matched.</summary>
    /// <param name="table">Table to read.</param>
    /// <param name="argument">Words as typed.</param>
    /// <returns>The mask, or -1 for the source's <c>NO_FLAG</c>.</returns>
    private static int ParseOrNothing(FlagTable table, ReadOnlySpan<char> argument) =>
        FlagTables.TryParse(table, argument, out ulong bits) ? (int)bits : -1;

    /// <summary>Toggles the named bits, the source's <c>value ^= flag_value(...)</c>.</summary>
    /// <param name="table">Table to read.</param>
    /// <param name="current">Slot as it stands.</param>
    /// <param name="argument">Words as typed.</param>
    /// <returns>The slot after the toggle, unchanged for a word no row matches.</returns>
    private static int Toggled(FlagTable table, int current, ReadOnlySpan<char> argument)
    {
        int bits = ParseOrNothing(table, argument);

        return bits == -1 ? current : current ^ bits;
    }

    /// <summary>Resolves a liquid name, falling back to water as the source does.</summary>
    /// <param name="argument">Word as typed.</param>
    /// <returns>The liquid index, or water's.</returns>
    private static int LiquidOf(ReadOnlySpan<char> argument)
    {
        int liquid = Liquids.Lookup(argument);

        return liquid == -1 ? Liquids.Water : liquid;
    }

    /// <summary>The word an armour slot is set with, as the source spells it.</summary>
    /// <param name="slot">Armour class slot.</param>
    /// <returns>The word for the message.</returns>
    private static string ArmorWord(int slot) => slot switch
    {
        0 => "PIERCE",
        1 => "BASH",
        2 => "SLASH",
        _ => "EXOTIC",
    };

    /// <summary>Parses a number the way the source's <c>atoi</c> does, yielding zero for a word.</summary>
    /// <param name="argument">Value as typed.</param>
    /// <returns>The number, or zero.</returns>
    private static int Number(ReadOnlySpan<char> argument) =>
        int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : 0;

    /// <summary>Formats a slot for the block.</summary>
    /// <param name="value">Number to write.</param>
    /// <returns>The digits.</returns>
    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
