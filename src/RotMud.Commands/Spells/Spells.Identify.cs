// Ported from RoT 1.4 (ROT1_4Src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Spells;

/// <summary>
/// <c>spell_identify</c> (<c>magic.c:3585</c>), the one spell that explains an object.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// It carries no dice: every line is a fact read off the object. The shape is a header, a
/// block chosen by item type, two ownership lines, the prototype's own applies, and then the
/// instance's. The prototype list is skipped for an enchanted object, because an enchantment
/// has already moved its apply onto the instance and printing both would double the number.
/// </para>
/// <para>
/// The two apply loops are not identical in the source. The prototype loop has no
/// <c>TO_WEAPON</c> case, so a weapon apply written into an area file lands in its
/// <c>default</c> and prints the raw vector. That is kept: <c>value[4]</c> is already reported
/// by the weapon block above, and the source chose not to repeat it.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary>Runs <c>spell_identify</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level, unused.</param>
    /// <param name="caster">Caster.</param>
    /// <param name="victim">Unused, the spell targets an object.</param>
    /// <param name="target">Object being examined.</param>
    public static void Identify(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = victim;

        if (target is null)
        {
            return;
        }

        CommandContext messages = context.For(caster);
        ObjectData prototype = target.Prototype;

        StringBuilder text = new();

        text.Append("Object '").Append(prototype.Name).Append("' is type ")
            .Append(ObjectNames.ItemType(prototype.ItemType)).Append(", extra flags ")
            .Append(FlagNames.Extra(target.ExtraFlags)).Append('.');

        SendToCharacter.WriteLine(messages, text.ToString());

        text.Clear();
        text.Append("Weight is ").Append(target.Weight / 10)
            .Append(", value is ").Append(target.Cost)
            .Append(", level is ").Append(target.Level).Append('.');

        SendToCharacter.WriteLine(messages, text.ToString());

        switch (prototype.ItemType)
        {
            case ItemTypes.Scroll:
            case ItemTypes.Potion:
            case ItemTypes.Pill:
                DescribeSpells(messages, target);
                break;

            case ItemTypes.Wand:
            case ItemTypes.Staff:
                DescribeCharges(messages, target);
                break;

            case ItemTypes.DrinkContainer:
                SendToCharacter.WriteLine(
                    messages,
                    $"It holds {ObjectNames.LiquidColour(target.Value[2])}-colored "
                    + $"{ObjectNames.Liquid(target.Value[2])}.");
                break;

            case ItemTypes.Container:
            case ItemTypes.Pit:
                DescribeContainer(messages, target);
                break;

            case ItemTypes.Weapon:
                DescribeWeapon(messages, target);
                break;

            case ItemTypes.Armor:
                DescribeArmor(messages, target);
                break;

            default:
                break;
        }

        if (prototype.Clan != 0)
        {
            ClanData owner = ClanTable.At(prototype.Clan);
            string bracket = owner.PlayerKill ? "B" : "M";

            SendToCharacter.WriteLine(
                messages,
                $"This object is owned by the [{{@{bracket}}}{owner.WhoName}] clan.");
        }

        if (prototype.Class != 0)
        {
            SendToCharacter.WriteLine(
                messages,
                $"This object may only be used by a {ClassTable.NameOf(prototype.Class).ToString()}.");
        }

        if (!target.Enchanted)
        {
            foreach (AffectData data in prototype.Affects)
            {
                DescribeApply(messages, data, duration: null, instance: false);
            }
        }

        foreach (Affect affect in target.Affects)
        {
            AffectData data = new()
            {
                Where = affect.Where,
                Type = affect.Type,
                Level = affect.Level,
                Duration = affect.Duration,
                Location = affect.Location,
                Modifier = affect.Modifier,
                BitVector = affect.BitVector,
            };

            DescribeApply(messages, data, affect.Duration, instance: true);
        }
    }

    /// <summary>Prints the four spell slots of a scroll, potion, or pill.</summary>
    /// <param name="messages">Context of the caster.</param>
    /// <param name="item">Object being examined.</param>
    private static void DescribeSpells(in CommandContext messages, GameObject item)
    {
        StringBuilder text = new();

        text.Append("Level ").Append(item.Value[0]).Append(" spells of:");

        for (int slot = 1; slot <= 4; slot++)
        {
            int index = item.Value[slot];

            if (index >= 0 && index < SkillTable.Count)
            {
                text.Append(" '").Append(SkillTable.NameOf(index)).Append('\'');
            }
        }

        text.Append('.');
        SendToCharacter.WriteLine(messages, text.ToString());
    }

    /// <summary>Prints the charges of a wand or staff.</summary>
    /// <param name="messages">Context of the caster.</param>
    /// <param name="item">Object being examined.</param>
    private static void DescribeCharges(in CommandContext messages, GameObject item)
    {
        StringBuilder text = new();

        text.Append("Has ").Append(item.Value[2]).Append(" charges of level ").Append(item.Value[0]);

        int index = item.Value[3];

        if (index >= 0 && index < SkillTable.Count)
        {
            text.Append(" '").Append(SkillTable.NameOf(index)).Append('\'');
        }

        text.Append('.');
        SendToCharacter.WriteLine(messages, text.ToString());
    }

    /// <summary>Prints the capacity and flags of a container or pit.</summary>
    /// <param name="messages">Context of the caster.</param>
    /// <param name="item">Object being examined.</param>
    private static void DescribeContainer(in CommandContext messages, GameObject item)
    {
        SendToCharacter.WriteLine(
            messages,
            $"Capacity: {item.Value[0]}#  Maximum weight: {item.Value[3]}#  "
            + $"flags: {FlagNames.Container(item.Value[1])}");

        if (item.Value[4] != 100)
        {
            SendToCharacter.WriteLine(messages, $"Weight multiplier: {item.Value[4]}%");
        }
    }

    /// <summary>Prints a weapon's type, damage, and flags.</summary>
    /// <param name="messages">Context of the caster.</param>
    /// <param name="item">Object being examined.</param>
    private static void DescribeWeapon(in CommandContext messages, GameObject item)
    {
        StringBuilder text = new();

        text.Append("Weapon type is ").Append(WeaponKindName(item.Value[0])).Append('.');

        SendToCharacter.WriteLine(messages, text.ToString());

        if (item.Prototype.Clan != 0)
        {
            SendToCharacter.WriteLine(messages, "Damage is variable.");
        }
        else if (item.Prototype.NewFormat)
        {
            int average = (1 + item.Value[2]) * item.Value[1] / 2;

            SendToCharacter.WriteLine(
                messages,
                $"Damage is {item.Value[1]}d{item.Value[2]} (average {average}).");
        }
        else
        {
            int average = (item.Value[1] + item.Value[2]) / 2;

            SendToCharacter.WriteLine(
                messages,
                $"Damage is {item.Value[1]} to {item.Value[2]} (average {average}).");
        }

        if (item.Value[4] != 0)
        {
            SendToCharacter.WriteLine(
                messages,
                $"Weapons flags: {FlagNames.Weapon((WeaponFlags)item.Value[4])}");
        }
    }

    /// <summary>
    /// The type words <c>spell_identify</c> prints for a weapon's <c>value[0]</c>.
    /// </summary>
    /// <param name="weaponType">Weapon type from <c>value[0]</c>.</param>
    /// <returns>The word, or <c>unknown</c>.</returns>
    /// <remarks>
    /// These are the strings in the source's own <c>switch</c>, not the shorter column of
    /// <c>weapon_table</c>: ROT 1.4 prints a spear and a staff as one type because they share
    /// a skill slot, and the same for a mace and a club.
    /// </remarks>
    private static string WeaponKindName(int weaponType) => weaponType switch
    {
        WeaponTypes.Exotic => "exotic",
        WeaponTypes.Sword => "sword",
        WeaponTypes.Dagger => "dagger",
        WeaponTypes.Spear => "spear/staff",
        WeaponTypes.Mace => "mace/club",
        WeaponTypes.Axe => "axe",
        WeaponTypes.Flail => "flail",
        WeaponTypes.Whip => "whip",
        WeaponTypes.Polearm => "polearm",
        _ => "unknown",
    };

    /// <summary>Prints an armour's four armour classes.</summary>
    /// <param name="messages">Context of the caster.</param>
    /// <param name="item">Object being examined.</param>
    private static void DescribeArmor(in CommandContext messages, GameObject item)
    {
        if (item.Prototype.Clan != 0)
        {
            SendToCharacter.WriteLine(messages, "Armor class is variable.");
            return;
        }

        SendToCharacter.WriteLine(
            messages,
            $"Armor class is {item.Value[0]} pierce, {item.Value[1]} bash, {item.Value[2]} slash, "
            + $"and {item.Value[3]} vs. magic.");
    }

    /// <summary>Prints one apply line, with its duration when the affect has one.</summary>
    /// <param name="messages">Context of the caster.</param>
    /// <param name="data">Apply being printed.</param>
    /// <param name="duration">Hours left, or null for a prototype's permanent apply.</param>
    /// <param name="instance">Whether this is the instance loop, which reports weapon flags.</param>
    private static void DescribeApply(
        in CommandContext messages,
        AffectData data,
        int? duration,
        bool instance)
    {
        if (data.Location == ApplyLocations.None || data.Modifier == 0)
        {
            return;
        }

        StringBuilder text = new();

        text.Append("Affects ").Append(ApplyLocations.NameOf(data.Location))
            .Append(" by ").Append(data.Modifier);

        if (duration is int hours && hours > -1)
        {
            text.Append(", ").Append(hours).Append(" hours.");
        }
        else
        {
            text.Append('.');
        }

        SendToCharacter.WriteLine(messages, text.ToString());

        if (data.BitVector == 0)
        {
            return;
        }

        string line = data.Where switch
        {
            AffectWhere.Affects => $"Adds {FlagNames.Affected((AffectedBy)data.BitVector)} affect.",
            AffectWhere.Object => $"Adds {FlagNames.Extra((ExtraFlags)data.BitVector)} object flag.",
            AffectWhere.Weapon when instance =>
                $"Adds {FlagNames.Weapon((WeaponFlags)data.BitVector)} weapon flags.",
            AffectWhere.Immune =>
                $"Adds immunity to {FlagNames.Immunity((ImmunityFlags)data.BitVector)}.",
            AffectWhere.Resist =>
                $"Adds resistance to {FlagNames.Resistance((ResistanceFlags)data.BitVector)}.",
            AffectWhere.Vulnerable =>
                $"Adds vulnerability to {FlagNames.Vulnerability((VulnerabilityFlags)data.BitVector)}.",
            AffectWhere.Shields => $"Adds {FlagNames.Shield((ShieldFlags)data.BitVector)} shield.",
            _ => $"Unknown bit {(int)data.Where}: {data.BitVector}",
        };

        SendToCharacter.WriteLine(messages, line);
    }
}
