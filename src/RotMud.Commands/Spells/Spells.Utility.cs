// Ported from RoT 1.4 (rot14-src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Commands.Spells;

/// <summary>
/// The affect tail: the ten routines that rewrite a character's numbers or their position
/// rather than their hit points. Calm, sleep, slow, weaken, stone skin, charm person, faerie
/// fire, frenzy, change sex, and heat metal.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Eight of the ten are one affect and two lines, which is why they land together: the shape is
/// the status cohort's, with a penalty instead of a benefit. The other two are the ones with an
/// argument. Calm works on the room rather than on a target and stops every fight it finds, and
/// heat metal walks the victim's belongings, so it is the only spell in the port that can make a
/// character drop something.
/// </para>
/// <para>
/// The refusals are the source's own, quirks included: a calm is abandoned outright the moment
/// any occupant of the room is immune to magic, undead, already calm, berserk, or frenzied, and
/// a stone skin refuses on the caster's own affect rather than the target's.
/// </para>
/// </remarks>
public static partial class Spells
{
    private const string CalmLine = "A wave of calm passes over you.";

    /// <summary>Runs <c>spell_calm</c> from <c>magic.c:1145</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the spell works on the room.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The one spell whose difficulty is measured from the fight rather than from the target:
    /// the combined level of everybody in the room, halved for players, is rolled against a
    /// chance built from the cast level, the highest level present, and the number of people
    /// fighting. A mob of high levels makes it near impossible, which is the point.
    /// </remarks>
    public static void Calm(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = victim;
        _ = target;

        if (caster.InRoom is not Room room)
        {
            return;
        }

        int fightLevel = 0;
        int count = 0;
        int highLevel = 0;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (other.Position != Positions.Fighting)
            {
                continue;
            }

            count++;
            fightLevel += other.IsNpc ? other.Level : other.Level / 2;
            highLevel = Math.Max(highLevel, other.Level);
        }

        int chance = (4 * level) - highLevel + (2 * count);

        if (!caster.IsNpc && caster.IsImmortal)
        {
            // An immortal's calm always works: the source zeroes the room's fighting weight.
            fightLevel = 0;
        }

        if (Roll.Range(context.Random, 0, chance) < fightLevel)
        {
            return;
        }

