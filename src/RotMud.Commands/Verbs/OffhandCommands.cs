// Ported from RoT 1.4 (rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The two off-hand weapon verbs: <c>do_second</c> (<c>act_obj.c:3902</c>), which wields a second
/// weapon, and <c>do_envenom</c> (<c>act_obj.c:1438</c>), which poisons one.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>second</c> is a long ladder of refusals because a second weapon is a real advantage: it
/// needs a primary weapon, neither weapon may need both hands, the off-hand blade must be light
/// enough for the wielder's strength and no heavier than the primary, and a shield or a held item
/// blocks it except for the classes that levitate one. The three caster classes get their shield
/// back at a level threshold, which is why the shield test is a class name comparison.
/// </para>
/// <para>
/// <c>envenom</c> treats food, drink, and an edged weapon. A blessed or fireproof object refuses,
/// a weapon that is already poisoned refuses, and a blunt weapon cannot be envenomed at all. The
/// weapon affect it writes is a <c>TO_WEAPON</c> poison whose level and duration scale with how
/// well the roll went, so a better roll makes a stronger venom.
/// </para>
/// </remarks>
public static class OffhandCommands
{
    private const int OffhandMultiplier = 2;

    private const int FoodImprovement = 4;

    private const int WeaponImprovement = 3;

    /// <summary><c>gsn_envenom</c>.</summary>
    private static readonly int GsnEnvenom = SkillTable.Lookup("envenom");

    /// <summary><c>gsn_poison</c>, which the weapon affect is typed as.</summary>
    private static readonly int GsnPoison = SkillTable.Lookup("poison");

    /// <summary><c>gsn_dual_wield</c>.</summary>
    private static readonly int GsnDualWield = SkillTable.Lookup("dual wield");

    /// <summary>Runs <c>second</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Keyword of a carried weapon.</param>
    public static void Second(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Wear which weapon in your off-hand?");
            return;
        }

