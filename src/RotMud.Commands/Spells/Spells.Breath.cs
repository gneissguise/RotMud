// Ported from RoT 1.4 (ROT1_4Src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Magic;

namespace RotMud.Commands.Spells;

/// <summary>
/// The five breath weapons: acid, fire, frost, gas, and lightning.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The damage is the same shape five times: the breather's own hit points and a dice roll at the
/// cast level, combined so that neither can be wasted. What differs is how far the breath
/// reaches. Acid and lightning are aimed at one victim. Fire and frost are cones: the aimed
/// victim takes the roll, everyone else in the room takes half of it, and the room itself loses
/// half again to the elements. Gas is a cloud with no aim at all, so everybody including the
/// breather's allies takes the roll, and the room is soured at full strength.
/// </para>
/// <para>
/// Every breath has a saving throw, and the throw never changes what the code does, only how
/// much it does: a save halves the damage and also halves the level the elemental effect is
/// rolled at, so a saved breath is both weaker and less likely to leave a lasting mark. The
/// splash on a cone is a quarter of the roll rather than a half when it is saved against, and it
/// is thrown at two levels below the breath because a bystander is easier to shrug off than the
/// person it was aimed at.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary>Which breath is being breathed, and so which damage class and effect apply.</summary>
    private enum BreathKind
    {
        Acid,
        Fire,
        Frost,
        Gas,
        Lightning,
    }

    /// <summary>
    /// The numbers behind one breath: the hit points to assume the breather has, where the
    /// hit-point share of the damage lies, and the dice rolled on top of it.
    /// </summary>
    /// <param name="MinimumHitPoints">Floor on the breather's hit points, the <c>UMAX</c>.</param>
    /// <param name="LowDivisor">Divisor for the low end of the hit-point share.</param>
    /// <param name="HighDivisor">
    /// Divisor for the high end, or zero when the source uses a constant instead.
    /// </param>
    /// <param name="HighAbsolute">The constant high end, used when <paramref name="HighDivisor"/> is zero.</param>
    /// <param name="DiceSides">Sides on the level dice.</param>
    private readonly record struct BreathProfile(
        int MinimumHitPoints,
        int LowDivisor,
        int HighDivisor,
        int HighAbsolute,
        int DiceSides);

    private static readonly BreathProfile AcidProfile = new(12, 11, 6, 0, 16);

    private static readonly BreathProfile FireProfile = new(10, 9, 5, 0, 20);

    private static readonly BreathProfile FrostProfile = new(12, 11, 6, 0, 16);

    private static readonly BreathProfile GasProfile = new(16, 15, 0, 8, 12);

    private static readonly BreathProfile LightningProfile = new(10, 9, 5, 0, 20);

    /// <summary>Runs <c>spell_acid_breath</c> from <c>magic.c:4935</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Breather.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void AcidBreath(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        CommandContext messages = context.For(caster);

        Act.Write(messages, "$n spits acid at $N.", ActTarget.ToNotVictim, victim);
        Act.Write(messages, "$n spits a stream of corrosive acid at you.", ActTarget.ToVictim, victim);
        Act.Write(messages, "You spit acid at $N.", ActTarget.ToChar, victim);

        if (victim is null)
        {
            return;
        }

        int damage = BreathDamage(context, caster, level, AcidProfile);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Acid, context.Random))
        {
            BreathEffect(context.For(victim), BreathKind.Acid, level / 2, damage / 4);
            DealDamage(context, caster, victim, damage / 2, skill, DamageClass.Acid);
            return;
        }

        BreathEffect(context.For(victim), BreathKind.Acid, level, damage);
        DealDamage(context, caster, victim, damage, skill, DamageClass.Acid);
    }

    /// <summary>Runs <c>spell_fire_breath</c> from <c>magic.c:4971</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Breather.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void FireBreath(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        CommandContext messages = context.For(caster);

        Act.Write(messages, "$n breathes forth a cone of fire.", ActTarget.ToNotVictim, victim);
        Act.Write(messages, "$n breathes a cone of hot fire over you!", ActTarget.ToVictim, victim);
        Act.Write(messages, "You breath forth a cone of fire.", ActTarget.ToChar);

        BreatheCone(context, skill, level, caster, victim, FireProfile, BreathKind.Fire, DamageClass.Fire);
    }

    /// <summary>Runs <c>spell_frost_breath</c> from <c>magic.c:5034</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Breather.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void FrostBreath(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        CommandContext messages = context.For(caster);

        Act.Write(messages, "$n breathes out a freezing cone of frost!", ActTarget.ToNotVictim, victim);
        Act.Write(messages, "$n breathes a freezing cone of frost over you!", ActTarget.ToVictim, victim);
        Act.Write(messages, "You breath out a cone of frost.", ActTarget.ToChar);

        BreatheCone(context, skill, level, caster, victim, FrostProfile, BreathKind.Frost, DamageClass.Cold);
    }

    /// <summary>Runs <c>spell_gas_breath</c> from <c>magic.c:5098</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Breather.</param>
    /// <param name="victim">Unused: a cloud is not aimed.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The cloud differs from the cones in two ways the source makes easy to miss. It walks the
    /// breather's own room rather than the victim's, so the breather is a candidate for their own
    /// gas; and its mobile-against-mobile test uses <c>==</c> where the cones use <c>!=</c>, so a
    /// cloud spares mobile bystanders that are <em>already</em> fighting each other and catches the
    /// ones that are not. Both are kept as written.
    /// </remarks>
    public static void GasBreath(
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

        Act.Write(messages, "$n breathes out a cloud of poisonous gas!", ActTarget.ToRoom);
        Act.Write(messages, "You breath out a cloud of poisonous gas.", ActTarget.ToChar);

        if (caster.InRoom is not Room room)
        {
            return;
        }

        int damage = BreathDamage(context, caster, level, GasProfile);

        Effects.PoisonOnRoom(messages, room, level, damage);

        foreach (Character? occupant in Occupants(room))
        {
            if (context.Fight.IsSafeSpell(caster, occupant, area: true))
            {
                continue;
            }

            if (occupant.IsNpc
                && caster.IsNpc
                && (ReferenceEquals(caster.Fighting, occupant) || ReferenceEquals(occupant.Fighting, caster)))
            {
                continue;
            }

            if (SpellSave.SavesSpell(level, occupant, DamageClass.Poison, context.Random))
            {
                Effects.PoisonOnCharacter(context.For(occupant), level / 2, damage / 4);
                DealDamage(context, caster, occupant, damage / 2, skill, DamageClass.Poison);
                continue;
            }

            Effects.PoisonOnCharacter(context.For(occupant), level, damage);
            DealDamage(context, caster, occupant, damage, skill, DamageClass.Poison);
        }
    }

    /// <summary>Runs <c>spell_lightning_breath</c> from <c>magic.c:5143</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Breather.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void LightningBreath(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        CommandContext messages = context.For(caster);

        Act.Write(messages, "$n breathes a bolt of lightning at $N.", ActTarget.ToNotVictim, victim);
        Act.Write(messages, "$n breathes a bolt of lightning at you!", ActTarget.ToVictim, victim);
        Act.Write(messages, "You breathe a bolt of lightning at $N.", ActTarget.ToChar, victim);

        if (victim is null)
        {
            return;
        }

        int damage = BreathDamage(context, caster, level, LightningProfile);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Lightning, context.Random))
        {
            BreathEffect(context.For(victim), BreathKind.Lightning, level / 2, damage / 4);
            DealDamage(context, caster, victim, damage / 2, skill, DamageClass.Lightning);
            return;
        }

        BreathEffect(context.For(victim), BreathKind.Lightning, level, damage);
        DealDamage(context, caster, victim, damage, skill, DamageClass.Lightning);
    }

    /// <summary>
    /// The shared body of the two cones: the room takes half, the aimed victim takes the roll,
    /// and everybody else in the room takes half of the roll.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Breather.</param>
    /// <param name="victim">Target the cone was aimed at.</param>
    /// <param name="profile">Damage numbers for this breath.</param>
    /// <param name="kind">Which breath, for the elemental effect.</param>
    /// <param name="damageClass">Damage class for the saving throw.</param>
    /// <remarks>
    /// The source restamps the caster's <c>attacker</c> flag only for the aimed victim, and not
    /// for the splash, so the splash is dealt without that bookkeeping here as well.
    /// </remarks>
    private static void BreatheCone(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        BreathProfile profile,
        BreathKind kind,
        int damageClass)
    {
        if (victim?.InRoom is not Room room)
        {
            return;
        }

        int damage = BreathDamage(context, caster, level, profile);

        BreathRoomEffect(context.For(caster), kind, room, level, damage / 2);

        foreach (Character? occupant in Occupants(room))
        {
            if (context.Fight.IsSafeSpell(caster, occupant, area: true))
            {
                continue;
            }

            if (occupant.IsNpc
                && caster.IsNpc
                && (!ReferenceEquals(caster.Fighting, occupant) || !ReferenceEquals(occupant.Fighting, caster)))
            {
                continue;
            }

            if (ReferenceEquals(occupant, victim))
            {
                if (SpellSave.SavesSpell(level, occupant, damageClass, context.Random))
                {
                    BreathEffect(context.For(occupant), kind, level / 2, damage / 4);
                    DealDamage(context, caster, occupant, damage / 2, skill, damageClass);
                    continue;
                }

                BreathEffect(context.For(occupant), kind, level, damage);
                DealDamage(context, caster, occupant, damage, skill, damageClass);
                continue;
            }

            if (SpellSave.SavesSpell(level - 2, occupant, damageClass, context.Random))
            {
                BreathEffect(context.For(occupant), kind, level / 4, damage / 8);
                context.Fight.DamageOld(caster, occupant, damage / 4, skill, damageClass, true);
                continue;
            }

            BreathEffect(context.For(occupant), kind, level / 2, damage / 4);
            context.Fight.DamageOld(caster, occupant, damage / 2, skill, damageClass, true);
        }
    }

    /// <summary>Builds the damage of one breath from the breather's hit points and the level dice.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="caster">Breather.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="profile">Damage numbers for this breath.</param>
    /// <returns>
    /// The larger of the two ways of combining the shares, so that a hit-point share ten times
    /// the roll is not thrown away and neither is a roll ten times the hit-point share.
    /// </returns>
    private static int BreathDamage(
        in SpellContext context,
        Character caster,
        int level,
        BreathProfile profile)
    {
        int hitPoints = Math.Max(profile.MinimumHitPoints, caster.Vitals.Hit);
        int high = profile.HighDivisor == 0 ? profile.HighAbsolute : hitPoints / profile.HighDivisor;

        int hitPointShare = Roll.Range(context.Random, (hitPoints / profile.LowDivisor) + 1, high);
        int diceShare = new DiceRoll(level, profile.DiceSides).Roll(context.Random);

        return Math.Max(hitPointShare + (diceShare / 10), diceShare + (hitPointShare / 10));
    }

    /// <summary>Applies the elemental effect of one breath to one character.</summary>
    /// <param name="context">State scoped to the victim.</param>
    /// <param name="kind">Which breath.</param>
    /// <param name="level">Level for the effect, already halved on a save by the caller.</param>
    /// <param name="damage">Damage for the effect, already quartered on a save by the caller.</param>
    private static void BreathEffect(in CommandContext context, BreathKind kind, int level, int damage)
    {
        switch (kind)
        {
            case BreathKind.Acid:
                Effects.AcidOnCharacter(context, level, damage);
                break;

            case BreathKind.Fire:
                Effects.FireOnCharacter(context, level, damage);
                break;

            case BreathKind.Frost:
                Effects.ColdOnCharacter(context, level, damage);
                break;

            case BreathKind.Gas:
                Effects.PoisonOnCharacter(context, level, damage);
                break;

            default:
                Effects.ShockOnCharacter(context, level, damage);
                break;
        }
    }

    /// <summary>Applies the elemental effect of one breath to a room's floor.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="kind">Which breath.</param>
    /// <param name="room">Room being breathed on.</param>
    /// <param name="level">Level for the effect.</param>
    /// <param name="damage">Damage for the effect.</param>
    private static void BreathRoomEffect(in CommandContext context, BreathKind kind, Room room, int level, int damage)
    {
        switch (kind)
        {
            case BreathKind.Fire:
                Effects.FireOnRoom(context, room, level, damage);
                break;

            case BreathKind.Frost:
                Effects.ColdOnRoom(context, room, level, damage);
                break;

            case BreathKind.Gas:
                Effects.PoisonOnRoom(context, room, level, damage);
                break;

            default:
                break;
        }
    }

    /// <summary>
    /// Takes a copy of a room's occupant list, because the loop may kill what it is walking.
    /// </summary>
    /// <param name="room">Room to read.</param>
    /// <returns>The occupants in list order.</returns>
    private static List<Character> Occupants(Room room)
    {
        List<Character> people = [];

        for (Character? occupant = room.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            people.Add(occupant);
        }

        return people;
    }
}
