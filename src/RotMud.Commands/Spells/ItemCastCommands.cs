// Ported from RoT 1.4 (rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Spells;

/// <summary>
/// The three verbs that fire a spell out of an item: <c>recite</c> for scrolls, <c>brandish</c>
/// for staffs, and <c>zap</c> for wands.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// All three share the same shape: refuse a wrong item or a too-high level, take two rounds of
/// lag, then roll against the item skill. Losing the roll still spends the charge, which is why
/// an untrained wielder burns wands rather than keeping them. The item is destroyed when the
/// last charge goes, and a scroll is destroyed whether or not it worked.
/// </para>
/// <para>
/// The rolls are `number_percent() >= 20 + skill * 4 / 5`, so a wielder with no training at all
/// has one chance in five and a master has almost none of failing.
/// </para>
/// <para>
/// A staff reaches only the target kinds the source's loop knows about: an ignored spell hits the
/// holder, an offensive one the opposite kind of character, a defensive one the same kind, and a
/// self spell only the holder. A staff of a spell that takes an object or a character, such as
/// `bless`, therefore reaches nobody, which is what the source does too, and the port spends the
/// charge rather than leaving a staff that can be brandished forever.
/// </para>
/// </remarks>
public static class ItemCastCommands
{
    /// <summary>The floor of every item skill check, the source's twenty.</summary>
    public const int BaseDifficulty = 20;

    /// <summary>The fraction of the skill that counts, the <c>* 4 / 5</c>.</summary>
    public const int SkillNumerator = 4;

    /// <summary>The divisor of that fraction.</summary>
    public const int SkillDenominator = 5;

    /// <summary>Learning multiplier for a use of an item, the source's two.</summary>
    private const int ItemMultiplier = 2;

    /// <summary>Runs <c>recite</c>, the <c>do_recite</c> port from <c>act_obj.c:2746</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Scroll name, then an optional target name.</param>
    public static void Recite(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> scrollName = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> targetName = ArgumentReader.Word(rest, out _);

        if (ObjectSearch.FindCarriedUnworn(actor, scrollName) is not GameObject scroll)
        {
            SendToCharacter.WriteLine(context, "You do not have that scroll.");
            return;
        }

        if (scroll.ItemType != ItemTypes.Scroll)
        {
            SendToCharacter.WriteLine(context, "You can recite only scrolls.");
            return;
        }

        if (actor.Vitals.Stun > 0)
        {
            SendToCharacter.WriteLine(context, "You're still a little woozy.");
            return;
        }

        if (actor.Level < scroll.Level)
        {
            SendToCharacter.WriteLine(context, "This scroll is too complex for you to comprehend.");
            return;
        }

        actor.Wait = Math.Max(actor.Wait, 2 * PulseConstants.PulseViolence);

        Character? victim = null;
        GameObject? item = null;

        if (targetName.IsEmpty)
        {
            victim = actor;
        }
        else
        {
            victim = RoomSearch.FindCharacter(context, actor.InRoom, targetName);

            if (victim is null && (item = ObjectSearch.FindHere(actor, targetName)) is null)
            {
                SendToCharacter.WriteLine(context, "You can't find it.");
                return;
            }
        }

        Act.Write(context, "$n recites $p.", ActTarget.ToRoom, item: scroll);
        Act.Write(context, "You recite $p.", ActTarget.ToChar, item: scroll);

        int scrolls = SkillPercent(actor, "scrolls");

        if (Roll.Percent(context.Generator) >= BaseDifficulty + (scrolls * SkillNumerator / SkillDenominator))
        {
            SendToCharacter.WriteLine(context, "You mispronounce a syllable.");
            SkillImprove.Check(context, actor, SkillSlots.Scrolls, false, ItemMultiplier);
        }
        else
        {
            SpellContext spells = Ambient(context);

            for (int index = 1; index <= 4; index++)
            {
                ObjCast.Cast(spells, SlotOf(scroll, index), scroll.Value[0], actor, victim, item);
            }

            SkillImprove.Check(context, actor, SkillSlots.Scrolls, true, ItemMultiplier);
        }

        Destroy(context.World, actor, scroll);
    }

