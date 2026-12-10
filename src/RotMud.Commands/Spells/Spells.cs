// Ported from RoT 1.4 (rot14-src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Commands.Spells;

/// <summary>One spell routine, the shape of <c>spell_fun</c>.</summary>
/// <param name="context">Ambient state.</param>
/// <param name="skill">Skill slot being cast.</param>
/// <param name="level">Effective cast level.</param>
/// <param name="caster">Character casting.</param>
/// <param name="victim">Character target, when the spell has one.</param>
/// <param name="target">Object target, when the spell has one.</param>
public delegate void SpellRoutine(
    in SpellContext context,
    int skill,
    int level,
    Character caster,
    Character? victim,
    GameObject? target);

/// <summary>
/// The spell routines that have been ported, the table of <c>spell_fun</c> pointers.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The families are split across the partial files: the buffs and the status cohort in
/// <c>Spells.Status.cs</c>, the object spells and the two enchantments in
/// <c>Spells.Objects.cs</c>, the damage spells and the dispels in <c>Spells.Offensive.cs</c>,
/// the breath weapons in <c>Spells.Breath.cs</c>, the pet and binding spells in
/// <c>Spells.Uncategorized.cs</c>, and the affect tail in <c>Spells.Utility.cs</c>.
/// </para>
/// <para>
/// Every row of the source's table that names a real routine reaches one. A null answer means
/// the row is one <c>const.c</c> points at <c>spell_null</c>, which is a skill rather than a
/// spell, and <c>cast</c> prints that placeholder's own line for it rather than a port gap.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary>
    /// The routine for a skill slot, or null for a row the source points at <c>spell_null</c>.
    /// </summary>
    /// <param name="skill">Skill slot.</param>
    /// <returns>The routine, or <see langword="null"/>.</returns>
    public static SpellRoutine? Find(int skill) => skill switch
    {
        _ when skill == SpellSlots.Armor => Armor,
        _ when skill == SpellSlots.Shield => Shield,
        _ when skill == SpellSlots.Bless => Bless,
        _ when skill == SpellSlots.Curse => Curse,
        _ when skill == SpellSlots.Fireproof => Fireproof,
        _ when skill == SpellSlots.RemoveCurse => RemoveCurse,
        _ when skill == SpellSlots.EnchantArmor => EnchantArmor,
        _ when skill == SpellSlots.EnchantWeapon => EnchantWeapon,
        _ when skill == SpellSlots.Sanctuary => Sanctuary,
        _ when skill == SpellSlots.CureLight => CureLight,
        _ when skill == SpellSlots.CureSerious => CureSerious,
        _ when skill == SpellSlots.CureCritical => CureCritical,
        _ when skill == SpellSlots.CureBlindness => CureBlindness,
        _ when skill == SpellSlots.CureDisease => CureDisease,
        _ when skill == SpellSlots.CurePoison => CurePoison,
        _ when skill == SpellSlots.DetectEvil => DetectEvil,
        _ when skill == SpellSlots.DetectGood => DetectGood,
        _ when skill == SpellSlots.DetectHidden => DetectHidden,
        _ when skill == SpellSlots.DetectInvis => DetectInvis,
        _ when skill == SpellSlots.DetectMagic => DetectMagic,
        _ when skill == SpellSlots.DetectPoison => DetectPoison,
        _ when skill == SpellSlots.Infravision => Infravision,
        _ when skill == SpellSlots.Fly => Fly,
        _ when skill == SpellSlots.GiantStrength => GiantStrength,
        _ when skill == SpellSlots.Haste => Haste,
        _ when skill == SpellSlots.Refresh => Refresh,
        _ when skill == SpellSlots.Invisibility => Invisibility,
        _ when skill == SpellSlots.MassInvisibility => MassInvisibility,
        _ when skill == SpellSlots.ProtectionEvil => ProtectionEvil,
        _ when skill == SpellSlots.ProtectionGood => ProtectionGood,
        _ when skill == SpellSlots.Blindness => Blindness,
        _ when skill == SpellSlots.Poison => Poison,
        _ when skill == SpellSlots.Plague => Plague,
        _ when skill == SpellSlots.Heal => Heal,
        _ when skill == SpellSlots.MagicMissile => MagicMissile,
        _ when skill == SpellSlots.ShockingGrasp => ShockingGrasp,
        _ when skill == SpellSlots.ChillTouch => ChillTouch,
        _ when skill == SpellSlots.BurningHands => BurningHands,
        _ when skill == SpellSlots.Fireball => Fireball,
        _ when skill == SpellSlots.AcidBlast => AcidBlast,
        _ when skill == SpellSlots.LightningBolt => LightningBolt,
        _ when skill == SpellSlots.ColourSpray => ColourSpray,
        _ when skill == SpellSlots.Flamestrike => Flamestrike,
        _ when skill == SpellSlots.CauseLight => CauseLight,
        _ when skill == SpellSlots.CauseSerious => CauseSerious,
        _ when skill == SpellSlots.CauseCritical => CauseCritical,
        _ when skill == SpellSlots.Harm => Harm,
        _ when skill == SpellSlots.DispelEvil => DispelEvil,
        _ when skill == SpellSlots.DispelGood => DispelGood,
        _ when skill == SpellSlots.Earthquake => Earthquake,
        _ when skill == SpellSlots.ChainLightning => ChainLightning,
        _ when skill == SpellSlots.DispelMagic => DispelMagic,
        _ when skill == SpellSlots.Cancellation => Cancellation,
        _ when skill == SpellSlots.Calm => Calm,
        _ when skill == SpellSlots.Sleep => Sleep,
        _ when skill == SpellSlots.Slow => Slow,
        _ when skill == SpellSlots.Weaken => Weaken,
        _ when skill == SpellSlots.StoneSkin => StoneSkin,
        _ when skill == SpellSlots.CharmPerson => CharmPerson,
        _ when skill == SpellSlots.FaerieFire => FaerieFire,
        _ when skill == SpellSlots.Frenzy => Frenzy,
        _ when skill == SpellSlots.ChangeSex => ChangeSex,
        _ when skill == SpellSlots.HeatMetal => HeatMetal,
        _ when skill == SpellSlots.FireShield => FireShield,
        _ when skill == SpellSlots.IceShield => IceShield,
        _ when skill == SpellSlots.ShockShield => ShockShield,
        _ when skill == SpellSlots.PassDoor => PassDoor,
        _ when skill == SpellSlots.WordOfRecall => WordOfRecall,
        _ when skill == SpellSlots.Teleport => Teleport,
        _ when skill == SpellSlots.Summon => Summon,
        _ when skill == SpellSlots.Portal => Portal,
        _ when skill == SpellSlots.Nexus => Nexus,
        _ when skill == SpellSlots.LocateObject => LocateObject,
        _ when skill == SpellSlots.ContinualLight => ContinualLight,
        _ when skill == SpellSlots.ControlWeather => ControlWeather,
        _ when skill == SpellSlots.CreateFood => CreateFood,
        _ when skill == SpellSlots.CreateRose => CreateRose,
        _ when skill == SpellSlots.CreateSpring => CreateSpring,
        _ when skill == SpellSlots.CreateWater => CreateWater,
        _ when skill == SpellSlots.KnowAlignment => KnowAlignment,
        _ when skill == SpellSlots.MassHealing => MassHealing,
        _ when skill == SpellSlots.RestoreMana => RestoreMana,
        _ when skill == SpellSlots.Ventriloquate => Ventriloquate,
        _ when skill == SpellSlots.QuestPill => QuestPill,
        _ when skill == SpellSlots.FarSight => Farsight,
        _ when skill == SpellSlots.ProtectionVoodoo => ProtectionVoodoo,
        _ when skill == SpellSlots.Voodoo => Voodoo,
        _ when skill == SpellSlots.RayOfTruth => RayOfTruth,
        _ when skill == SpellSlots.HolyWord => HolyWord,
        _ when skill == SpellSlots.Demonfire => Demonfire,
        _ when skill == SpellSlots.EnergyDrain => EnergyDrain,
        _ when skill == SpellSlots.Recharge => Recharge,
        _ when skill == SpellSlots.Identify => Identify,
        _ when skill == SpellSlots.CallLightning => CallLightning,
        _ when skill == SpellSlots.FaerieFog => FaerieFog,
        _ when skill == SpellSlots.Gate => Gate,
        _ when skill == SpellSlots.AcidBreath => AcidBreath,
        _ when skill == SpellSlots.FireBreath => FireBreath,
        _ when skill == SpellSlots.FrostBreath => FrostBreath,
        _ when skill == SpellSlots.GasBreath => GasBreath,
        _ when skill == SpellSlots.LightningBreath => LightningBreath,
        _ when skill == SpellSlots.GeneralPurpose => GeneralPurpose,
        _ when skill == SpellSlots.HighExplosive => HighExplosive,
        _ when skill == SpellSlots.Animate => Animate,
        _ when skill == SpellSlots.Conjure => Conjure,
        _ when skill == SpellSlots.FloatingDisc => FloatingDisc,
        _ when skill == SpellSlots.Resurrect => Resurrect,
        _ when skill == SpellSlots.Empower => Empower,
        _ when skill == SpellSlots.Transport => Transport,
        _ => null,
    };

    /// <summary>
    /// <c>spell_armor</c>: twenty better armour class for a day.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Armor(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = caster;
        _ = target;

        if (victim is null)
        {
            return;
        }

        CommandContext messages = context.For(victim);

        if (AffectEngine.IsAffected(victim, skill))
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(messages, "You are already armored.");
            }
            else
            {
                Act.Write(context.For(caster), "$N is already armored.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 24,
            Location = ApplyLocations.ArmorClass,
            Modifier = -20,
        });

        SendToCharacter.WriteLine(messages, "You feel someone protecting you.");

        if (!ReferenceEquals(caster, victim))
        {
            Act.Write(context.For(caster), "$N is protected by your magic.", ActTarget.ToChar, victim);
        }
    }

    /// <summary>
    /// <c>spell_shield</c>: the same armour bonus, with a longer life and a different line.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Shield(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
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
                SendToCharacter.WriteLine(context.For(victim), "You are already shielded from harm.");
            }
            else
            {
                Act.Write(context.For(caster), "$N is already protected by a shield.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 8 + level,
            Location = ApplyLocations.ArmorClass,
            Modifier = -20,
        });

        Act.Write(context.For(victim), "$n is surrounded by a force shield.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context.For(victim), "You are surrounded by a force shield.");
    }

    /// <summary>
    /// <c>spell_bless</c>, the character branch: hit roll up, saving throw down.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Object being blessed, when the cast named one.</param>
    public static void Bless(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        if (target is not null)
        {
            BlessObject(context, skill, level, caster, target);
            return;
        }

        if (victim is null)
        {
            return;
        }

        if (victim.Position == Positions.Fighting || AffectEngine.IsAffected(victim, skill))
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(victim), "You are already blessed.");
            }
            else
            {
                Act.Write(context.For(caster), "$N already has divine favor.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 6 + level,
            Location = ApplyLocations.HitRoll,
            Modifier = level / 8,
        });

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 6 + level,
            Location = ApplyLocations.SavingSpell,
            Modifier = 0 - (level / 8),
        });

        SendToCharacter.WriteLine(context.For(victim), "You feel righteous.");

        if (!ReferenceEquals(caster, victim))
        {
            Act.Write(context.For(caster), "You grant $N the favor of your god.", ActTarget.ToChar, victim);
        }
    }

    /// <summary>
    /// <c>spell_sanctuary</c>: half damage from everything while it lasts.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Sanctuary(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        if ((victim.ShieldedBy & ShieldFlags.Sanctuary) != 0)
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(victim), "You are already in sanctuary.");
            }
            else
            {
                Act.Write(context.For(caster), "$N is already in sanctuary.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Shields,
            Type = skill,
            Level = level,
            Duration = level / 6,
            BitVector = (ulong)ShieldFlags.Sanctuary,
        });

        Act.Write(context.For(victim), "$n is surrounded by a white aura.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context.For(victim), "You are surrounded by a white aura.");
    }

    /// <summary>
    /// <c>spell_cure_light</c>: a small heal.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void CureLight(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        Heal(context, victim, caster, new DiceRoll(1, 8).Roll(context.Random) + (level / 3), "You feel better!");
    }

    /// <summary>
    /// <c>spell_cure_serious</c>: a bigger heal.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void CureSerious(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        Heal(context, victim, caster, new DiceRoll(2, 8).Roll(context.Random) + (level / 2), "You feel better!");
    }

    /// <summary>
    /// <c>spell_heal</c>: a hundred hit points, no roll.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Heal(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = target;

        if (victim is null)
        {
            return;
        }

        Heal(context, victim, caster, 100, "A warm feeling fills your body.");
    }

    /// <summary>
    /// <c>spell_magic_missile</c>: energy damage that scales with the caster's level.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void MagicMissile(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        int damage = RolledDamage(
            context,
            MagicMissileDamage,
            level,
            victim,
            DamageClass.Energy);

        DealDamage(context, caster, victim, damage, skill, DamageClass.Energy);
    }

    /// <summary>
    /// <c>spell_shocking_grasp</c>: lightning damage, nothing at all below level twelve.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void ShockingGrasp(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        int damage = RolledDamage(
            context,
            ShockingGraspDamage,
            level,
            victim,
            DamageClass.Lightning);

        DealDamage(context, caster, victim, damage, skill, DamageClass.Lightning);
    }

    /// <summary>
    /// <c>spell_chill_touch</c>: cold damage, and a strength drain when the victim fails to save.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void ChillTouch(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        int capped = Math.Clamp(level, 0, ChillTouchDamage.Length - 1);
        int damage = Roll.Range(context.Random, ChillTouchDamage[capped] / 2, ChillTouchDamage[capped] * 2);

        if (!SpellSave.SavesSpell(capped, victim, DamageClass.Cold, context.Random))
        {
            Act.Write(context.For(victim), "$n turns blue and shivers.", ActTarget.ToRoom);

            AffectEngine.Join(victim, new Affect
            {
                Where = AffectWhere.Affects,
                Type = skill,
                Level = capped,
                Duration = 6,
                Location = ApplyLocations.Strength,
                Modifier = -1,
            });
        }
        else
        {
            damage /= 2;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Cold);
    }

    /// <summary>
    /// <c>spell_burning_hands</c>: fire damage in a cone.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void BurningHands(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        int damage = RolledDamage(
            context,
            BurningHandsDamage,
            level,
            victim,
            DamageClass.Fire);

        DealDamage(context, caster, victim, damage, skill, DamageClass.Fire);
    }

    /// <summary>
    /// <c>spell_fireball</c>: fire damage plus a small splash on everyone else in the room.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Fireball(in SpellContext context, int skill, int level, Character caster, Character? victim, GameObject? target)
    {
        _ = target;

        int damage = RolledDamage(
            context,
            FireballDamage,
            level,
            victim,
            DamageClass.Fire);

        DealDamage(context, caster, victim, damage, skill, DamageClass.Fire);
    }

    /// <summary>The damage ladder for magic missile, from <c>spell_magic_missile</c>.</summary>
    private static readonly int[] MagicMissileDamage =
    [
        0, 3, 3, 3, 3, 4, 4, 4, 4, 5,
        5, 6, 6, 6, 6, 6, 6, 6, 6, 6,
        6, 7, 7, 7, 7, 7, 7, 7, 7, 7,
        7, 8, 8, 8, 8, 8, 8, 8, 8, 8,
        8, 9, 9, 9, 9, 9, 9, 9, 9, 9,
        9, 10, 10, 10, 10, 10, 10, 10, 10, 10,
        10, 11, 11, 11, 11, 11, 11, 11, 11, 11,
        11, 12, 12, 12, 12, 12, 12, 12, 12, 12,
        12, 13, 13, 13, 13, 13, 13, 13, 13, 13,
        13, 14, 14, 14, 14, 14, 14, 14, 14, 14,
        14,
    ];

    /// <summary>The damage ladder for shocking grasp, from <c>spell_shocking_grasp</c>.</summary>
    private static readonly int[] ShockingGraspDamage =
    [
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 20, 22, 25, 27, 29, 31, 33,
        34, 36, 37, 38, 39, 39, 39, 39, 39, 40,
        40, 40, 40, 41, 41, 41, 41, 42, 42, 42,
        42, 43, 43, 43, 43, 44, 44, 44, 44, 45,
        45, 45, 45, 46, 46, 46, 46, 47, 47, 47,
        47, 48, 48, 48, 48, 49, 49, 49, 49, 50,
        50, 50, 50, 51, 51, 51, 51, 52, 52, 52,
        52, 53, 53, 53, 53, 54, 54, 54, 54, 55,
        55, 55, 55, 56, 56, 56, 56, 57, 57, 57,
        57,
    ];

    /// <summary>The damage ladder for chill touch, from <c>spell_chill_touch</c>.</summary>
    private static readonly int[] ChillTouchDamage =
    [
        0, 0, 0, 0, 0, 6, 6, 7, 7, 8,
        8, 9, 10, 12, 12, 13, 13, 13, 13, 13,
        13, 14, 14, 14, 14, 14, 14, 15, 15, 15,
        15, 15, 15, 16, 16, 16, 16, 16, 16, 17,
        17, 17, 17, 17, 17, 18, 18, 18, 18, 18,
        18, 19, 19, 19, 19, 19, 19, 20, 20, 20,
        20, 20, 20, 21, 21, 21, 21, 21, 21, 22,
        22, 22, 22, 22, 22, 23, 23, 23, 23, 23,
        23, 24, 24, 24, 24, 24, 24, 25, 25, 25,
        25, 25, 25, 26, 26, 26, 26, 26, 26, 27,
        27,
    ];

    /// <summary>The damage ladder for burning hands, from <c>spell_burning_hands</c>.</summary>
    private static readonly int[] BurningHandsDamage =
    [
        0, 0, 0, 0, 0, 0, 0, 0, 0, 14,
        15, 17, 18, 20, 21, 23, 24, 26, 27, 28,
        29, 29, 29, 29, 29, 30, 30, 30, 30, 31,
        31, 31, 31, 32, 32, 32, 32, 33, 33, 33,
        33, 34, 34, 34, 34, 35, 35, 35, 35, 36,
        36, 36, 36, 37, 37, 37, 37, 38, 38, 38,
        38, 39, 39, 39, 39, 40, 40, 40, 40, 41,
        41, 41, 41, 42, 42, 42, 42, 43, 43, 43,
        43, 44, 44, 44, 44, 45, 45, 45, 45, 46,
        46, 46, 46, 47, 47, 47, 47, 48, 48, 48,
        48,
    ];

    /// <summary>The damage ladder for fireball, from <c>spell_fireball</c>.</summary>
    private static readonly int[] FireballDamage =
    [
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 30,
        32, 35, 37, 40, 42, 45, 47, 50, 52, 55,
        57, 60, 62, 65, 67, 70, 72, 75, 77, 80,
        81, 82, 83, 84, 85, 86, 87, 88, 89, 90,
        91, 92, 93, 94, 95, 96, 97, 98, 99, 100,
        101, 102, 103, 104, 105, 106, 107, 108, 109, 110,
        111, 112, 113, 114, 115, 116, 117, 118, 119, 120,
        121, 122, 123, 124, 125, 126, 127, 128, 129, 130,
        131,
    ];

    private static int RolledDamage(
        in SpellContext context,
        int[] ladder,
        int level,
        Character? victim,
        int damageClass)
    {
        int capped = Math.Clamp(level, 0, ladder.Length - 1);
        int damage = Roll.Range(context.Random, ladder[capped] / 2, ladder[capped] * 2);

        if (victim is not null && SpellSave.SavesSpell(capped, victim, damageClass, context.Random))
        {
            damage /= 2;
        }

        return damage;
    }

    private static void DealDamage(
        in SpellContext context,
        Character caster,
        Character? victim,
        int damage,
        int skill,
        int damageClass)
    {
        if (victim is null)
        {
            return;
        }

        if (caster.Fighting is null && !caster.IsNpc && !victim.IsNpc)
        {
            caster.Attacker = true;
            victim.Attacker = false;
        }

        context.Fight.DamageOld(caster, victim, damage, skill, damageClass, true);
    }

    private static void Heal(in SpellContext context, Character victim, Character caster, int amount, string message)
    {
        victim.Vitals.Hit = (short)Math.Min(victim.Vitals.Hit + amount, victim.Vitals.MaxHit);
        Fight.UpdatePosition(victim);
        SendToCharacter.WriteLine(context.For(victim), message);

        if (!ReferenceEquals(caster, victim))
        {
            SendToCharacter.WriteLine(context.For(caster), "Ok.");
        }
    }
}
