// Ported from RoT 1.4 (rot14-src/src/magic.c, rot14-src/src/magic2.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;
using RotMud.Core.Progression;

namespace RotMud.Commands.Spells;

/// <summary>
/// The clerical tail: the creation spells, the small boons, and the four that smite.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// This is the half of <c>magic.c</c> that makes things rather than changes them: five spells
/// that create an object from a limbo prototype, four that hand out an affect or a point, two
/// that speak, and four that hurt. The creation spells all read
/// <see cref="SpellContext.Argument"/> for an optional object name, because their target kind is
/// <c>TAR_IGNORE</c>.
/// </para>
/// <para>
/// The tail of the same idea, <c>identify</c>, <c>empower</c>, <c>animate</c>, and
/// <c>resurrect</c>, lives in <c>Spells.Uncategorized.cs</c>, which is also where the one pet helper
/// they share with <c>conjure</c> sits.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary><c>OBJ_VNUM_MUSHROOM</c>: the food a create food spell makes.</summary>
    public const int MushroomVnum = 20;

    /// <summary><c>OBJ_VNUM_LIGHT_BALL</c>: the light a continual light spell makes.</summary>
    public const int LightBallVnum = 21;

    /// <summary><c>OBJ_VNUM_SPRING</c>: the fountain a create spring spell makes.</summary>
    public const int SpringVnum = 22;

    /// <summary><c>OBJ_VNUM_VOODOO</c>: the doll a voodoo spell makes.</summary>
    public const int VoodooVnum = ObjectVnums.Voodoo;

    /// <summary><c>OBJ_VNUM_ROSE</c>: the flower a create rose spell makes.</summary>
    public const int RoseVnum = 1001;

    /// <summary><c>LIQ_WATER</c>: the liquid index water occupies.</summary>
    private const int LiquidWater = 0;

    /// <summary>Runs <c>spell_continual_light</c> from <c>magic.c:1684</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused; a named object comes from the argument.</param>
    /// <remarks>
    /// With a name it makes a carried object glow; without one it drops a light ball on the
    /// floor. The two halves make it the only spell that reads a name that may not be there.
    /// </remarks>
    public static void ContinualLight(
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
        _ = target;

        if (context.Argument.Length > 0)
        {
            if (ObjectSearch.FindCarriedUnworn(caster, context.Argument.AsSpan()) is not GameObject item)
            {
                SendToCharacter.WriteLine(context.For(caster), "You don't see that here.");
                return;
            }

            if ((item.ExtraFlags & ExtraFlags.Glow) != 0)
            {
                Act.Write(context.For(caster), "$p is already glowing.", ActTarget.ToChar, null, item);
                return;
            }

            item.ExtraFlags |= ExtraFlags.Glow;
            Act.Write(context.For(caster), "$p glows with a white light.", ActTarget.ToChar, null, item);
            Act.Write(context.For(caster), "$p glows with a white light.", ActTarget.ToRoom, null, item);
            return;
        }

        if (Create(context, caster, LightBallVnum) is not GameObject light)
        {
            return;
        }

        Act.Write(context.For(caster), "$n twiddles $s thumbs and $p appears.", ActTarget.ToRoom, null, light);
        Act.Write(context.For(caster), "You twiddle your thumbs and $p appears.", ActTarget.ToChar, null, light);
    }

    /// <summary>Runs <c>spell_control_weather</c> from <c>magic.c:1718</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused; the word better or worse comes from the argument.</param>
    /// <remarks>
    /// It nudges the barometer rather than setting the sky, so the change the weather tick
    /// already applies carries the spell out over the next few hours.
    /// </remarks>
    public static void ControlWeather(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = victim;
        _ = target;

        int change = new DiceRoll(level / 3, 4).Roll(context.Random);

        if (context.Argument.Equals("better", StringComparison.OrdinalIgnoreCase))
        {
            context.World.Weather.Change += change;
        }
        else if (context.Argument.Equals("worse", StringComparison.OrdinalIgnoreCase))
        {
            context.World.Weather.Change -= change;
        }
        else
        {
            SendToCharacter.WriteLine(context.For(caster), "Do you want it to get better or worse?");
        }

        SendToCharacter.WriteLine(context.For(caster), "Ok.");
    }

    /// <summary>Runs <c>spell_create_food</c> from <c>magic.c:1733</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused.</param>
    public static void CreateFood(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = victim;
        _ = target;

        if (Create(context, caster, MushroomVnum) is not GameObject food)
        {
            return;
        }

        food.Value[0] = level / 2;
        food.Value[1] = level;

        Act.Write(context.For(caster), "$p suddenly appears.", ActTarget.ToRoom, null, food);
        Act.Write(context.For(caster), "$p suddenly appears.", ActTarget.ToChar, null, food);
    }

    /// <summary>Runs <c>spell_create_rose</c> from <c>magic.c:1746</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>The one creation spell that puts its object in the caster's hands.</remarks>
    public static void CreateRose(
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
        _ = target;

        if (context.World.GetObjectPrototype(RoseVnum) is not ObjectData prototype)
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        GameObject rose = GameObject.FromPrototype(prototype);
        context.World.AddGameObject(rose);
        rose.MoveToCharacter(caster);

        Act.Write(context.For(caster), "$n has created a beautiful {Rred rose{x.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context.For(caster), "You create a beautiful {Rred rose{x.");
    }

    /// <summary>Runs <c>spell_create_spring</c> from <c>magic.c:1756</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused.</param>
    public static void CreateSpring(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = victim;
        _ = target;

        if (Create(context, caster, SpringVnum) is not GameObject spring)
        {
            return;
        }

        spring.Timer = level;

        Act.Write(context.For(caster), "$p flows from the ground.", ActTarget.ToRoom, null, spring);
        Act.Write(context.For(caster), "$p flows from the ground.", ActTarget.ToChar, null, spring);
    }

    /// <summary>Runs <c>spell_create_water</c> from <c>magic.c:1770</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Drink container being filled.</param>
    /// <remarks>
    /// Rain doubles what one casting puts in the vessel, which is the only place the weather
    /// reaches a spell.
    /// </remarks>
    public static void CreateWater(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = victim;

        if (target is null)
        {
            return;
        }

        if (target.ItemType != ItemTypes.DrinkContainer)
        {
            SendToCharacter.WriteLine(context.For(caster), "It is unable to hold water.");
            return;
        }

        if (target.Value[2] != LiquidWater && target.Value[1] != 0)
        {
            SendToCharacter.WriteLine(context.For(caster), "It contains some other liquid.");
            return;
        }

        int capacity = target.Value[0] - target.Value[1];
        int multiplier = (int)context.World.Weather.Sky >= (int)Sky.Raining ? 4 : 2;
        int water = Math.Min(level * multiplier, capacity);

        if (water <= 0)
        {
            return;
        }

        target.Value[2] = LiquidWater;
        target.Value[1] += water;

        if (!KeywordResolver.IsName("water", target.Prototype.Name))
        {
            target.Keywords = target.Prototype.Name + " water";
        }

        Act.Write(context.For(caster), "$p is filled.", ActTarget.ToChar, null, target);
    }

    /// <summary>Runs <c>spell_know_alignment</c> from <c>magic.c:3928</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void KnowAlignment(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = target;

        if (victim is null)
        {
            return;
        }

        string line = victim.Alignment switch
        {
            > 700 => "$N has a pure and good aura.",
            > 350 => "$N is of excellent moral character.",
            > 100 => "$N is often kind and thoughtful.",
            > -100 => "$N doesn't have a firm moral commitment.",
            > -350 => "$N lies to $S friends.",
            > -700 => "$N is a black-hearted murderer.",
            _ => "$N is the embodiment of pure evil!.",
        };

        Act.Write(context.For(caster), line, ActTarget.ToChar, victim);
    }

    /// <summary>Runs <c>spell_mass_healing</c> from <c>magic.c:4085</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the spell reaches the room.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>Heals the caster's own kind and nobody else: a player heals players.</remarks>
    public static void MassHealing(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = victim;
        _ = target;

        if (caster.InRoom is not Room room)
        {
            return;
        }

        List<Character> occupants = [];

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            occupants.Add(other);
        }

        foreach (Character other in occupants)
        {
            if (other.IsNpc != caster.IsNpc)
            {
                continue;
            }

            Heal(context, SpellSlots.Heal, level, caster, other, null);
            Refresh(context, SpellSlots.Refresh, level, caster, other, null);
        }
    }

    /// <summary>Runs <c>spell_restore_mana</c> from <c>magic.c:4543</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void RestoreMana(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = target;

        if (victim is null)
        {
            return;
        }

        victim.Vitals.Mana = (short)Math.Min(victim.Vitals.Mana + 51, victim.Vitals.MaxMana);

        SendToCharacter.WriteLine(
            context.For(victim),
            victim.Vitals.Mana == victim.Vitals.MaxMana ? "You feel fully focused!" : "You feel more focused.");

        if (!ReferenceEquals(caster, victim))
        {
            SendToCharacter.WriteLine(context.For(caster), "Ok.");
        }
    }

    /// <summary>Runs <c>spell_ventriloquate</c> from <c>magic.c:4840</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused; the argument holds the speaker and the words.</param>
    /// <remarks>
    /// The speaker never hears anything, because the spell is aimed at the people who might
    /// believe it. A bystander who makes the saving throw sees through it.
    /// </remarks>
    public static void Ventriloquate(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = victim;
        _ = target;

        ReadOnlySpan<char> speakerName = ArgumentReader.Word(context.Argument, out ReadOnlySpan<char> words);

        if (caster.InRoom is not Room room)
        {
            return;
        }

        List<Character> occupants = [];

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            occupants.Add(other);
        }

        string believes = $"{Capitalize(speakerName)} says '{{S{words}{{x'.";
        string doubts = $"Someone makes {speakerName} say '{{S{words}{{x'.";

        foreach (Character other in occupants)
        {
            if (KeywordResolver.IsName(speakerName, other.Name))
            {
                continue;
            }

            bool saved = SpellSave.SavesSpell(level, other, DamageClass.Other, context.Random);
            SendToCharacter.WriteLine(context.For(other), saved ? doubts : believes);
        }
    }

    /// <summary>Runs <c>spell_quest_pill</c> from <c>magic2.c:631</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void QuestPill(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = target;

        if (victim is null || victim.IsNpc)
        {
            return;
        }

        victim.QuestPoints++;
        SendToCharacter.WriteLine(context.For(victim), "{YYou've gained a {RQuest Point{Y!{x");

        if (!ReferenceEquals(caster, victim))
        {
            SendToCharacter.WriteLine(context.For(caster), "Ok.");
        }
    }

    /// <summary>Runs <c>spell_farsight</c> from <c>magic2.c:50</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Farsight(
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

        if ((victim.AffectedBy & AffectedBy.FarSight) != 0)
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(caster), "Your eyes are already as good as they get.");
            }
            else
            {
                Act.Write(context.For(caster), "$N can see just fine.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = level,
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = (ulong)AffectedBy.FarSight,
        });

        SendToCharacter.WriteLine(context.For(victim), "Your eyes jump into focus.");

        if (!ReferenceEquals(caster, victim))
        {
            SendToCharacter.WriteLine(context.For(caster), "Ok.");
        }
    }

    /// <summary>Runs <c>spell_protection_voodoo</c> from <c>magic2.c:77</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>The one shield spell that says nothing at all when it works.</remarks>
    public static void ProtectionVoodoo(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = caster;
        _ = target;

        if (victim is null || (victim.ShieldedBy & ShieldFlags.ProtectVoodoo) != 0)
        {
            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Shields,
            Type = skill,
            Level = level,
            Duration = level,
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = (ulong)ShieldFlags.ProtectVoodoo,
        });
    }

    /// <summary>Runs <c>spell_voodoo</c> from <c>magic2.c:645</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// Takes the player's own body part out of their hand, which is how the doll knows whose
    /// name to carry: the part's keywords are already that name.
    /// </remarks>
    public static void Voodoo(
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
        _ = target;

        if (caster.GetEquipment(WearSlots.Hold) is not GameObject part
            || part.Prototype.Vnum < ObjectVnums.SeveredHead
            || part.Prototype.Vnum > ObjectVnums.Brains)
        {
            SendToCharacter.WriteLine(context.For(caster), "You are not holding a body part.");
            return;
        }

        if (part.Value[4] == 0)
        {
            SendToCharacter.WriteLine(context.For(caster), "This body part is from a mobile.");
            return;
        }

        if (context.World.GetObjectPrototype(VoodooVnum) is not ObjectData prototype)
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(part.Keywords, out _);
        GameObject doll = GameObject.FromPrototype(prototype);

        doll.ShortDescription = Fill(doll.ShortDescription, name);
        doll.Description = Fill(doll.Description, name);
        doll.Keywords = Fill(doll.Keywords, name);

        context.World.AddGameObject(doll);

        Act.Write(context.For(caster), "$p morphs into a voodoo doll", ActTarget.ToChar, null, part);
        Extract(context.World, caster, part);
        doll.MoveToCharacter(caster);
        caster.Wear(doll, WearSlots.Hold);
        Act.Write(context.For(caster), "$n has created $p!", ActTarget.ToRoom, null, doll);
    }

    /// <summary>Runs <c>spell_ray_of_truth</c> from <c>magic.c:4343</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The damage is scaled by the square of the victim's alignment once it is shifted by 350,
    /// so a good victim takes nothing and a black-hearted one takes the lot. An evil caster
    /// takes the ray themselves.
    /// </remarks>
    public static void RayOfTruth(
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
            SendToCharacter.WriteLine(context.For(caster), "The energy explodes inside you!");
        }

        if (!ReferenceEquals(victim, caster))
        {
            Act.Write(
                context.For(caster),
                "$n raises $s hand, and a blinding ray of light shoots forth!",
                ActTarget.ToRoom);

            SendToCharacter.WriteLine(
                context.For(caster),
                "You raise your hand and a blinding ray of light shoots forth!");
        }

        if (CombatMath.AlignmentOf(victim) == AlignmentBand.Good)
        {
            Act.Write(context.For(victim), "$n seems unharmed by the light.", ActTarget.ToRoom);
            SendToCharacter.WriteLine(context.For(victim), "The light seems powerless to affect you.");
            return;
        }

        int damage = new DiceRoll(level, 10).Roll(context.Random);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Holy, context.Random))
        {
            damage /= 2;
        }

        int align = victim.Alignment - 350;

        if (align < -1000)
        {
            align = -1000 + ((align + 1000) / 3);
        }

        damage = damage * align * align / 1000000;

        if (caster.Fighting is null && !caster.IsNpc && !victim.IsNpc)
        {
            caster.Attacker = true;
            victim.Attacker = false;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Holy);
        Blindness(context, SpellSlots.Blindness, 3 * level / 4, caster, victim, null);
    }

    /// <summary>Runs <c>spell_demonfire</c> from <c>magic.c:2005</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Demonfire(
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

        if (!caster.IsNpc && CombatMath.AlignmentOf(caster) != AlignmentBand.Evil)
        {
            victim = caster;
            SendToCharacter.WriteLine(context.For(caster), "The demons turn upon you!");
        }

        caster.Alignment = Math.Max(-1000, caster.Alignment - 50);

        if (!ReferenceEquals(victim, caster))
        {
            Act.Write(context.For(caster), "$n calls forth the demons of Hell upon $N!", ActTarget.ToRoom, victim);
            Act.Write(context.For(caster), "$n has assailed you with the demons of Hell!", ActTarget.ToVictim, victim);
            SendToCharacter.WriteLine(context.For(caster), "You conjure forth the demons of hell!");
        }

        if (caster.Fighting is null && !caster.IsNpc && !victim.IsNpc)
        {
            caster.Attacker = true;
            victim.Attacker = false;
        }

        int damage = new DiceRoll(level, 10).Roll(context.Random);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Negative, context.Random))
        {
            damage /= 2;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Negative);
        Curse(context, SpellSlots.Curse, 3 * level / 4, caster, victim, null);
    }

    /// <summary>Runs <c>spell_holy_word</c> from <c>magic.c:3515</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the spell judges the whole room.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The caster pays for it whether or not anybody was judged: half their hit points and all
    /// of their movement, every time.
    /// </remarks>
    public static void HolyWord(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = victim;
        _ = target;

        Act.Write(context.For(caster), "$n utters a word of divine power!", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context.For(caster), "You utter a word of divine power.");

        if (caster.InRoom is Room room)
        {
            List<Character> occupants = [];

            for (Character? other = room.People; other is not null; other = other.NextInRoom)
            {
                occupants.Add(other);
            }

            AlignmentBand faith = CombatMath.AlignmentOf(caster);

            foreach (Character other in occupants)
            {
                if (CombatMath.AlignmentOf(other) == faith)
                {
                    SendToCharacter.WriteLine(context.For(other), "You feel full more powerful.");
                    Frenzy(context, SpellSlots.Frenzy, level, caster, other, null);
                    Bless(context, SpellSlots.Bless, level, caster, other, null);
                    continue;
                }

                if (context.Fight.IsSafeSpell(caster, other, area: true))
                {
                    continue;
                }

                if (caster.Fighting is null && !caster.IsNpc && !other.IsNpc)
                {
                    caster.Attacker = true;
                    other.Attacker = false;
                }

                bool opposed = faith != AlignmentBand.Neutral
                    && CombatMath.AlignmentOf(other) != AlignmentBand.Neutral;

                if (opposed)
                {
                    Curse(context, SpellSlots.Curse, level, caster, other, null);
                    SendToCharacter.WriteLine(context.For(other), "You are struck down!");
                    DealDamage(
                        context,
                        caster,
                        other,
                        new DiceRoll(level, 6).Roll(context.Random),
                        skill,
                        DamageClass.Energy);
                    continue;
                }

                if (faith == AlignmentBand.Neutral)
                {
                    Curse(context, SpellSlots.Curse, level / 2, caster, other, null);
                    SendToCharacter.WriteLine(context.For(other), "You are struck down!");
                    DealDamage(
                        context,
                        caster,
                        other,
                        new DiceRoll(level, 4).Roll(context.Random),
                        skill,
                        DamageClass.Energy);
                }
            }
        }

        SendToCharacter.WriteLine(context.For(caster), "You feel drained.");
        caster.Vitals.Move = 0;
        caster.Vitals.Hit = (short)(caster.Vitals.Hit / 2);
    }

    /// <summary>Runs <c>spell_energy_drain</c> from <c>magic.c:2919</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// Against a victim above level two it costs experience, half their mana, and half their
    /// movement, and hands the caster the hit points it rolled. Below that it simply kills.
    /// </remarks>
    public static void EnergyDrain(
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

        if (!ReferenceEquals(victim, caster))
        {
            caster.Alignment = Math.Max(-1000, caster.Alignment - 50);
        }

        if (SpellSave.SavesSpell(level, victim, DamageClass.Negative, context.Random))
        {
            SendToCharacter.WriteLine(context.For(victim), "You feel a momentary chill.");
            return;
        }

        int damage;

        if (victim.Level <= 2)
        {
            damage = caster.Vitals.Hit + 1;
        }
        else
        {
            int lost = Roll.Range(context.Random, level / 2, 3 * level / 2);
            ExperienceGrant grant = Experience.Grant(victim, -lost, context.Random);
            LevelUps.Announce(context.For(victim), victim, grant);

            victim.Vitals.Mana = (short)(victim.Vitals.Mana / 2);
            victim.Vitals.Move = (short)(victim.Vitals.Move / 2);
            damage = new DiceRoll(1, level).Roll(context.Random);
            caster.Vitals.Hit = (short)Math.Clamp(
                caster.Vitals.Hit + damage,
                Vitals.MinValue,
                Vitals.MaxValue);
        }

        if (caster.Fighting is null && !caster.IsNpc && !victim.IsNpc)
        {
            caster.Attacker = true;
            victim.Attacker = false;
        }

        SendToCharacter.WriteLine(context.For(victim), "You feel your life slipping away!");
        SendToCharacter.WriteLine(context.For(caster), "Wow....what a rush!");
        DealDamage(context, caster, victim, damage, skill, DamageClass.Negative);
    }

    /// <summary>Runs <c>spell_recharge</c> from <c>magic.c:4395</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Wand or staff being charged.</param>
    /// <remarks>
    /// A recharged item has <c>value[1]</c> cleared, which is what stops it being recharged a
    /// second time; the price of failing the roll is that the item explodes.
    /// </remarks>
    public static void Recharge(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = victim;

        if (target is null)
        {
            return;
        }

        if (target.ItemType is not (ItemTypes.Wand or ItemTypes.Staff))
        {
            SendToCharacter.WriteLine(context.For(caster), "That item does not carry charges.");
            return;
        }

        if (target.Value[3] >= 3 * level / 2)
        {
            SendToCharacter.WriteLine(context.For(caster), "Your skills are not great enough for that.");
            return;
        }

        if (target.Value[1] == 0)
        {
            SendToCharacter.WriteLine(context.For(caster), "That item has already been recharged once.");
            return;
        }

        int chance = 40 + (2 * level);
        chance -= target.Value[3];
        chance -= (target.Value[1] - target.Value[2]) * (target.Value[1] - target.Value[2]);
        chance = Math.Max(level / 2, chance);

        int percent = Roll.Percent(context.Random);

        if (percent < chance / 2)
        {
            Act.Write(context.For(caster), "$p glows softly.", ActTarget.ToChar, null, target);
            Act.Write(context.For(caster), "$p glows softly.", ActTarget.ToRoom, null, target);
            target.Value[2] = Math.Max(target.Value[1], target.Value[2]);
            target.Value[1] = 0;
            return;
        }

        if (percent <= chance)
        {
            int spare = target.Value[1] - target.Value[2];
            int gained = spare > 0 ? Math.Max(1, spare * percent / 100) : 0;

            Act.Write(context.For(caster), "$p glows softly.", ActTarget.ToChar, null, target);
            Act.Write(context.For(caster), "$p glows softly.", ActTarget.ToChar, null, target);
            target.Value[2] += gained;
            target.Value[1] = 0;
            return;
        }

        if (percent <= Math.Min(95, 3 * chance / 2))
        {
            SendToCharacter.WriteLine(context.For(caster), "Nothing seems to happen.");

            if (target.Value[1] > 1)
            {
                target.Value[1]--;
            }

            return;
        }

        Act.Write(context.For(caster), "$p glows brightly and explodes!", ActTarget.ToChar, null, target);
        Act.Write(context.For(caster), "$p glows brightly and explodes!", ActTarget.ToRoom, null, target);
        Extract(context.World, caster, target);
    }

    /// <summary>Creates one object from a limbo prototype in the caster's room.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="caster">Character casting.</param>
    /// <param name="vnum">Prototype vnum.</param>
    /// <returns>The new object, or null when this world has no such prototype.</returns>
    private static GameObject? Create(in SpellContext context, Character caster, int vnum)
    {
        if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype || caster.InRoom is not Room room)
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return null;
        }

        GameObject created = GameObject.FromPrototype(prototype);
        context.World.AddGameObject(created);
        created.MoveToRoom(room);
        return created;
    }

    /// <summary>
    /// Substitutes a name into the first <c>%s</c> of a prototype line, the <c>sprintf</c> the
    /// voodoo doll's three strings go through.
    /// </summary>
    /// <param name="template">Prototype text, which may carry one <c>%s</c>.</param>
    /// <param name="name">Name to substitute.</param>
    /// <returns>The text with the name in place, or the template unchanged.</returns>
    private static string Fill(string template, ReadOnlySpan<char> name)
    {
        int at = template.IndexOf("%s", StringComparison.Ordinal);

        return at < 0
            ? template
            : string.Concat(template.AsSpan(0, at), name, template.AsSpan(at + 2));
    }

    /// <summary>Capitalizes the first letter of a span into a new string.</summary>
    /// <param name="text">Text to capitalize.</param>
    /// <returns>The capitalized text.</returns>
    private static string Capitalize(ReadOnlySpan<char> text) => VerbText.Capitalise(text);
}
