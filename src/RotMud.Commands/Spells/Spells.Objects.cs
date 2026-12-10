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
/// The spells that work on objects rather than on characters: <c>bless</c>, <c>curse</c>,
/// <c>fireproof</c>, and <c>remove curse</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// An object affect is stored, not applied: it does nothing until the object is worn, which is
/// why these routines mostly set an extra flag and append to <see cref="GameObject.Affects"/>.
/// The flag is what the next cast tests, and the affect is what the wearer feels.
/// </para>
/// <para>
/// Bless and curse answer each other. Each refuses an object that already carries its own flag,
/// and each tries to dispel the other's before setting its own, which is why a cursed sword can
/// be blessed and a blessed one cursed.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary>
    /// <c>spell_bless</c> against an object.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="target">Object being blessed.</param>
    private static void BlessObject(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        GameObject target)
    {
        if ((target.ExtraFlags & ExtraFlags.Bless) != 0)
        {
            Act.Write(context.For(caster), "$p is already blessed.", ActTarget.ToChar, item: target);
            return;
        }

        if ((target.ExtraFlags & ExtraFlags.Evil) != 0)
        {
            Affect? curse = AffectEngine.FindOnObject(target, SpellSlots.Curse);
            int defendLevel = curse?.Level ?? target.Level;

            if (!SpellSave.SavesDispel(level, defendLevel, 0, context.Random))
            {
                if (curse is not null)
                {
                    AffectEngine.RemoveFromObject(target, curse);
                }

                TellAll(context, caster, "$p glows a pale blue.", target);
                target.ExtraFlags &= ~ExtraFlags.Evil;
                return;
            }

            Act.Write(
                context.For(caster),
                "The evil of $p is too powerful for you to overcome.",
                ActTarget.ToChar,
                item: target);

            return;
        }

        AffectEngine.AddToObject(target, new Affect
        {
            Where = AffectWhere.Object,
            Type = skill,
            Level = level,
            Duration = 6 + level,
            Location = ApplyLocations.Saves,
            Modifier = -1,
            BitVector = (ulong)ExtraFlags.Bless,
        });

        TellAll(context, caster, "$p glows with a holy aura.", target);
    }

    /// <summary>
    /// <c>spell_curse</c>: the object branch first, then the character branch.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Character target, when the cast named one.</param>
    /// <param name="target">Object target, when the cast named one.</param>
    public static void Curse(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        if (target is not null)
        {
            CurseObject(context, skill, level, caster, target);
            return;
        }

        if (victim is null)
        {
            return;
        }

        if ((victim.AffectedBy & AffectedBy.Curse) != 0
            || SpellSave.SavesSpell(level, victim, DamageClass.Negative, context.Random))
        {
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 2 * level,
            Location = ApplyLocations.HitRoll,
            Modifier = -1 * (level / 8),
            BitVector = (ulong)AffectedBy.Curse,
        });

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = 2 * level,
            Location = ApplyLocations.SavingSpell,
            Modifier = level / 8,
        });

        SendToCharacter.WriteLine(context.For(victim), "You feel unclean.");

        if (!ReferenceEquals(caster, victim))
        {
            Act.Write(context.For(caster), "$N looks very uncomfortable.", ActTarget.ToChar, victim);
        }
    }

    /// <summary>
    /// <c>spell_fireproof</c>: the object never burns while the affect lasts.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the spell only works on objects.</param>
    /// <param name="target">Object being protected.</param>
    public static void Fireproof(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = victim;

        if (target is null)
        {
            return;
        }

        if ((target.ExtraFlags & ExtraFlags.BurnProof) != 0)
        {
            Act.Write(
                context.For(caster),
                "$p is already protected from burning.",
                ActTarget.ToChar,
                item: target);

            return;
        }

        AffectEngine.AddToObject(target, new Affect
        {
            Where = AffectWhere.Object,
            Type = skill,
            Level = level,
            Duration = Roll.Fuzzy(context.Random, level / 4),
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = (ulong)ExtraFlags.BurnProof,
        });

        Act.Write(context.For(caster), "You protect $p from fire.", ActTarget.ToChar, item: target);
        Act.Write(context.For(caster), "$p is surrounded by a protective aura.", ActTarget.ToRoom, item: target);
    }

    /// <summary>
    /// <c>spell_remove_curse</c>: lifts a no-drop curse from an object or a carried object.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Character target, when the cast named one.</param>
    /// <param name="target">Object target, when the cast named one.</param>
    public static void RemoveCurse(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;

        if (target is not null)
        {
            RemoveCurseFromObject(context, level, caster, target);
            return;
        }

        if (victim is null)
        {
            return;
        }

        if (Dispel.Check(victim, SpellSlots.Curse, level, context.Random))
        {
            SendToCharacter.WriteLine(context.For(victim), "You feel better.");
            Act.Write(context.For(victim), "$n looks more relaxed.", ActTarget.ToRoom);
        }

        for (GameObject? item = victim.Carrying; item is not null; item = item.NextContent)
        {
            if ((item.ExtraFlags & (ExtraFlags.NoDrop | ExtraFlags.NoRemove)) == 0
                || (item.ExtraFlags & ExtraFlags.NoUncurse) != 0)
            {
                continue;
            }

            if (SpellSave.SavesDispel(level, item.Level, 0, context.Random))
            {
                continue;
            }

            item.ExtraFlags &= ~(ExtraFlags.NoDrop | ExtraFlags.NoRemove);
            Act.Write(context.For(victim), "Your $p glows blue.", ActTarget.ToChar, item: item);
            Act.Write(context.For(victim), "$n's $p glows blue.", ActTarget.ToRoom, item: item);
            return;
        }
    }

    /// <summary><c>spell_curse</c> against an object, the half the character path skips.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="target">Object being cursed.</param>
    private static void CurseObject(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        GameObject target)
    {
        if ((target.ExtraFlags & ExtraFlags.Evil) != 0)
        {
            Act.Write(
                context.For(caster),
                "$p is already filled with evil.",
                ActTarget.ToChar,
                item: target);

            return;
        }

        if ((target.ExtraFlags & ExtraFlags.Bless) != 0)
        {
            Affect? bless = AffectEngine.FindOnObject(target, SpellSlots.Bless);
            int defendLevel = bless?.Level ?? target.Level;

            if (!SpellSave.SavesDispel(level, defendLevel, 0, context.Random))
            {
                if (bless is not null)
                {
                    AffectEngine.RemoveFromObject(target, bless);
                }

                TellAll(context, caster, "$p glows with a red aura.", target);
                target.ExtraFlags &= ~ExtraFlags.Bless;
                return;
            }

            Act.Write(
                context.For(caster),
                "The holy aura of $p is too powerful for you to overcome.",
                ActTarget.ToChar,
                item: target);

            return;
        }

        AffectEngine.AddToObject(target, new Affect
        {
            Where = AffectWhere.Object,
            Type = skill,
            Level = level,
            Duration = 2 * level,
            Location = ApplyLocations.Saves,
            Modifier = 1,
            BitVector = (ulong)ExtraFlags.Evil,
        });

        TellAll(context, caster, "$p glows with a malevolent aura.", target);
    }

    /// <summary>The object half of <c>spell_remove_curse</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="target">Object being un-cursed.</param>
    private static void RemoveCurseFromObject(
        in SpellContext context,
        int level,
        Character caster,
        GameObject target)
    {
        if ((target.ExtraFlags & (ExtraFlags.NoDrop | ExtraFlags.NoRemove)) == 0)
        {
            Act.Write(context.For(caster), "There is no curse on $p.", ActTarget.ToChar, item: target);
            return;
        }

        if ((target.ExtraFlags & ExtraFlags.NoUncurse) != 0
            || SpellSave.SavesDispel(level + 2, target.Level, 0, context.Random))
        {
            Act.Write(
                context.For(caster),
                "The curse on $p is beyond your power.",
                ActTarget.ToChar,
                item: target);

            return;
        }

        target.ExtraFlags &= ~(ExtraFlags.NoDrop | ExtraFlags.NoRemove);
        TellAll(context, caster, "$p glows blue.", target);
    }

    /// <summary>Writes one line to the caster and to the room, the <c>TO_ALL</c> target.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="caster">Caster the message is anchored on.</param>
    /// <param name="format">Format with <c>$p</c>.</param>
    /// <param name="item">Object being named.</param>
    private static void TellAll(
        in SpellContext context,
        Character caster,
        ReadOnlySpan<char> format,
        GameObject item)
    {
        Act.Write(context.For(caster), format, ActTarget.ToChar, item: item);
        Act.Write(context.For(caster), format, ActTarget.ToRoom, item: item);
    }

    /// <summary>Runs <c>spell_enchant_armor</c> from <c>magic.c:2515</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the spell only works on a carried object.</param>
    /// <param name="target">Armour being enchanted.</param>
    /// <remarks>
    /// The risk grows with what the piece already carries, so a plain breastplate is the only
    /// safe thing to practise on: every existing affect that is not armour class, and the
    /// square of the armour bonus itself, pushes the failure percentage up. A roll under a
    /// fifth of it destroys the piece, under a third strips it of every affect and flag, and at
    /// or under the whole of it nothing happens.
    /// </remarks>
    public static void EnchantArmor(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = victim;

        if (target is null)
        {
            return;
        }

        if (target.ItemType != ItemTypes.Armor)
        {
            SendToCharacter.WriteLine(context.For(caster), "That isn't an armor.");
            return;
        }

        if (target.WearLoc != WearSlots.None)
        {
            SendToCharacter.WriteLine(context.For(caster), "The item must be carried to be enchanted.");
            return;
        }

        int acBonus = 0;
        int fail = ArmorBaseFailure;
        bool acFound = false;

        if (!target.Enchanted)
        {
            foreach (AffectData data in target.Prototype.Affects)
            {
                if (data.Location == ApplyLocations.ArmorClass)
                {
                    acBonus = data.Modifier;
                    acFound = true;
                    fail += ArmorBonusPenalty * acBonus * acBonus;
                }
                else
                {
                    fail += ArmorForeignPenalty;
                }
            }
        }

        foreach (Affect affect in target.Affects)
        {
            if (affect.Location == ApplyLocations.ArmorClass)
            {
                acBonus = affect.Modifier;
                acFound = true;
                fail += ArmorBonusPenalty * acBonus * acBonus;
            }
            else
            {
                fail += ArmorForeignPenalty;
            }
        }

        fail -= level;

        if ((target.ExtraFlags & ExtraFlags.Bless) != 0)
        {
            fail -= 15;
        }

        if ((target.ExtraFlags & ExtraFlags.Glow) != 0)
        {
            fail -= 5;
        }

        fail = Math.Clamp(fail, LowestFailure, ArmorHighestFailure);

        int result = Roll.Percent(context.Random);

        if (result < fail / 5)
        {
            TellAll(context, caster, "$p flares blindingly... and evaporates!", target);
            Extract(context.World, caster, target);
            return;
        }

        if (result < fail / 3)
        {
            Act.Write(
                context.For(caster),
                "$p glows brightly, then fades...oops.",
                ActTarget.ToChar,
                item: target);

            Act.Write(context.For(caster), "$p glows brightly, then fades.", ActTarget.ToRoom, item: target);

            target.Enchanted = true;
            target.Affects.Clear();
            target.ExtraFlags = ExtraFlags.None;
            return;
        }

        if (result <= fail)
        {
            SendToCharacter.WriteLine(context.For(caster), "Nothing seemed to happen.");
            return;
        }

        CopyPrototypeAffects(target);

        int added;

        if (result <= 90 - (level / 5))
        {
            TellAll(context, caster, "$p shimmers with a gold aura.", target);
            target.ExtraFlags |= ExtraFlags.Magic;
            added = -1;
        }
        else
        {
            TellAll(context, caster, "$p glows a brillant gold!", target);
            target.ExtraFlags |= ExtraFlags.Magic | ExtraFlags.Glow;
            added = -2;
        }

        if (target.Level < Levels.Hero)
        {
            target.Level = Math.Min(Levels.Hero - 1, target.Level + 1);
        }

        if (!acFound)
        {
            AffectEngine.AddToObject(target, new Affect
            {
                Where = AffectWhere.Object,
                Type = skill,
                Level = level,
                Duration = -1,
                Location = ApplyLocations.ArmorClass,
                Modifier = added,
            });

            return;
        }

        for (int index = 0; index < target.Affects.Count; index++)
        {
            Affect affect = target.Affects[index];

            if (affect.Location == ApplyLocations.ArmorClass)
            {
                target.Affects[index] = Enchanted(affect, skill, level, added);
            }
        }
    }

    /// <summary>Runs <c>spell_enchant_weapon</c> from <c>magic.c:2693</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the spell only works on a carried object.</param>
    /// <param name="target">Weapon being enchanted.</param>
    /// <remarks>
    /// The same ladder as the armour, scaled differently: the penalty per existing hit roll or
    /// damage roll is twice its square, a foreign affect costs twenty five, and the cast level
    /// counts for one and a half times itself because a weapon is the harder of the two. A
    /// successful enchant improves both rolls, and a bonus past four makes the weapon hum.
    /// </remarks>
    public static void EnchantWeapon(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = victim;

        if (target is null)
        {
            return;
        }

        if (target.ItemType != ItemTypes.Weapon)
        {
            SendToCharacter.WriteLine(context.For(caster), "That isn't a weapon.");
            return;
        }

        if (target.WearLoc != WearSlots.None)
        {
            SendToCharacter.WriteLine(context.For(caster), "The item must be carried to be enchanted.");
            return;
        }

        int hitBonus = 0;
        int damBonus = 0;
        int fail = WeaponBaseFailure;
        bool hitFound = false;
        bool damFound = false;

        if (!target.Enchanted)
        {
            foreach (AffectData data in target.Prototype.Affects)
            {
                fail += WeaponAffectPenalty(
                    data.Location,
                    data.Modifier,
                    ref hitBonus,
                    ref damBonus,
                    ref hitFound,
                    ref damFound);
            }
        }

        foreach (Affect affect in target.Affects)
        {
            fail += WeaponAffectPenalty(
                affect.Location,
                affect.Modifier,
                ref hitBonus,
                ref damBonus,
                ref hitFound,
                ref damFound);
        }

        fail -= 3 * level / 2;

        if ((target.ExtraFlags & ExtraFlags.Bless) != 0)
        {
            fail -= 15;
        }

        if ((target.ExtraFlags & ExtraFlags.Glow) != 0)
        {
            fail -= 5;
        }

        fail = Math.Clamp(fail, LowestFailure, WeaponHighestFailure);

        int result = Roll.Percent(context.Random);

        if (result < fail / 5)
        {
            // The source spells the room's line differently from the caster's, typo included.
            Act.Write(
                context.For(caster),
                "$p shivers violently and explodes!",
                ActTarget.ToChar,
                item: target);

            Act.Write(
                context.For(caster),
                "$p shivers violently and explodeds!",
                ActTarget.ToRoom,
                item: target);

            Extract(context.World, caster, target);
            return;
        }

        if (result < fail / 2)
        {
            Act.Write(
                context.For(caster),
                "$p glows brightly, then fades...oops.",
                ActTarget.ToChar,
                item: target);

            Act.Write(context.For(caster), "$p glows brightly, then fades.", ActTarget.ToRoom, item: target);

            target.Enchanted = true;
            target.Affects.Clear();
            target.ExtraFlags = ExtraFlags.None;
            return;
        }

        if (result <= fail)
        {
            SendToCharacter.WriteLine(context.For(caster), "Nothing seemed to happen.");
            return;
        }

        CopyPrototypeAffects(target);

        int added;

        if (result <= 100 - (level / 5))
        {
            TellAll(context, caster, "$p glows blue.", target);
            target.ExtraFlags |= ExtraFlags.Magic;
            added = 1;
        }
        else
        {
            TellAll(context, caster, "$p glows a brillant blue!", target);
            target.ExtraFlags |= ExtraFlags.Magic | ExtraFlags.Glow;
            added = 2;
        }

        if (target.Level < Levels.Hero - 1)
        {
            target.Level = Math.Min(Levels.Hero - 1, target.Level + 1);
        }

        EnchantRoll(target, ApplyLocations.DamRoll, skill, level, added, damFound);
        EnchantRoll(target, ApplyLocations.HitRoll, skill, level, added, hitFound);
    }

    /// <summary>
    /// Lifts the prototype's affects onto the object itself, the copy in both enchantments.
    /// </summary>
    /// <param name="item">Object being enchanted.</param>
    /// <remarks>
    /// Once the copy exists the object's own list is the whole truth, which is what
    /// <see cref="Character.Wear"/> already expects from <see cref="GameObject.Enchanted"/>.
    /// The affects are linked rather than applied, because the source's loop writes the list
    /// by hand and an unapplied affect changes nothing until the object is worn.
    /// </remarks>
    private static void CopyPrototypeAffects(GameObject item)
    {
        if (item.Enchanted)
        {
            return;
        }

        item.Enchanted = true;

        foreach (AffectData data in item.Prototype.Affects)
        {
            Affect copied = AffectEngine.FromData(data);

            // The source stores UMAX(0, type), so an apply with no spell behind it reads as
            // the first slot rather than as the -1 sentinel.
            if (copied.Type < 0)
            {
                copied = new Affect
                {
                    Where = copied.Where,
                    Type = 0,
                    Level = copied.Level,
                    Duration = copied.Duration,
                    Location = copied.Location,
                    Modifier = copied.Modifier,
                    BitVector = copied.BitVector,
                };
            }

            item.Affects.Insert(0, copied);
        }
    }

    /// <summary>One of the two rolls an enchantment raises, whichever list it is already in.</summary>
    /// <param name="item">Object being enchanted.</param>
    /// <param name="location">Apply location to raise.</param>
    /// <param name="skill">Skill slot that takes credit for the affect.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="added">Amount to add, or to subtract for armour.</param>
    /// <param name="found">Whether the object already carried that location.</param>
    private static void EnchantRoll(
        GameObject item,
        int location,
        int skill,
        int level,
        int added,
        bool found)
    {
        if (!found)
        {
            AffectEngine.AddToObject(item, new Affect
            {
                Where = AffectWhere.Object,
                Type = skill,
                Level = level,
                Duration = -1,
                Location = location,
                Modifier = added,
            });

            return;
        }

        for (int index = 0; index < item.Affects.Count; index++)
        {
            Affect affect = item.Affects[index];

            if (affect.Location != location)
            {
                continue;
            }

            Affect raised = Enchanted(affect, skill, level, added);
            item.Affects[index] = raised;

            if (raised.Modifier > 4)
            {
                item.ExtraFlags |= ExtraFlags.Hum;
            }
        }
    }

    /// <summary>A copy of an affect with the enchantment folded into it.</summary>
    /// <param name="affect">Affect being changed.</param>
    /// <param name="skill">Skill slot that takes credit for it.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="added">Amount added to the modifier.</param>
    /// <returns>The replacement affect.</returns>
    /// <remarks>
    /// <see cref="Affect.Type"/> is init-only, so raising the type and the modifier means a new
    /// affect rather than an edit. The object cannot be worn here, which is why replacing the
    /// element costs no bookkeeping: nothing has applied it to anybody yet.
    /// </remarks>
    private static Affect Enchanted(Affect affect, int skill, int level, int added) => new()
    {
        Where = affect.Where,
        Type = skill,
        Level = Math.Max(affect.Level, level),
        Duration = affect.Duration,
        Location = affect.Location,
        Modifier = affect.Modifier + added,
        BitVector = affect.BitVector,
    };

    /// <summary>Adds one weapon affect's penalty to the failure percentage.</summary>
    /// <param name="location">Apply location of the affect.</param>
    /// <param name="modifier">Modifier of the affect.</param>
    /// <param name="hitBonus">Running hit-roll bonus.</param>
    /// <param name="damBonus">Running damage-roll bonus.</param>
    /// <param name="hitFound">Whether a hit-roll affect was seen.</param>
    /// <param name="damFound">Whether a damage-roll affect was seen.</param>
    /// <returns>The penalty that affect adds.</returns>
    private static int WeaponAffectPenalty(
        int location,
        int modifier,
        ref int hitBonus,
        ref int damBonus,
        ref bool hitFound,
        ref bool damFound)
    {
        switch (location)
        {
            case ApplyLocations.HitRoll:
                hitBonus = modifier;
                hitFound = true;
                return WeaponBonusPenalty * hitBonus * hitBonus;

            case ApplyLocations.DamRoll:
                damBonus = modifier;
                damFound = true;
                return WeaponBonusPenalty * damBonus * damBonus;

            default:
                return WeaponForeignPenalty;
        }
    }

    /// <summary>Destroys an object outright, the <c>extract_obj</c> call both enchantments make.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="actor">Owner of the object.</param>
    /// <param name="item">Object being destroyed.</param>
    internal static void Extract(MudWorld world, Character actor, GameObject item)
    {
        actor.Unwear(item);
        item.Detach();
        world.RemoveGameObject(item);
    }

    /// <summary>The floor of failure both enchantments clamp to.</summary>
    private const int LowestFailure = 5;

    /// <summary>Highest failure an armour enchantment can reach.</summary>
    private const int ArmorHighestFailure = 85;

    /// <summary>Highest failure a weapon enchantment can reach.</summary>
    private const int WeaponHighestFailure = 95;

    /// <summary>Failure an enchantment starts from, before anything the object carries.</summary>
    private const int ArmorBaseFailure = 25;

    /// <summary>Failure a weapon enchantment starts from.</summary>
    private const int WeaponBaseFailure = 25;

    /// <summary>Penalty per square of the armour class the piece already carries.</summary>
    private const int ArmorBonusPenalty = 5;

    /// <summary>Penalty per square of a hit roll or damage roll the weapon already carries.</summary>
    private const int WeaponBonusPenalty = 2;

    /// <summary>Penalty for an affect an armour enchantment cannot build on.</summary>
    private const int ArmorForeignPenalty = 20;

    /// <summary>Penalty for an affect a weapon enchantment cannot build on.</summary>
    private const int WeaponForeignPenalty = 25;
}
