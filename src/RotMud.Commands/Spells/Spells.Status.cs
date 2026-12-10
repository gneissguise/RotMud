// Ported from RoT 1.4 (rot14-src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Commands.Spells;

/// <summary>
/// The status cohort: the four healing-and-curing spells, the five detection spells, the
/// light and movement buffs, invisibility, and the three spells that put a disease, a poison,
/// or a blindness on somebody.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Every one of these is an affect and a line, which is why they could not land before the
/// affect engine did. The shape is uniform: refuse if the target already has the bit or the
/// affect, otherwise store the affect and say so to the target and, when the caster is somebody
/// else, to the caster as well.
/// </para>
/// <para>
/// The object branches live here too, because a poison, an invisibility, and a detect poison
/// all name an item: poison writes the food or drink flag or envenoms a weapon, invisibility
/// sets the item flag, and detect poison reads the food or drink flag back.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary>The sentence four of the five detection spells share (`magic.c:2063`).</summary>
    private const string EyesTingleLine = "Your eyes tingle.";

    /// <summary>
    /// <c>spell_cure_critical</c>: the largest of the three curing heals.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void CureCritical(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        int heal = new DiceRoll(3, 8).Roll(context.Random) + level - 6;

        Heal(context, victim, caster, Math.Max(0, heal), "You feel better!");
    }

    /// <summary>
    /// <c>spell_cure_blindness</c>: strips the blindness affect with a dispel check.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void CureBlindness(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        CureStatus(
            context,
            caster,
            victim,
            level,
            SpellSlots.Blindness,
            "You aren't blind.",
            "$N doesn't appear to be blinded.",
            "Your vision returns!",
            "$n is no longer blinded.");
    }

    /// <summary>
    /// <c>spell_cure_disease</c>: strips the plague affect with a dispel check.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void CureDisease(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        CureStatus(
            context,
            caster,
            victim,
            level,
            SpellSlots.Plague,
            "You aren't ill.",
            "$N doesn't appear to be diseased.",
            "Your sores vanish.",
            "$n looks relieved as $s sores vanish.");
    }

    /// <summary>
    /// <c>spell_cure_poison</c>: strips the poison affect with a dispel check.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void CurePoison(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        CureStatus(
            context,
            caster,
            victim,
            level,
            SpellSlots.Poison,
            "You aren't poisoned.",
            "$N doesn't appear to be poisoned.",
            "A warm feeling runs through your body.",
            "$n looks much better.");
    }

    /// <summary><c>spell_detect_evil</c>: the evil-detection affect for a number of hours.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void DetectEvil(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        Detection(
            context,
            skill,
            level,
            caster,
            victim,
            AffectedBy.DetectEvil,
            "You can already sense evil.",
            "$N can already detect evil.",
            EyesTingleLine);
    }

    /// <summary><c>spell_detect_good</c>: the good-detection affect.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void DetectGood(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        Detection(
            context,
            skill,
            level,
            caster,
            victim,
            AffectedBy.DetectGood,
            "You can already sense good.",
            "$N can already detect good.",
            EyesTingleLine);
    }

    /// <summary><c>spell_detect_hidden</c>: the hidden-detection affect.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void DetectHidden(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        Detection(
            context,
            skill,
            level,
            caster,
            victim,
            AffectedBy.DetectHidden,
            "You are already as alert as you can be. ",
            "$N can already sense hidden lifeforms.",
            "Your awareness improves.");
    }

    /// <summary><c>spell_detect_invis</c>: the invisible-detection affect.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void DetectInvis(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        Detection(
            context,
            skill,
            level,
            caster,
            victim,
            AffectedBy.DetectInvis,
            "You can already see invisible.",
            "$N can already see invisible things.",
            EyesTingleLine);
    }

    /// <summary><c>spell_detect_magic</c>: the magic-detection affect.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void DetectMagic(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        Detection(
            context,
            skill,
            level,
            caster,
            victim,
            AffectedBy.DetectMagic,
            "You can already sense magical auras.",
            "$N can already detect magic.",
            EyesTingleLine);
    }

    /// <summary>
    /// <c>spell_detect_poison</c>: reads a food or drink object's poisonous flag back.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Unused.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Item being examined.</param>
    public static void DetectPoison(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = victim;

        if (target is null)
        {
            return;
        }

        if (target.ItemType is ItemTypes.DrinkContainer or ItemTypes.Food)
        {
            SendToCharacter.WriteLine(
                context.For(caster),
                PoisonedValue(target) ? "You smell poisonous fumes." : "It looks delicious.");

            return;
        }

        SendToCharacter.WriteLine(context.For(caster), "It doesn't look poisoned.");
    }

    /// <summary><c>spell_infravision</c>: heat vision for two hours a level.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Infravision(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        if (AlreadyHas(context, caster, victim, AffectedBy.Infrared, "You can already see in the dark.", "$N already has infravision."))
        {
            return;
        }

        Act.Write(context.For(caster), "$n's eyes glow red.", ActTarget.ToRoom);

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 2 * level,
            Location = ApplyLocations.None,
            BitVector = (ulong)AffectedBy.Infrared,
        });

        SendToCharacter.WriteLine(context.For(victim), "Your eyes glow red.");
    }

    /// <summary><c>spell_fly</c>: keeps a character off the ground.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Fly(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        if (AlreadyHas(
            context,
            caster,
            victim,
            AffectedBy.Flying,
            "You are already airborne.",
            "$N doesn't need your help to fly."))
        {
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level + 3,
            Location = ApplyLocations.None,
            BitVector = (ulong)AffectedBy.Flying,
        });

        SendToCharacter.WriteLine(context.For(victim), "Your feet rise off the ground.");
        Act.Write(context.For(victim), "$n's feet rise off the ground.", ActTarget.ToRoom);
    }

    /// <summary><c>spell_giant_strength</c>: one point of strength, plus one at eighteen, twenty five, and thirty two.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void GiantStrength(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        if (AffectEngine.IsAffected(victim, skill))
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(victim), "You are already as strong as you can get!");
            }
            else
            {
                Act.Write(context.For(caster), "$N can't get any stronger.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level,
            Location = ApplyLocations.Strength,
            Modifier = 1 + (level >= 18 ? 1 : 0) + (level >= 25 ? 1 : 0) + (level >= 32 ? 1 : 0),
        });

        SendToCharacter.WriteLine(context.For(victim), "Your muscles surge with heightened power!");
        Act.Write(context.For(victim), "$n's muscles surge with heightened power.", ActTarget.ToRoom);
    }

    /// <summary>
    /// <c>spell_haste</c>: a dexterity bonus and the fast flag, or a slow spell stripped first.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// A caster who is already fast, by affect or by the fast flag, is refused. A slow victim
    /// gets the slow spell dispelled instead, and the spell ends there rather than hasting them.
    /// </remarks>
    public static void Haste(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        bool refuse = AffectEngine.IsAffected(victim, skill)
            || (victim.AffectedBy & AffectedBy.Haste) != 0
            || (victim.Offense & OffenseFlags.Fast) != 0;

        if (refuse)
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(victim), "You can't move any faster!");
            }
            else
            {
                Act.Write(context.For(caster), "$N is already moving as fast as $E can.", ActTarget.ToChar, victim);
            }

            return;
        }

        if ((victim.AffectedBy & AffectedBy.Slow) != 0)
        {
            if (!Dispel.Check(victim, SpellSlots.Slow, level, context.Random))
            {
                if (!ReferenceEquals(victim, caster))
                {
                    SendToCharacter.WriteLine(context.For(caster), "Spell failed.");
                }

                SendToCharacter.WriteLine(context.For(victim), "You feel momentarily faster.");
                return;
            }

            Act.Write(context.For(victim), "$n is moving less slowly.", ActTarget.ToRoom);
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = ReferenceEquals(victim, caster) ? level / 2 : level / 4,
            Location = ApplyLocations.Dexterity,
            Modifier = 1 + (level >= 18 ? 1 : 0) + (level >= 25 ? 1 : 0) + (level >= 32 ? 1 : 0),
            BitVector = (ulong)AffectedBy.Haste,
        });

        SendToCharacter.WriteLine(context.For(victim), "You feel yourself moving more quickly.");
        Act.Write(context.For(victim), "$n is moving more quickly.", ActTarget.ToRoom);

        if (!ReferenceEquals(caster, victim))
        {
            SendToCharacter.WriteLine(context.For(caster), "Ok.");
        }
    }

    /// <summary><c>spell_refresh</c>: movement points back, one per cast level.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Refresh(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        victim.Vitals.Move = (short)Math.Min(victim.Vitals.Move + level, victim.Vitals.MaxMove);

        SendToCharacter.WriteLine(
            context.For(victim),
            victim.Vitals.Move == victim.Vitals.MaxMove ? "You feel fully refreshed!" : "You feel less tired.");

        if (!ReferenceEquals(caster, victim))
        {
            SendToCharacter.WriteLine(context.For(caster), "Ok.");
        }
    }

    /// <summary>
    /// <c>spell_invis</c>: invisibility on a character, or the item flag on an object.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Item being hidden, when the cast named one.</param>
    public static void Invisibility(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        if (target is not null)
        {
            if ((target.ExtraFlags & ExtraFlags.Invis) != 0)
            {
                Act.Write(context.For(caster), "$p is already invisible.", ActTarget.ToChar, item: target);
                return;
            }

            AffectEngine.AddToObject(target, new Affect
            {
                Where = AffectWhere.Object,
                Type = skill,
                Level = level,
                Duration = level + 12,
                Location = ApplyLocations.None,
                BitVector = (ulong)ExtraFlags.Invis,
            });

            Act.Write(context.For(caster), "$p fades out of sight.", ActTarget.ToChar, item: target);
            return;
        }

        if (victim is null)
        {
            return;
        }

        if ((victim.ShieldedBy & ShieldFlags.Invisible) != 0)
        {
            return;
        }

        Act.Write(context.For(victim), "$n fades out of existence.", ActTarget.ToRoom);

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Shields,
            Type = skill,
            Level = level,
            Duration = level + 12,
            Location = ApplyLocations.None,
            BitVector = (ulong)ShieldFlags.Invisible,
        });

        SendToCharacter.WriteLine(context.For(victim), "You fade out of existence.");
    }

    /// <summary>
    /// <c>spell_mass_invis</c>: invisibility for the caster and everyone grouped with them.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused.</param>
    public static void MassInvisibility(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = victim;
        _ = target;

        if (caster.InRoom is Room room)
        {
            for (Character? gch = room.People; gch is not null; gch = gch.NextInRoom)
            {
                if (!CombatMath.IsSameGroup(gch, caster) || (gch.ShieldedBy & ShieldFlags.Invisible) != 0)
                {
                    continue;
                }

                Act.Write(context.For(gch), "$n slowly fades out of existence.", ActTarget.ToRoom);
                SendToCharacter.WriteLine(context.For(gch), "You slowly fade out of existence.");

                AffectEngine.Add(gch, new Affect
                {
                    Where = AffectWhere.Shields,
                    Type = skill,
                    Level = level / 2,
                    Duration = 24,
                    Location = ApplyLocations.None,
                    BitVector = (ulong)ShieldFlags.Invisible,
                });
            }
        }

        SendToCharacter.WriteLine(context.For(caster), "Ok.");
    }

    /// <summary><c>spell_protection_evil</c>: a shield against evil attackers.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void ProtectionEvil(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        Protection(context, skill, level, caster, victim, ShieldFlags.ProtectEvil, "You feel holy and pure.", "evil");
    }

    /// <summary><c>spell_protection_good</c>: a shield against good attackers.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void ProtectionGood(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        Protection(
            context,
            skill,
            level,
            caster,
            victim,
            ShieldFlags.ProtectGood,
            "You feel aligned with darkness.",
            "good");
    }

    /// <summary><c>spell_blindness</c>: the blinding affect, if the save fails.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Blindness(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = caster;
        _ = target;

        if (victim is null
            || (victim.AffectedBy & AffectedBy.Blind) != 0
            || SpellSave.SavesSpell(level, victim, DamageClass.Other, context.Random))
        {
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 1 + level,
            Location = ApplyLocations.HitRoll,
            Modifier = -4,
            BitVector = (ulong)AffectedBy.Blind,
        });

        SendToCharacter.WriteLine(context.For(victim), "You are blinded!");
        Act.Write(context.For(victim), "$n appears to be blinded.", ActTarget.ToRoom);
    }

    /// <summary>
    /// <c>spell_poison</c>: poisons a character, or a food, drink, or weapon.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Item being poisoned, when the cast named one.</param>
    public static void Poison(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        if (target is not null)
        {
            PoisonObject(context, skill, level, caster, target);
            return;
        }

        if (victim is null)
        {
            return;
        }

        if (SpellSave.SavesSpell(level, victim, DamageClass.Poison, context.Random))
        {
            Act.Write(context.For(victim), "$n turns slightly green, but it passes.", ActTarget.ToRoom);
            SendToCharacter.WriteLine(context.For(victim), "You feel momentarily ill, but it passes.");
            return;
        }

        AffectEngine.Join(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level,
            Location = ApplyLocations.Strength,
            Modifier = -2,
            BitVector = (ulong)AffectedBy.Poison,
        });

        SendToCharacter.WriteLine(context.For(victim), "You feel very sick.");
        Act.Write(context.For(victim), "$n looks very ill.", ActTarget.ToRoom);
    }

    /// <summary><c>spell_plague</c>: the disease, with its strength drain and its room spread.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The undead are immune, as well as anyone who saves. The stored level is three quarters of
    /// the cast level, which is what the tick reads for its damage and for the level it passes on
    /// to the next victim.
    /// </remarks>
    public static void Plague(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        bool undead = victim.IsNpc && (victim.Act & ActFlags.Undead) != 0;

        if (undead || SpellSave.SavesSpell(level, victim, DamageClass.Disease, context.Random))
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(victim), "You feel momentarily ill, but it passes.");
            }
            else
            {
                Act.Write(context.For(caster), "$N seems to be unaffected.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Join(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level * 3 / 4,
            Duration = level,
            Location = ApplyLocations.Strength,
            Modifier = -5,
            BitVector = (ulong)AffectedBy.Plague,
        });

        SendToCharacter.WriteLine(context.For(victim), "You scream in agony as plague sores erupt from your skin.");
        Act.Write(context.For(victim), "$n screams in agony as plague sores erupt from $s skin.", ActTarget.ToRoom);
    }

    /// <summary>The five detection spells differ only in their bit and their words.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target, or null when nobody was resolved.</param>
    /// <param name="bit">Affected-by bit to set.</param>
    /// <param name="alreadySelf">Refusal when the target is the caster.</param>
    /// <param name="alreadyOther">Refusal addressed to the caster.</param>
    /// <param name="successLine">Line the target reads when the affect lands.</param>
    /// <remarks>
    /// Four of the five say the same sentence, which is why it is a shared constant; detect
    /// hidden is the one that words it differently (`magic.c:2120`).
    /// </remarks>
    private static void Detection(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        AffectedBy bit,
        string alreadySelf,
        string alreadyOther,
        string successLine)
    {
        if (victim is null || AlreadyHas(context, caster, victim, bit, alreadySelf, alreadyOther))
        {
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level,
            Location = ApplyLocations.None,
            BitVector = (ulong)bit,
        });

        SendToCharacter.WriteLine(context.For(victim), successLine);

        if (!ReferenceEquals(caster, victim))
        {
            SendToCharacter.WriteLine(context.For(caster), "Ok.");
        }
    }

    /// <summary>The protection pair differ only in their shield bit and their words.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target, or null.</param>
    /// <param name="bit">Shield bit to set.</param>
    /// <param name="selfLine">Line to the target.</param>
    /// <param name="alignment">Alignment the protection names, for the caster's line.</param>
    private static void Protection(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        ShieldFlags bit,
        string selfLine,
        string alignment)
    {
        if (victim is null)
        {
            return;
        }

        // The two protections exclude each other rather than stacking.
        ShieldFlags both = ShieldFlags.ProtectEvil | ShieldFlags.ProtectGood;

        if ((victim.ShieldedBy & both) != 0)
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(victim), "You are already protected.");
            }
            else
            {
                Act.Write(context.For(caster), "$N is already protected.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Shields,
            Type = skill,
            Level = level,
            Duration = 24,
            Location = ApplyLocations.SavingSpell,
            Modifier = -1,
            BitVector = (ulong)bit,
        });

        SendToCharacter.WriteLine(context.For(victim), selfLine);

        if (!ReferenceEquals(caster, victim))
        {
            Act.Write(
                context.For(caster),
                "$N is protected from " + alignment + ".",
                ActTarget.ToChar,
                victim);
        }
    }

    /// <summary>The cure spells differ only in the affect they dispel and their words.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="skill">Skill whose affect is dispelled.</param>
    /// <param name="notAffectedSelf">Refusal when the target is the caster.</param>
    /// <param name="notAffectedOther">Refusal addressed to the caster.</param>
    /// <param name="curedSelf">Line when the dispel succeeds.</param>
    /// <param name="curedRoom">Room line when the dispel succeeds.</param>
    private static void CureStatus(
        in SpellContext context,
        Character caster,
        Character victim,
        int level,
        int skill,
        string notAffectedSelf,
        string notAffectedOther,
        string curedSelf,
        string curedRoom)
    {
        if (!AffectEngine.IsAffected(victim, skill))
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(caster), notAffectedSelf);
            }
            else
            {
                Act.Write(context.For(caster), notAffectedOther, ActTarget.ToChar, victim);
            }

            return;
        }

        if (!Dispel.Check(victim, skill, level, context.Random))
        {
            SendToCharacter.WriteLine(context.For(caster), "Spell failed.");
            return;
        }

        SendToCharacter.WriteLine(context.For(victim), curedSelf);
        Act.Write(context.For(victim), curedRoom, ActTarget.ToRoom);
    }

    /// <summary>Refuses a spell whose bit the target already carries.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="bit">Bit to test.</param>
    /// <param name="alreadySelf">Refusal when the target is the caster.</param>
    /// <param name="alreadyOther">Refusal addressed to the caster.</param>
    /// <returns>Whether the spell should stop.</returns>
    private static bool AlreadyHas(
        in SpellContext context,
        Character caster,
        Character victim,
        AffectedBy bit,
        string alreadySelf,
        string alreadyOther)
    {
        if ((victim.AffectedBy & bit) == 0)
        {
            return false;
        }

        if (ReferenceEquals(victim, caster))
        {
            SendToCharacter.WriteLine(context.For(caster), alreadySelf);
        }
        else
        {
            Act.Write(context.For(caster), alreadyOther, ActTarget.ToChar, victim);
        }

        return true;
    }

    /// <summary>Whether a food or drink object carries the poisonous flag, the <c>value[3]</c> test.</summary>
    /// <param name="item">Object to test.</param>
    /// <returns>Whether the object is poisoned.</returns>
    private static bool PoisonedValue(GameObject item) => item.Value.Length > 3 && item.Value[3] != 0;

    /// <summary>The object half of <c>spell_poison</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="target">Item to poison.</param>
    private static void PoisonObject(in SpellContext context, int skill, int level, Character caster, GameObject target)
    {
        if (target.ItemType is ItemTypes.Food or ItemTypes.DrinkContainer)
        {
            bool protectedByBless = (target.ExtraFlags & (ExtraFlags.Bless | ExtraFlags.BurnProof)) != 0;

            if (protectedByBless)
            {
                Act.Write(context.For(caster), "Your spell fails to corrupt $p.", ActTarget.ToChar, item: target);
                return;
            }

            if (target.Value.Length > 3)
            {
                target.Value[3] = 1;
            }

            Act.Write(context.For(caster), "$p is infused with poisonous vapors.", ActTarget.ToChar, item: target);
            return;
        }

        if (target.ItemType == ItemTypes.Weapon)
        {
            WeaponFlags state = target.Value.Length > 4 ? (WeaponFlags)target.Value[4] : WeaponFlags.None;
            const WeaponFlags blocked = WeaponFlags.Flaming
                | WeaponFlags.Frost
                | WeaponFlags.Vampiric
                | WeaponFlags.Sharp
                | WeaponFlags.Vorpal
                | WeaponFlags.Shocking;

            if ((state & blocked) != 0
                || (target.ExtraFlags & (ExtraFlags.Bless | ExtraFlags.BurnProof)) != 0)
            {
                Act.Write(context.For(caster), "You can't seem to envenom $p.", ActTarget.ToChar, item: target);
                return;
            }

            if ((state & WeaponFlags.Poison) != 0)
            {
                Act.Write(context.For(caster), "$p is already envenomed.", ActTarget.ToChar, item: target);
                return;
            }

            AffectEngine.AddToObject(target, new Affect
            {
                Where = AffectWhere.Weapon,
                Type = skill,
                Level = level / 2,
                Duration = level / 4,
                Location = ApplyLocations.None,
                BitVector = (ulong)WeaponFlags.Poison,
            });

            Act.Write(context.For(caster), "$p is coated with deadly venom.", ActTarget.ToChar, item: target);
            return;
        }

        Act.Write(context.For(caster), "You can't poison $p.", ActTarget.ToChar, item: target);
    }
}
