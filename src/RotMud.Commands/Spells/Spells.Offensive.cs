// Ported from RoT 1.4 (rot14-src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Commands.Spells;

/// <summary>
/// The offensive half of <c>magic.c</c> below the opening four spells: the eight blasts, the two
/// spells that reach past one target, and the four that strip what another caster put there.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Every blast here is the same three steps: build the damage from a dice roll or a level
/// ladder, halve it when the victim saves, and call <c>damage_old</c>. The saving throw is the
/// only difference between them, and it is the victim's resistance to the damage class rather
/// than a flat chance, which is why a fire giant shrugs off <c>flamestrike</c> and not
/// <c>acid blast</c>.
/// </para>
/// <para>
/// The dispels share one ladder. The source writes the list of spells to strip twice, in
/// <c>spell_dispel_magic</c> and again in <c>spell_cancellation</c>, and the two copies differ
/// only in that the first repeats its sanctuary-shield block by accident. The port keeps one
/// table and one walk over it.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary>Runs <c>spell_acid_blast</c> from <c>magic.c:892</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void AcidBlast(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        int damage = new DiceRoll(level, 12).Roll(context.Random);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Acid, context.Random))
        {
            damage /= 2;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Acid);
    }

    /// <summary>Runs <c>spell_lightning_bolt</c> from <c>magic.c:3950</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void LightningBolt(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        int damage = RolledDamage(context, LightningBoltDamage, level, victim, DamageClass.Lightning);

        DealDamage(context, caster, victim, damage, skill, DamageClass.Lightning);
    }

    /// <summary>Runs <c>spell_colour_spray</c> from <c>magic.c:1643</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The one blast with a second effect: a victim who fails the save is blinded at half the
    /// cast level as well, which the source reaches by calling the blindness spell itself.
    /// </remarks>
    public static void ColourSpray(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        int capped = Math.Clamp(level, 0, ColourSprayDamage.Length - 1);
        int damage = Roll.Range(context.Random, ColourSprayDamage[capped] / 2, ColourSprayDamage[capped] * 2);

        if (SpellSave.SavesSpell(capped, victim, DamageClass.Light, context.Random))
        {
            damage /= 2;
        }
        else
        {
            Blindness(context, SpellSlots.Blindness, capped / 2, caster, victim, null);
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Light);
    }

    /// <summary>Runs <c>spell_flamestrike</c> from <c>magic.c:3030</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Flamestrike(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        int damage = new DiceRoll(6 + (level / 2), 8).Roll(context.Random);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Fire, context.Random))
        {
            damage /= 2;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Fire);
    }

    /// <summary>Runs <c>spell_cause_light</c> from <c>magic.c:1380</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void CauseLight(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;
        _ = victim;

        Cause(context, skill, caster, victim, new DiceRoll(1, 8).Roll(context.Random) + (level / 3));
    }

    /// <summary>Runs <c>spell_cause_serious</c> from <c>magic.c:1412</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void CauseSerious(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        Cause(context, skill, caster, victim, new DiceRoll(2, 8).Roll(context.Random) + (level / 2));
    }

    /// <summary>Runs <c>spell_cause_critical</c> from <c>magic.c:1396</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void CauseCritical(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        Cause(context, skill, caster, victim, new DiceRoll(3, 8).Roll(context.Random) + level - 6);
    }

    /// <summary>Runs <c>spell_harm</c> from <c>magic.c:3289</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The damage is the victim's own hit points less a d4, floored at twenty, so the spell is
    /// lethal to the healthy and useless against the dying. A save caps it at fifty and the
    /// whole spell at a hundred.
    /// </remarks>
    public static void Harm(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        int damage = Math.Max(20, victim.Vitals.Hit - new DiceRoll(1, 4).Roll(context.Random));

        if (SpellSave.SavesSpell(level, victim, DamageClass.Harm, context.Random))
        {
            damage = Math.Min(50, damage / 2);
        }

        DealDamage(context, caster, victim, Math.Min(100, damage), skill, DamageClass.Harm);
    }

    /// <summary>Runs <c>spell_dispel_evil</c> from <c>magic.c:2209</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// An evil caster's own god turns the spell on them, a good victim is protected outright,
    /// and a neutral one is not worth the mana. The damage is capped by the victim's own hit
    /// points only when those are already low.
    /// </remarks>
    public static void DispelEvil(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        if (!caster.IsNpc && CombatMath.AlignmentOf(caster) == AlignmentBand.Evil)
        {
            victim = caster;
        }

        if (CombatMath.AlignmentOf(victim) == AlignmentBand.Good)
        {
            Act.Write(context.For(caster), "Thoth protects $N.", ActTarget.ToRoom, victim);
            return;
        }

        if (CombatMath.AlignmentOf(victim) == AlignmentBand.Neutral)
        {
            Act.Write(context.For(caster), "$N does not seem to be affected.", ActTarget.ToChar, victim);
            return;
        }

        int rolled = new DiceRoll(level, 4).Roll(context.Random);
        int damage = victim.Vitals.Hit > caster.Level * 4 ? rolled : Math.Max(victim.Vitals.Hit, rolled);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Holy, context.Random))
        {
            damage /= 2;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Holy);
    }

    /// <summary>Runs <c>spell_dispel_good</c> from <c>magic.c:2247</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void DispelGood(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        if (!caster.IsNpc && CombatMath.AlignmentOf(caster) == AlignmentBand.Good)
        {
            victim = caster;
        }

        if (CombatMath.AlignmentOf(victim) == AlignmentBand.Evil)
        {
            Act.Write(context.For(caster), "Belan protects $N.", ActTarget.ToRoom, victim);
            return;
        }

        if (CombatMath.AlignmentOf(victim) == AlignmentBand.Neutral)
        {
            Act.Write(context.For(caster), "$N does not seem to be affected.", ActTarget.ToChar, victim);
            return;
        }

        int rolled = new DiceRoll(level, 4).Roll(context.Random);
        int damage = victim.Vitals.Hit > caster.Level * 4 ? rolled : Math.Max(victim.Vitals.Hit, rolled);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Negative, context.Random))
        {
            damage /= 2;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Negative);
    }

    /// <summary>Runs <c>spell_earthquake</c> from <c>magic.c:2476</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the spell hits the room.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The only spell that always reaches everybody the caster may legally hit. A victim who
    /// is flying takes nothing, and everyone in the area, hit or not, feels the tremor.
    /// </remarks>
    public static void Earthquake(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = victim;
        _ = target;

        CommandContext messages = context.For(caster);

        SendToCharacter.WriteLine(messages, "The earth trembles beneath your feet!");
        Act.Write(messages, "$n makes the earth tremble and shiver.", ActTarget.ToRoom);

        if (caster.InRoom is not Room room)
        {
            return;
        }

        foreach (Character other in context.World.Characters)
        {
            if (other.InRoom is null)
            {
                continue;
            }

            if (!ReferenceEquals(other.InRoom, room))
            {
                if (ReferenceEquals(other.InRoom.Area, room.Area))
                {
                    SendToCharacter.WriteLine(context.For(other), "The earth trembles and shivers.");
                }

                continue;
            }

            if (ReferenceEquals(other, caster) || context.Fight.IsSafeSpell(caster, other, area: true))
            {
                continue;
            }

            int damage = (other.AffectedBy & AffectedBy.Flying) != 0
                ? 0
                : level + new DiceRoll(2, 8).Roll(context.Random);

            DealDamage(context, caster, other, damage, skill, DamageClass.Bash);
        }
    }

    /// <summary>Runs <c>spell_chain_lightning</c> from <c>magic.c:1426</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">First target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// One bolt that hops from victim to victim, losing four levels of strength a hop, and it
    /// refuses to strike the same character twice in a row. When nothing is left to arc to it
    /// grounds out through the caster, which is the whole risk of the spell.
    /// </remarks>
    public static void ChainLightning(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        CommandContext messages = context.For(caster);

        Act.Write(messages, "A lightning bolt leaps from $n's hand and arcs to $N.", ActTarget.ToRoom, victim);
        Act.Write(messages, "A lightning bolt leaps from your hand and arcs to $N.", ActTarget.ToChar, victim);
        Act.Write(messages, "A lightning bolt leaps from $n's hand and hits you!", ActTarget.ToVictim, victim);

        DealDamage(context, caster, victim, ChainLightningDamage(context, level, victim), skill, DamageClass.Lightning);

        Character? last = victim;
        level -= 4;

        List<Character> occupants = [];

        if (caster.InRoom is Room room)
        {
            for (Character? other = room.People; other is not null; other = other.NextInRoom)
            {
                occupants.Add(other);
            }
        }

        while (level > 0)
        {
            bool found = false;

            foreach (Character next in occupants)
            {
                if (context.Fight.IsSafeSpell(caster, next, area: true)
                    || ReferenceEquals(next, last))
                {
                    continue;
                }

                found = true;
                last = next;

                CommandContext nextMessages = context.For(next);

                Act.Write(nextMessages, "The bolt arcs to $n!", ActTarget.ToRoom);
                Act.Write(nextMessages, "The bolt hits you!", ActTarget.ToChar);

                DealDamage(
                    context,
                    caster,
                    next,
                    ChainLightningDamage(context, level, next),
                    skill,
                    DamageClass.Lightning);

                level -= 4;
            }

            if (found)
            {
                continue;
            }

            if (ReferenceEquals(last, caster))
            {
                Act.Write(messages, "The bolt seems to have fizzled out.", ActTarget.ToRoom);
                Act.Write(messages, "The bolt grounds out through your body.", ActTarget.ToChar);
                return;
            }

            last = caster;

            Act.Write(messages, "The bolt arcs to $n...whoops!", ActTarget.ToRoom);
            SendToCharacter.WriteLine(messages, "You are struck by your own lightning!");

            DealDamage(
                context,
                caster,
                caster,
                ChainLightningDamage(context, level, caster),
                skill,
                DamageClass.Lightning);

            level -= 4;
        }
    }

    /// <summary>Runs <c>spell_dispel_magic</c> from <c>magic.c:2287</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// One saving throw decides whether the whole spell works, and then every affect on the
    /// list gets its own dispel test. The source also strips the sanctuary shield bit here,
    /// twice by accident; the port strips it once.
    /// </remarks>
    public static void DispelMagic(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        if (SpellSave.SavesSpell(level, victim, DamageClass.Other, context.Random))
        {
            SendToCharacter.WriteLine(context.For(victim), "You feel a brief tingling sensation.");
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        bool found = WalkDispelLadder(context, level, victim);

        if ((victim.ShieldedBy & ShieldFlags.Sanctuary) != 0
            && !SpellSave.SavesDispel(level, victim.Level, -1, context.Random)
            && !AffectEngine.IsAffected(victim, SpellSlots.Sanctuary))
        {
            victim.ShieldedBy &= ~ShieldFlags.Sanctuary;
            Act.Write(context.For(victim), "The white aura around $n's body vanishes.", ActTarget.ToRoom);
            found = true;
        }

        SendToCharacter.WriteLine(context.For(caster), found ? "Ok." : "Spell failed.");
    }

    /// <summary>Runs <c>spell_cancellation</c> from <c>magic.c:1210</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The same ladder two levels stronger and with no saving throw, which is why it is the
    /// spell a caster uses on their own side. It refuses a caster who is not already allowed to
    /// affect the target: a player against a mobile they do not own, or a mobile against a
    /// player.
    /// </remarks>
    public static void Cancellation(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        level += 2;

        bool owned = (caster.AffectedBy & AffectedBy.Charm) != 0
            && ReferenceEquals(caster.Master, victim);

        if ((!caster.IsNpc && victim.IsNpc && !owned) || (caster.IsNpc && !victim.IsNpc))
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed, try dispel magic.");
            return;
        }

        bool found = WalkDispelLadder(context, level, victim);

        SendToCharacter.WriteLine(context.For(caster), found ? "Ok." : "Spell failed.");
    }

    /// <summary>Applies one of the wound spells, which share everything but the roll.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="damage">Damage already rolled.</param>
    private static void Cause(
        in SpellContext context,
        int skill,
        Character caster,
        Character? victim,
        int damage)
    {
        if (victim is null)
        {
            return;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Harm);
    }

    /// <summary>Rolls one hop of the chain, the <c>dice(level, 6)</c> and its saving throw.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="level">Level of that hop.</param>
    /// <param name="victim">Victim of that hop.</param>
    /// <returns>Damage for the hop.</returns>
    /// <remarks>
    /// The inner loop of <c>spell_chain_lightning</c> walks every occupant of the room before it
    /// re-tests its level, so a room with more people than the level pays for reaches here with a
    /// negative one. <c>dice</c> answers zero for that (<c>db.c:3472</c> loops while the count is
    /// positive), and a <see cref="DiceRoll"/> would throw instead, so the hop is worth nothing
    /// rather than a fault.
    /// </remarks>
    private static int ChainLightningDamage(in SpellContext context, int level, Character victim)
    {
        int damage = level > 0 ? new DiceRoll(level, 6).Roll(context.Random) : 0;

        if (SpellSave.SavesSpell(level, victim, DamageClass.Lightning, context.Random))
        {
            damage /= 3;
        }

        return damage;
    }

    /// <summary>Walks the list of spells a dispel removes, the body both dispels share.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="level">Dispel level.</param>
    /// <param name="victim">Character being stripped.</param>
    /// <returns>Whether anything at all came off.</returns>
    private static bool WalkDispelLadder(in SpellContext context, int level, Character victim)
    {
        bool found = false;

        foreach ((int slot, string? line) in DispelLadder)
        {
            if (!Dispel.Check(victim, slot, level, context.Random))
            {
                continue;
            }

            found = true;

            if (line is not null)
            {
                Act.Write(context.For(victim), line, ActTarget.ToRoom);
            }
        }

        return found;
    }

    /// <summary>
    /// What a dispel removes, in the source's order, with the line each removal announces.
    /// </summary>
    /// <remarks>
    /// The source looks every one of these names up by string on every cast and repeats the
    /// whole list in both dispel spells. Slots are resolved once here, and a name the table
    /// does not carry resolves to -1, which no affect can match.
    /// </remarks>
    private static readonly (int Slot, string? Line)[] DispelLadder =
    [
        (SpellSlots.Armor, null),
        (SpellSlots.Bless, null),
        (SpellSlots.Blindness, "$n is no longer blinded."),
        (SpellSlots.Calm, "$n no longer looks so peaceful..."),
        (SpellSlots.ChangeSex, "$n looks more like $mself again."),
        (SpellSlots.CharmPerson, "$n regains $s free will."),
        (SpellSlots.ChillTouch, "$n looks warmer."),
        (SpellSlots.Curse, null),
        (SpellSlots.DetectEvil, null),
        (SpellSlots.DetectGood, null),
        (SpellSlots.DetectHidden, null),
        (SpellSlots.DetectInvis, null),
        (SpellSlots.DetectMagic, null),
        (SpellSlots.FaerieFire, "$n's outline fades."),
        (SpellSlots.Fly, "$n falls to the ground!"),
        (SpellSlots.Frenzy, "$n no longer looks so wild."),
        (SpellSlots.GiantStrength, "$n no longer looks so mighty."),
        (SpellSlots.Haste, "$n is no longer moving so quickly."),
        (SpellSlots.Infravision, null),
        (SpellSlots.Invisibility, "$n fades into existance."),
        (SpellSlots.MassInvisibility, "$n fades into existance."),
        (SpellSlots.PassDoor, null),
        (SpellSlots.ProtectionEvil, null),
        (SpellSlots.ProtectionGood, null),
        (SpellSlots.Sanctuary, "The white aura around $n's body vanishes."),
        (SpellSlots.Shield, "The shield protecting $n vanishes."),
        (SpellSlots.Sleep, null),
        (SpellSlots.Slow, "$n is no longer moving so slowly."),
        (SpellSlots.StoneSkin, "$n's skin regains its normal texture."),
        (SpellSlots.Weaken, "$n looks stronger."),
    ];

    /// <summary>The damage ladder for <c>lightning bolt</c>, from <c>spell_lightning_bolt</c>.</summary>
    private static readonly int[] LightningBoltDamage =
    [
        0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 25, 26, 28, 29,
        31, 32, 34, 35, 37, 38, 39, 40, 40, 40,
        41, 41, 42, 42, 42, 43, 43, 43, 44, 44,
        44, 45, 45, 45, 46, 46, 46, 47, 47, 47,
        48, 48, 48, 49, 49, 49, 50, 50, 50, 51,
        51, 51, 52, 52, 52, 53, 53, 53, 54, 54,
        54, 55, 55, 55, 56, 56, 56, 57, 57, 57,
        58, 58, 58, 59, 59, 59, 60, 60, 60, 61,
        61, 61, 62, 62, 62, 63, 63, 63, 64, 64,
    ];

    /// <summary>The damage ladder for <c>colour spray</c>, from <c>spell_colour_spray</c>.</summary>
    private static readonly int[] ColourSprayDamage =
    [
        0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        30, 32, 35, 37, 40, 42, 45, 47, 50, 52,
        55, 55, 55, 55, 55, 55, 56, 56, 57, 57,
        58, 58, 58, 58, 59, 59, 60, 60, 61, 61,
        61, 61, 62, 62, 63, 63, 64, 64, 64, 64,
        65, 65, 66, 66, 67, 67, 67, 67, 68, 68,
        69, 69, 70, 70, 70, 70, 71, 71, 72, 72,
        73, 73, 73, 73, 74, 74, 75, 75, 76, 76,
        76, 76, 77, 77, 78, 78, 79, 79, 79, 79,
    ];
}