    /// <summary>Runs <c>brandish</c>, the <c>do_brandish</c> port from <c>act_obj.c:2823</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored; the staff has to be held.</param>
    public static void Brandish(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.GetEquipment(WearSlots.Hold) is not GameObject staff)
        {
            SendToCharacter.WriteLine(context, "You hold nothing in your hand.");
            return;
        }

        if (staff.ItemType != ItemTypes.Staff)
        {
            SendToCharacter.WriteLine(context, "You can brandish only with a staff.");
            return;
        }

        if (actor.Vitals.Stun > 0)
        {
            SendToCharacter.WriteLine(context, "You're still a little woozy.");
            return;
        }

        int skill = SlotOf(staff, 3);

        if (skill <= 0 || skill >= SkillTable.Count || Spells.Find(skill) is null)
        {
            return;
        }

        actor.Wait = Math.Max(actor.Wait, 2 * PulseConstants.PulseViolence);

        if (staff.Value[2] > 0)
        {
            Act.Write(context, "$n brandishes $p.", ActTarget.ToRoom, item: staff);
            Act.Write(context, "You brandish $p.", ActTarget.ToChar, item: staff);

            int staves = SkillPercent(actor, "staves");

            if (actor.Level < staff.Level
                || Roll.Percent(context.Generator) >= BaseDifficulty + (staves * SkillNumerator / SkillDenominator))
            {
                Act.Write(context, "You fail to invoke $p.", ActTarget.ToChar, item: staff);
                Act.Write(context, "...and nothing happens.", ActTarget.ToRoom);
                SkillImprove.Check(context, actor, SkillSlots.Staves, false, ItemMultiplier);
            }
            else
            {
                SpellContext spells = Ambient(context);
                int kind = SkillTable.TargetOf(skill);

                for (Character? vch = actor.InRoom?.People; vch is not null; vch = vch.NextInRoom)
                {
                    if (!BrandishTarget(kind, actor, vch))
                    {
                        continue;
                    }

                    ObjCast.Cast(spells, skill, staff.Value[0], actor, vch, null);
                    SkillImprove.Check(context, actor, SkillSlots.Staves, true, ItemMultiplier);
                }
            }
        }

        staff.Value[2]--;