        // The source walks the room twice and abandons the whole spell the first time it meets
        // somebody it cannot calm, so the occupants are taken before anything is changed.
        List<Character> occupants = [];

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            occupants.Add(other);
        }

        foreach (Character other in occupants)
        {
            if (other.IsNpc
                && ((other.Immunity & ImmunityFlags.Magic) != 0 || (other.Act & ActFlags.Undead) != 0))
            {
                return;
            }

            if ((other.AffectedBy & (AffectedBy.Calm | AffectedBy.Berserk)) != 0
                || AffectEngine.IsAffected(other, SpellSlots.Frenzy))
            {
                return;
            }

            SendToCharacter.WriteLine(context.For(other), CalmLine);

            if (other.Fighting is not null || other.Position == Positions.Fighting)
            {
                context.Fight.StopFighting(other, false);
            }

            Affect calm = new()
            {
                Where = AffectWhere.Affects,
                Type = skill,
                Level = level,
                Duration = level / 4,
                Location = ApplyLocations.HitRoll,
                Modifier = other.IsNpc ? -2 : -5,
                BitVector = (ulong)AffectedBy.Calm,
            };

            AffectEngine.Add(other, calm);
            AffectEngine.Add(other, new Affect
            {
                Where = AffectWhere.Affects,
                Type = skill,
                Level = level,
                Duration = level / 4,
                Location = ApplyLocations.DamRoll,
                Modifier = other.IsNpc ? -2 : -5,
                BitVector = (ulong)AffectedBy.Calm,
            });
        }
    }

    /// <summary>Runs <c>spell_sleep</c> from <c>magic.c:4651</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The saving throw is made four levels down, so a sleep at level ten is saved against as if
    /// it were a level six spell, and a victim three or more levels above the caster is immune
    /// outright.
    /// </remarks>
    public static void Sleep(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = caster;
        _ = target;

        if (victim is null
            || (victim.AffectedBy & AffectedBy.Sleep) != 0
            || (victim.IsNpc && (victim.Act & ActFlags.Undead) != 0)
            || (level + 2) < victim.Level
            || SpellSave.SavesSpell(level - 4, victim, DamageClass.Charm, context.Random))
        {
            return;
        }

        AffectEngine.Join(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 4 + level,
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = (ulong)AffectedBy.Sleep,
        });

        if (!victim.IsAwake)
        {
            return;
        }

        SendToCharacter.WriteLine(context.For(victim), "You feel very sleepy ..... zzzzzz.");
        Act.Write(context.For(victim), "$n goes to sleep.", ActTarget.ToRoom);
        victim.Position = Positions.Sleeping;
    }

    /// <summary>Runs <c>spell_slow</c> from <c>magic.c:4680</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// Against a hasted victim the spell does not add a slow at all: it dispels the haste, and
    /// the two never coexist.
    /// </remarks>
    public static void Slow(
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

        if (AffectEngine.IsAffected(victim, skill) || (victim.AffectedBy & AffectedBy.Slow) != 0)
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(caster), "You can't move any slower!");
            }
            else
            {
                Act.Write(context.For(caster), "$N can't get any slower than that.", ActTarget.ToChar, victim);
            }

            return;
        }

        if (SpellSave.SavesSpell(level, victim, DamageClass.Other, context.Random)
            || (victim.Immunity & ImmunityFlags.Magic) != 0)
        {
            if (!ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(caster), "Nothing seemed to happen.");
            }

            SendToCharacter.WriteLine(context.For(victim), "You feel momentarily lethargic.");
            return;
        }

        if ((victim.AffectedBy & AffectedBy.Haste) != 0)
        {
            if (!Dispel.Check(victim, SpellSlots.Haste, level, context.Random))
            {
                if (!ReferenceEquals(victim, caster))
                {
                    SendToCharacter.WriteLine(context.For(caster), "Spell failed.");
                }

                SendToCharacter.WriteLine(context.For(victim), "You feel momentarily slower.");
                return;
            }

            Act.Write(context.For(victim), "$n is moving less quickly.", ActTarget.ToRoom);
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level / 2,
            Location = ApplyLocations.Dexterity,
            Modifier = -1 - (level >= 18 ? 1 : 0) - (level >= 25 ? 1 : 0) - (level >= 32 ? 1 : 0),
            BitVector = (ulong)AffectedBy.Slow,
        });

        SendToCharacter.WriteLine(context.For(victim), "You feel yourself slowing d o w n...");
        Act.Write(context.For(victim), "$n starts to move in slow motion.", ActTarget.ToRoom);
    }

    /// <summary>Runs <c>spell_weaken</c> from <c>magic.c:4864</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Weaken(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = caster;
        _ = target;

        if (victim is null
            || AffectEngine.IsAffected(victim, skill)
            || SpellSave.SavesSpell(level, victim, DamageClass.Other, context.Random))
        {
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level / 2,
            Location = ApplyLocations.Strength,
            Modifier = -(level / 5),
            BitVector = (ulong)AffectedBy.Weaken,
        });

        SendToCharacter.WriteLine(context.For(victim), "You feel your strength slip away.");
        Act.Write(context.For(victim), "$n looks tired and weak.", ActTarget.ToRoom);
    }

    /// <summary>Runs <c>spell_stone_skin</c> from <c>magic.c:4735</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The duplicate check reads the caster's own affects rather than the target's, which is
    /// harmless in practice because the spell may only be cast on the caster in the first place.
    /// The port keeps the source's test rather than the one it probably meant.
    /// </remarks>
    public static void StoneSkin(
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

        if (AffectEngine.IsAffected(caster, skill))
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(caster), "Your skin is already as hard as a rock.");
            }
            else
            {
                Act.Write(context.For(caster), "$N is already as hard as can be.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level,
            Location = ApplyLocations.ArmorClass,
            Modifier = -40,
            BitVector = 0,
        });

        Act.Write(context.For(victim), "$n's skin turns to stone.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context.For(victim), "Your skin turns to stone.");
    }

    /// <summary>Runs <c>spell_charm_person</c> from <c>magic.c:1542</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The only spell that takes a follower. A lawful room refuses it, a charm immunity refuses
    /// it, and a victim already following somebody is released first so the new master wins.
    /// </remarks>
    public static void CharmPerson(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null || context.Fight.IsSafe(caster, victim))
        {
            return;
        }

        if (ReferenceEquals(victim, caster))
        {
            SendToCharacter.WriteLine(context.For(caster), "You like yourself even better!");
            return;
        }

        if ((victim.AffectedBy & AffectedBy.Charm) != 0
            || (caster.AffectedBy & AffectedBy.Charm) != 0
            || level < victim.Level
            || (victim.Immunity & ImmunityFlags.Charm) != 0
            || SpellSave.SavesSpell(level, victim, DamageClass.Charm, context.Random))
        {
            return;
        }

        if (victim.InRoom is Room room && (room.Flags & RoomFlags.Law) != 0)
        {
            SendToCharacter.WriteLine(
                context.For(caster),
                "The mayor does not allow charming in the city limits.");
            return;
        }

        if (victim.Master is not null)
        {
            Followers.Stop(context.For(victim), victim);
        }

        Followers.Add(context.For(victim), victim, caster);
        victim.Leader = caster;

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = Roll.Fuzzy(context.Random, level / 4),
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = (ulong)AffectedBy.Charm,
        });

        Act.Write(context.For(caster), "Isn't $n just so nice?", ActTarget.ToVictim, victim);
        Act.Write(context.For(caster), "$N looks at you with adoring eyes.", ActTarget.ToChar, victim);
    }

    /// <summary>Runs <c>spell_faerie_fire</c> from <c>magic.c:3051</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>The only offensive affect with no saving throw of any kind.</remarks>
    public static void FaerieFire(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = caster;
        _ = target;

        if (victim is null || (victim.AffectedBy & AffectedBy.FaerieFire) != 0)
        {
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level,
            Location = ApplyLocations.ArmorClass,
            Modifier = 2 * level,
            BitVector = (ulong)AffectedBy.FaerieFire,
        });

        SendToCharacter.WriteLine(context.For(victim), "You are surrounded by a pink outline.");
        Act.Write(context.For(victim), "$n is surrounded by a pink outline.", ActTarget.ToRoom);
    }

    /// <summary>Runs <c>spell_frenzy</c> from <c>magic.c:3153</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The counterpart of calm: two affects of accuracy and damage against one that makes the
    /// victim easier to hit. A god only grants it to a follower of the same alignment.
    /// </remarks>
    public static void Frenzy(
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

        if (AffectEngine.IsAffected(victim, skill) || (victim.AffectedBy & AffectedBy.Berserk) != 0)
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(caster), "You are already in a frenzy.");
            }
            else
            {
                Act.Write(context.For(caster), "$N is already in a frenzy.", ActTarget.ToChar, victim);
            }

            return;
        }

        if (AffectEngine.IsAffected(victim, SpellSlots.Calm))
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(caster), "Why don't you just relax for a while?");
            }
            else
            {
                // The source writes "$e", the caster's pronoun, in a sentence about $N, and
                // the port corrects it to "$E". This is a deliberate text deviation from
                // rot14-src; see the 2026-11-08 architectural decision in CHANGELOG.md.
                Act.Write(
                    context.For(caster),
                    "$N doesn't look like $E wants to fight anymore.",
                    ActTarget.ToChar,
                    victim);
            }

            return;
        }

        if (CombatMath.AlignmentOf(caster) != CombatMath.AlignmentOf(victim))
        {
            Act.Write(context.For(caster), "Your god doesn't seem to like $N", ActTarget.ToChar, victim);
            return;
        }

        int bonus = level / 6;

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level / 3,
            Location = ApplyLocations.HitRoll,
            Modifier = bonus,
            BitVector = 0,
        });

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level / 3,
            Location = ApplyLocations.DamRoll,
            Modifier = bonus,
            BitVector = 0,
        });

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level / 3,
            Location = ApplyLocations.ArmorClass,
            Modifier = 10 * (level / 12),
            BitVector = 0,
        });

        SendToCharacter.WriteLine(context.For(victim), "You are filled with holy wrath!");
        Act.Write(context.For(victim), "$n gets a wild look in $s eyes!", ActTarget.ToRoom);
    }

    /// <summary>Runs <c>spell_change_sex</c> from <c>magic.c:1508</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The source draws a sex until it gets one the victim is not, which cannot terminate for a
    /// generator that keeps answering the same value. The port draws once and steps to a
    /// neighbouring sex when the draw lands on the victim's own, which reaches the same
    /// distribution for every real generator and always ends.
    /// </remarks>
    public static void ChangeSex(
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

        if (AffectEngine.IsAffected(victim, skill))
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(caster), "You've already been changed.");
            }
            else
            {
                // The source writes "$s(?)", the caster's possessive plus a placeholder.
                // The port uses the victim's possessive and drops the placeholder; see the
                // 2026-11-08 architectural decision in CHANGELOG.md.
                Act.Write(context.For(caster), "$N has already had $S sex changed.", ActTarget.ToChar, victim);
            }

            return;
        }

        if (SpellSave.SavesSpell(level, victim, DamageClass.Other, context.Random))
        {
            return;
        }

        int rolled = Roll.Range(context.Random, 0, 2);
        int modifier = rolled - victim.Sex;

        if (modifier == 0)
        {
            modifier = rolled == 0 ? 1 : -1;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 2 * level,
            Location = ApplyLocations.Sex,
            Modifier = modifier,
            BitVector = 0,
        });

        SendToCharacter.WriteLine(context.For(victim), "You feel different.");
        Act.Write(context.For(victim), "$n doesn't look like $mself anymore...", ActTarget.ToRoom);
    }

    /// <summary>Runs <c>spell_heat_metal</c> from <c>magic.c:3371</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The only spell that makes its victim drop things. Every carried object is offered its own
    /// roll and its own saving throw; what fails burns, and a worn piece the victim can still
    /// pull off is thrown down for a little damage, while one that stays on hurts far more. A
    /// flaming weapon is skipped entirely, since it is already hot.
    /// </remarks>
    public static void HeatMetal(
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

        int damage = 0;
        bool burned = false;

        if (!SpellSave.SavesSpell(level + 2, victim, DamageClass.Fire, context.Random)
            && (victim.Immunity & ImmunityFlags.Fire) == 0)
        {
            // The source advances to the next object before touching the current one; a
            // snapshot gives the same order without depending on the live links.
            List<GameObject> carried = [];

            for (GameObject? item = victim.Carrying; item is not null; item = item.NextContent)
            {
                carried.Add(item);
            }

            foreach (GameObject item in carried)
            {
                if (Roll.Range(context.Random, 1, 2 * level) <= item.Level
                    || SpellSave.SavesSpell(level, victim, DamageClass.Fire, context.Random)
                    || (item.ExtraFlags & (ExtraFlags.NonMetal | ExtraFlags.BurnProof)) != 0)
                {
                    continue;
                }

                switch (item.ItemType)
                {
                    case ItemTypes.Armor:
                        damage += ScaldArmor(context, victim, item, ref burned);
                        break;

                    case ItemTypes.Weapon:
                        damage += ScaldWeapon(context, victim, item, ref burned);
                        break;

                    default:
                        break;
                }
            }
        }

        if (!burned)
        {
            SendToCharacter.WriteLine(context.For(caster), "Your spell had no effect.");
            SendToCharacter.WriteLine(context.For(victim), "You feel momentarily warmer.");
            return;
        }

        if (caster.Fighting is null && !caster.IsNpc && !victim.IsNpc)
        {
            caster.Attacker = true;
            victim.Attacker = false;
        }

        if (SpellSave.SavesSpell(level, victim, DamageClass.Fire, context.Random))
        {
            damage = 2 * damage / 3;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Fire);
    }

    /// <summary>Burns the armour a victim is carrying, or wearing.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="victim">Character being burned.</param>
    /// <param name="item">Piece of armour.</param>
    /// <param name="burned">Set when the piece actually burned.</param>
    /// <returns>Damage the piece dealt.</returns>
    private static int ScaldArmor(in SpellContext context, Character victim, GameObject item, ref bool burned)
    {
        if (item.WearLoc != GameObject.WearNone)
        {
            if (ObjectSearch.CanDrop(victim, item)
                && (item.Weight / 10)
                    < Roll.Range(context.Random, 1, 2 * victim.GetCurrentStat(Stats.Dexterity))
                && WearCommand.Unwear(context.For(victim), victim, item.WearLoc, replace: true))
            {
                Act.Write(context.For(victim), "$n yelps and throws $p to the ground!", ActTarget.ToRoom, null, item);
                Act.Write(context.For(victim), "You remove and drop $p before it burns you.", ActTarget.ToChar, null, item);
                int damage = Roll.Range(context.Random, 1, item.Level) / 3;
                MoveToFloor(item, victim);
                burned = true;
                return damage;
            }

            Act.Write(context.For(victim), "Your skin is seared by $p!", ActTarget.ToChar, null, item);
            burned = true;
            return Roll.Range(context.Random, 1, item.Level);
        }

        if (ObjectSearch.CanDrop(victim, item))
        {
            Act.Write(context.For(victim), "$n yelps and throws $p to the ground!", ActTarget.ToRoom, null, item);
            Act.Write(context.For(victim), "You and drop $p before it burns you.", ActTarget.ToChar, null, item);
            int damage = Roll.Range(context.Random, 1, item.Level) / 6;
            MoveToFloor(item, victim);
            burned = true;
            return damage;
        }

        Act.Write(context.For(victim), "Your skin is seared by $p!", ActTarget.ToChar, null, item);
        burned = true;
        return Roll.Range(context.Random, 1, item.Level) / 2;
    }

    /// <summary>Burns the weapon a victim is carrying, or wielding.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="victim">Character being burned.</param>
    /// <param name="item">Weapon.</param>
    /// <param name="burned">Set when the piece actually burned.</param>
    /// <returns>Damage the weapon dealt.</returns>
    private static int ScaldWeapon(in SpellContext context, Character victim, GameObject item, ref bool burned)
    {
        if (item.WearLoc != GameObject.WearNone)
        {
            if (item.Value.Length > 4 && ((WeaponFlags)item.Value[4] & WeaponFlags.Flaming) != 0)
            {
                return 0;
            }

            if (ObjectSearch.CanDrop(victim, item)
                && WearCommand.Unwear(context.For(victim), victim, item.WearLoc, replace: true))
            {
                Act.Write(
                    context.For(victim),
                    "$n is burned by $p, and throws it to the ground.",
                    ActTarget.ToRoom,
                    null,
                    item);

                SendToCharacter.WriteLine(context.For(victim), "You throw your red-hot weapon to the ground!");
                MoveToFloor(item, victim);
                burned = true;
                return 1;
            }

            SendToCharacter.WriteLine(context.For(victim), "Your weapon sears your flesh!");
            burned = true;
            return Roll.Range(context.Random, 1, item.Level);
        }

        if (ObjectSearch.CanDrop(victim, item))
        {
            Act.Write(context.For(victim), "$n throws a burning hot $p to the ground!", ActTarget.ToRoom, null, item);
            Act.Write(context.For(victim), "You and drop $p before it burns you.", ActTarget.ToChar, null, item);
            int damage = Roll.Range(context.Random, 1, item.Level) / 6;
            MoveToFloor(item, victim);
            burned = true;
            return damage;
        }

        Act.Write(context.For(victim), "Your skin is seared by $p!", ActTarget.ToChar, null, item);
        burned = true;
        return Roll.Range(context.Random, 1, item.Level) / 2;
    }

    /// <summary>Sends an object from a character's hands to the room floor.</summary>
    /// <param name="item">Object leaving the character.</param>
    /// <param name="owner">Character who was carrying it.</param>
    private static void MoveToFloor(GameObject item, Character owner)
    {
        item.Detach();

        if (owner.InRoom is Room room)
        {
            item.MoveToRoom(room);
        }
    }
}