        if (ObjectSearch.FindCarriedUnworn(actor, argument) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, "You have no such thing in your backpack.");
            return;
        }

        if ((item.WearFlags & WearFlags.Wield) == 0)
        {
            SendToCharacter.WriteLine(context, "You can't second that!");
            return;
        }

        if (actor.GetEquipment(WearSlots.Shield) is not null && !CanUseShieldAndOffhand(actor))
        {
            SendToCharacter.WriteLine(context, "You cannot use a secondary weapon while using a shield.");
            return;
        }

        if (actor.GetEquipment(WearSlots.Hold) is not null)
        {
            SendToCharacter.WriteLine(context, "You cannot use a secondary weapon while holding an item.");
            return;
        }

        if (!PassesObjectLevel(actor, item))
        {
            SendToCharacter.Write(context, "You must be level ");
            SendToCharacter.Write(context, VerbText.Number(item.Level));
            SendToCharacter.WriteLine(context, " to use this object.");
            Act.Write(context, "$n tries to use $p, but is too inexperienced.", ActTarget.ToRoom, item: item);
            return;
        }

        if (actor.GetEquipment(WearSlots.Wield) is not GameObject primary)
        {
            SendToCharacter.WriteLine(
                context,
                "You need to wield a primary weapon, before using a secondary one!");
            return;
        }

        if (HasTwoHands(primary))
        {
            SendToCharacter.WriteLine(context, "Your primary weapon requires {z{Bboth{x hands!");
            return;
        }

        if (HasTwoHands(item))
        {
            SendToCharacter.WriteLine(context, "This weapon requires {z{Bboth{x hands!");
            return;
        }

        int strength = actor.GetCurrentStat(Stats.Strength);
        if (item.TotalWeight > AttributeTables.WieldWeight(strength) * 8)
        {
            SendToCharacter.WriteLine(
                context,
                "This weapon is too heavy to be used as a secondary weapon by you.");
            return;
        }

        if (item.TotalWeight > primary.TotalWeight)
        {
            SendToCharacter.WriteLine(
                context,
                "Your secondary weapon cannot be heavier than the primary one.");
            return;
        }

        if (actor.GetEquipment(WearSlots.WieldSecondary) is GameObject held)
        {
            actor.Unwear(held);
        }

        if (actor.GetEquipment(WearSlots.Shield) is GameObject shield && LevitatesShield(actor))
        {
            Act.Write(context, "$n levitates $p in front of $m.", ActTarget.ToRoom, item: shield);
            Act.Write(context, "You levitate $p in front of you.", ActTarget.ToChar, item: shield);
        }

        Act.Write(context, "$n wields $p in $s off-hand.", ActTarget.ToRoom, item: item);
        Act.Write(context, "You wield $p in your off-hand.", ActTarget.ToChar, item: item);
        actor.Wear(item, WearSlots.WieldSecondary);

        int weaponSkill = WeaponTypes.SkillOf(item.Value[0]);

        if (weaponSkill < 0)
        {
            return;
        }

        int skill = (CombatMath.SkillPercent(actor, weaponSkill) * CombatMath.SkillPercent(actor, GsnDualWield)) / 100;

        string line = skill switch
        {
            >= 100 => "$p feels like a part of you!",
            > 85 => "You feel quite confident with $p.",
            > 70 => "You are skilled with $p.",
            > 50 => "Your skill with $p is adequate.",
            > 25 => "$p feels a little clumsy in your hands.",
            > 1 => "You fumble and almost drop $p.",
            _ => "You don't even know which end is up on $p.",
        };

        Act.Write(context, line, ActTarget.ToChar, item: item);
    }

    /// <summary>Runs <c>envenom</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Keyword of a carried object.</param>
    public static void Envenom(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (ObjectSearch.FindCarried(actor, argument) is not GameObject item)
        {
            SendToCharacter.WriteLine(
                context,
                argument.IsEmpty ? "Envenom what item?" : "You don't have that item.");
            return;
        }

        int skill = CombatMath.SkillPercent(actor, GsnEnvenom);

        if (skill < 1)
        {
            SendToCharacter.WriteLine(context, "Are you crazy? You'd poison yourself!");
            return;
        }

        if (item.ItemType is ItemTypes.Food or ItemTypes.DrinkContainer)
        {
            EnvenomFood(context, actor, item, skill);
            return;
        }

        if (item.ItemType == ItemTypes.Weapon)
        {
            EnvenomWeapon(context, actor, item, skill);
            return;
        }

        Act.Write(context, "You can't poison $p.", ActTarget.ToChar, item: item);
    }

    private static void EnvenomFood(
        in CommandContext context,
        Character actor,
        GameObject item,
        int skill)
    {
        if ((item.ExtraFlags & (ExtraFlags.Bless | ExtraFlags.BurnProof)) != 0)
        {
            Act.Write(context, "You fail to poison $p.", ActTarget.ToChar, item: item);
            return;
        }

        if (Roll.Percent(context.Generator) < skill)
        {
            Act.Write(context, "$n treats $p with deadly poison.", ActTarget.ToRoom, item: item);
            Act.Write(context, "You treat $p with deadly poison.", ActTarget.ToChar, item: item);

            if (item.Value[3] == 0)
            {
                item.Value[3] = 1;
                SkillImprove.Check(context, actor, GsnEnvenom, true, FoodImprovement);
            }

            Wait(context, actor);
            return;
        }

        Act.Write(context, "You fail to poison $p.", ActTarget.ToChar, item: item);

        if (item.Value[3] == 0)
        {
            SkillImprove.Check(context, actor, GsnEnvenom, false, FoodImprovement);
        }

        Wait(context, actor);
    }

    private static void EnvenomWeapon(
        in CommandContext context,
        Character actor,
        GameObject item,
        int skill)
    {
        if (IsProtectedWeapon(item))
        {
            Act.Write(context, "You can't seem to envenom $p.", ActTarget.ToChar, item: item);
            return;
        }

        int attack = item.Value.Length > 3 ? item.Value[3] : 0;

        if (attack < 0 || AttackTable.ClassOf(attack) == DamageClass.Bash)
        {
            SendToCharacter.WriteLine(context, "You can only envenom edged weapons.");
            return;
        }

        if ((item.Value.Length > 4 && ((WeaponFlags)item.Value[4] & WeaponFlags.Poison) != 0))
        {
            Act.Write(context, "$p is already envenomed.", ActTarget.ToChar, item: item);
            return;
        }

        int percent = Roll.Percent(context.Generator);

        if (percent < skill)
        {
            item.Affects.Add(new Affect
            {
                Where = AffectWhere.Weapon,
                Type = GsnPoison,
                Level = actor.Level * percent / 100,
                Duration = actor.Level / 2 * percent / 100,
                Location = ApplyLocations.None,
                Modifier = 0,
                BitVector = (ulong)WeaponFlags.Poison,
            });

            Act.Write(context, "$n coats $p with deadly venom.", ActTarget.ToRoom, item: item);
            Act.Write(context, "You coat $p with venom.", ActTarget.ToChar, item: item);
            SkillImprove.Check(context, actor, GsnEnvenom, true, WeaponImprovement);
            Wait(context, actor);
            return;
        }

        Act.Write(context, "You fail to envenom $p.", ActTarget.ToChar, item: item);
        SkillImprove.Check(context, actor, GsnEnvenom, false, WeaponImprovement);
        Wait(context, actor);
    }

    private static void Wait(in CommandContext context, Character actor) =>
        actor.Wait = Math.Max(actor.Wait, SkillTable.BeatsOf(GsnEnvenom));

    private static bool IsProtectedWeapon(GameObject item)
    {
        if ((item.ExtraFlags & (ExtraFlags.Bless | ExtraFlags.BurnProof)) != 0)
        {
            return true;
        }

        WeaponFlags flags = item.Value.Length > 4 ? (WeaponFlags)item.Value[4] : WeaponFlags.None;

        return (flags & (WeaponFlags.Flaming
            | WeaponFlags.Frost
            | WeaponFlags.Vampiric
            | WeaponFlags.Sharp
            | WeaponFlags.Vorpal
            | WeaponFlags.Shocking)) != 0;
    }

    private static bool HasTwoHands(GameObject item) =>
        item.Value.Length > 4 && ((WeaponFlags)item.Value[4] & WeaponFlags.TwoHands) != 0;

    /// <summary>
    /// Whether an object's level is within what the wearer may use, the class-split gate
    /// <c>do_second</c> applies before it looks at the primary weapon.
    /// </summary>
    private static bool PassesObjectLevel(Character actor, GameObject item)
    {
        if (actor.Level >= item.Level)
        {
            return true;
        }

        int ceiling = actor.Class < SkillTable.ClassCount / 2 ? 19 : 27;

        return item.Level <= ceiling;
    }

    /// <summary>
    /// Whether a shield may stay in place beside an off-hand weapon, the class and level test of
    /// <c>do_second</c>.
    /// </summary>
    private static bool CanUseShieldAndOffhand(Character actor)
    {
        ReadOnlySpan<char> name = ClassTable.NameOf(actor.Class);

        if (!IsCaster(name))
        {
            return false;
        }

        if (Matches(name, "cleric"))
        {
            return actor.Level >= 50;
        }

        if (Matches(name, "priest"))
        {
            return actor.Level >= 25;
        }

        if (Matches(name, "strider"))
        {
            return actor.Level >= 50;
        }

        return true;
    }

    /// <summary>
    /// Whether the shield is levitated rather than simply kept, the second half of the same test
    /// which uses the level the character has to reach.
    /// </summary>
    private static bool LevitatesShield(Character actor)
    {
        ReadOnlySpan<char> name = ClassTable.NameOf(actor.Class);

        if (!IsCaster(name))
        {
            return false;
        }

        if (Matches(name, "cleric") || Matches(name, "strider"))
        {
            return actor.Level > 49;
        }

        if (Matches(name, "priest"))
        {
            return actor.Level > 24;
        }

        return true;
    }

    private static bool IsCaster(ReadOnlySpan<char> name) =>
        Matches(name, "mage")
        || Matches(name, "wizard")
        || Matches(name, "cleric")
        || Matches(name, "priest")
        || Matches(name, "strider");

    private static bool Matches(ReadOnlySpan<char> name, ReadOnlySpan<char> candidate) =>
        name.Equals(candidate, StringComparison.Ordinal);
}