        if (staff.Value[2] <= 0)
        {
            Act.Write(context, "$n's $p blazes bright and is gone.", ActTarget.ToRoom, item: staff);
            Act.Write(context, "Your $p blazes bright and is gone.", ActTarget.ToChar, item: staff);
            Destroy(context.World, actor, staff);
        }
    }

    /// <summary>Runs <c>zap</c>, the <c>do_zap</c> port from <c>act_obj.c:2918</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name, or empty to use the current opponent.</param>
    public static void Zap(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> targetName = ArgumentReader.Word(argument, out _);

        if (targetName.IsEmpty && actor.Fighting is null)
        {
            SendToCharacter.WriteLine(context, "Zap whom or what?");
            return;
        }

        if (actor.GetEquipment(WearSlots.Hold) is not GameObject wand)
        {
            SendToCharacter.WriteLine(context, "You hold nothing in your hand.");
            return;
        }

        if (wand.ItemType != ItemTypes.Wand)
        {
            SendToCharacter.WriteLine(context, "You can zap only with a wand.");
            return;
        }

        if (actor.Vitals.Stun > 0)
        {
            SendToCharacter.WriteLine(context, "You're still a little woozy.");
            return;
        }

        Character? victim = null;
        GameObject? item = null;

        if (targetName.IsEmpty)
        {
            victim = actor.Fighting;

            if (victim is null)
            {
                SendToCharacter.WriteLine(context, "Zap whom or what?");
                return;
            }
        }
        else
        {
            victim = RoomSearch.FindCharacter(context, actor.InRoom, targetName);

            if (victim is null && (item = ObjectSearch.FindHere(actor, targetName)) is null)
            {
                SendToCharacter.WriteLine(context, "You can't find it.");
                return;
            }
        }

        actor.Wait = Math.Max(actor.Wait, 2 * PulseConstants.PulseViolence);

        if (wand.Value[2] > 0)
        {
            if (victim is not null)
            {
                Act.Write(context, "$n zaps $N with $p.", ActTarget.ToRoom, victim, wand);
                Act.Write(context, "You zap $N with $p.", ActTarget.ToChar, victim, wand);
            }
            else
            {
                Act.Write(context, "$n zaps $P with $p.", ActTarget.ToRoom, item: wand, targetItem: item);
                Act.Write(context, "You zap $P with $p.", ActTarget.ToChar, item: wand, targetItem: item);
            }

            int wands = SkillPercent(actor, "wands");

            if (actor.Level < wand.Level
                || Roll.Percent(context.Generator) >= BaseDifficulty + (wands * SkillNumerator / SkillDenominator))
            {
                Act.Write(context, "Your efforts with $p produce only smoke and sparks.", ActTarget.ToChar, item: wand);
                Act.Write(
                    context,
                    "$n's efforts with $p produce only smoke and sparks.",
                    ActTarget.ToRoom,
                    item: wand);

                SkillImprove.Check(context, actor, SkillSlots.Wands, false, ItemMultiplier);
            }
            else
            {
                ObjCast.Cast(Ambient(context), SlotOf(wand, 3), wand.Value[0], actor, victim, item);
                SkillImprove.Check(context, actor, SkillSlots.Wands, true, ItemMultiplier);
            }
        }

        wand.Value[2]--;

        if (wand.Value[2] <= 0)
        {
            Act.Write(context, "$n's $p explodes into fragments.", ActTarget.ToRoom, item: wand);
            Act.Write(context, "Your $p explodes into fragments.", ActTarget.ToChar, item: wand);
            Destroy(context.World, actor, wand);
        }
    }

    /// <summary>Whether a brandish reaches one occupant, the source's target switch.</summary>
    /// <param name="target">Skill's target kind.</param>
    /// <param name="caster">Character brandishing.</param>
    /// <param name="other">Occupant being considered.</param>
    /// <returns>Whether the occupant is a target.</returns>
    private static bool BrandishTarget(int target, Character caster, Character other) => target switch
    {
        SpellTargets.Ignore => ReferenceEquals(other, caster),
        SpellTargets.CharOffensive => caster.IsNpc ? !other.IsNpc : other.IsNpc,
        SpellTargets.CharDefensive => caster.IsNpc ? other.IsNpc : !other.IsNpc,
        SpellTargets.CharSelf => ReferenceEquals(other, caster),
        _ => false,
    };

    /// <summary>Reads a spell slot out of an item's <c>value</c> array.</summary>
    /// <param name="item">Item to read.</param>
    /// <param name="index">Index into <c>value</c>.</param>
    /// <returns>The slot, or -1 when the array is too short.</returns>
    private static int SlotOf(GameObject item, int index) =>
        (uint)index < (uint)item.Value.Length ? item.Value[index] : -1;

    /// <summary>Learned percentage of an item skill by name.</summary>
    /// <param name="actor">Character wielding the item.</param>
    /// <param name="name">Skill name from the table.</param>
    /// <returns>The percentage, or zero when the character has not learned it.</returns>
    private static int SkillPercent(Character actor, string name) =>
        CombatMath.SkillPercent(actor, SkillTable.Lookup(name));

    /// <summary>Builds the ambient spell state out of a command context.</summary>
    /// <param name="context">Command context.</param>
    /// <returns>The state the spell routines need.</returns>
    private static SpellContext Ambient(in CommandContext context) =>
        new(context.World, context.Sink, context.Generator, new Fight(context.World, context.Sink, context.Generator));

    /// <summary>Takes an item out of the world, worn slot first.</summary>
    /// <param name="world">World the item leaves.</param>
    /// <param name="actor">Character holding it.</param>
    /// <param name="item">Item to destroy.</param>
    private static void Destroy(MudWorld world, Character actor, GameObject item) =>
        Spells.Extract(world, actor, item);
}

/// <summary>The three item skills, resolved once per process.</summary>
internal static class SkillSlots
{
    /// <summary><c>gsn_scrolls</c>.</summary>
    public static readonly int Scrolls = SkillTable.Lookup("scrolls");

    /// <summary><c>gsn_staves</c>.</summary>
    public static readonly int Staves = SkillTable.Lookup("staves");

    /// <summary><c>gsn_wands</c>.</summary>
    public static readonly int Wands = SkillTable.Lookup("wands");
}
