// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Combat;

/// <summary>
/// The combat skills of <c>fight.c</c>: <c>do_bash</c>, <c>do_dirt</c>, <c>do_trip</c>,
/// <c>do_kick</c>, <c>do_disarm</c>, <c>do_backstab</c>, <c>do_circle</c>, <c>do_berserk</c>,
/// <c>do_gouge</c>, <c>do_feed</c>, and <c>do_rescue</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each verb is a chain of refusals in a fixed order and then one percentage roll against a
/// chance the source builds out of size, weight, dexterity, speed, level, and terrain. The
/// order is the contract: a bash at a target already on the ground, a trip under a flying
/// victim, and a disarm at an unarmed opponent each stop at a different point, and the guards
/// that write a line must run before the guards that write nothing.
/// </para>
/// </remarks>
public sealed partial class Fight
{
    /// <summary>Runs <c>do_bash</c> from <c>fight.c:3663</c>.</summary>
    /// <param name="actor">Character performing the bash.</param>
    /// <param name="argument">Target keyword list, or empty to use the current opponent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// A landing bash knocks the victim down and dazes them for three rounds, and a fighter
    /// with the stun skill may leave them unable to stand for one or two rounds on top of it.
    /// A missed bash puts the attacker on the floor instead, with the longer lag that costs.
    /// </remarks>
    public void Bash(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        CommandContext context = ContextFor(actor);
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);
        int chance = CombatMath.SkillPercent(actor, CombatSkills.Bash);

        if (chance == 0
            || (actor.IsNpc && (actor.Offense & OffenseFlags.Bash) == 0)
            || (!actor.IsNpc && actor.Level < SkillTable.LevelOf(CombatSkills.Bash, actor.Class)))
        {
            SendToCharacter.WriteLine(context, "Bashing? What's that?");
            return;
        }

        if (!TryResolveTarget(context, actor, name, out Character? victim))
        {
            return;
        }

        if (victim!.Position < Positions.Fighting)
        {
            Act.Write(context, "You'll have to let $M get back up first.", ActTarget.ToChar, victim);
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "You try to bash your brains out, but fail.");
            return;
        }

        if (IsSafe(actor, victim) || RefuseKillStealing(context, actor, victim))
        {
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(actor.Master, victim))
        {
            Act.Write(context, "But $N is your friend!", ActTarget.ToChar, victim);
            return;
        }

        if (RefuseStunned(context, actor))
        {
            return;
        }

        if (!Visibility.CanSee(actor, victim, _world))
        {
            SendToCharacter.WriteLine(context, "You get a running start, and slam right into a wall.");
            return;
        }

        MarkAttacker(actor, victim);

        chance += actor.CarryWeight / 250;
        chance -= victim.CarryWeight / 200;
        chance += actor.Size < victim.Size
            ? (actor.Size - victim.Size) * 15
            : (actor.Size - victim.Size) * 10;

        chance += actor.GetCurrentStat(Stats.Strength);
        chance -= victim.GetCurrentStat(Stats.Dexterity) * 4 / 3;
        chance -= CombatMath.ArmorRating(victim, CombatMath.ArmorSlotFor(DamageClass.Bash)) / 25;

        if (IsFast(actor))
        {
            chance += 10;
        }

        if (IsFast(victim))
        {
            chance -= 30;
        }

        chance += actor.Level - victim.Level;

        int dodge = CombatMath.SkillPercent(victim, CombatSkills.Dodge);

        if (!victim.IsNpc && chance < dodge)
        {
            chance -= 3 * (dodge - chance);
        }

        int beats = SkillTable.BeatsOf(CombatSkills.Bash);

        if (Roll.Percent(_random) < chance)
        {
            Act.Write(
                context,
                "{i$n sends you sprawling with a powerful bash!{x",
                ActTarget.ToVictim,
                victim);
            Act.Write(context, "{hYou slam into $N, and send $M flying!{x", ActTarget.ToChar, victim);
            Act.Write(
                context,
                "{k$n sends $N sprawling with a powerful bash.{x",
                ActTarget.ToNotVictim,
                victim);

            SkillImprove.Check(context, actor, CombatSkills.Bash, true, SkillMultiplier);

            DazeState(victim, 3 * PulseViolence);
            WaitState(actor, beats);
            victim.Position = Positions.Resting;

            Damage(
                actor,
                victim,
                Roll.Range(_random, 2, 2 + (2 * actor.Size) + (chance / 20)),
                CombatSkills.Bash,
                DamageClass.Bash,
                false);

            int stunChance = CombatMath.SkillPercent(actor, CombatSkills.Stun) / 5;

            if (Roll.Percent(_random) < stunChance)
            {
                stunChance = CombatMath.SkillPercent(actor, CombatSkills.Stun) / 5;
                victim.Vitals.Stun = Roll.Percent(_random) < stunChance ? 2 : 1;

                Act.Write(
                    context,
                    "{iYou are stunned, and have trouble getting back up!{x",
                    ActTarget.ToVictim,
                    victim);
                Act.Write(context, "{h$N is stunned by your bash!{x", ActTarget.ToChar, victim);
                Act.Write(
                    context,
                    "{k$N is having trouble getting back up.{x",
                    ActTarget.ToNotVictim,
                    victim);

                SkillImprove.Check(context, actor, CombatSkills.Stun, true, SkillMultiplier);
            }

            return;
        }

        Damage(actor, victim, 0, CombatSkills.Bash, DamageClass.Bash, false);
        Act.Write(context, "{hYou fall flat on your face!{x", ActTarget.ToChar, victim);
        Act.Write(context, "{k$n falls flat on $s face.{x", ActTarget.ToNotVictim, victim);
        Act.Write(
            context,
            "{iYou evade $n's bash, causing $m to fall flat on $s face.{x",
            ActTarget.ToVictim,
            victim);

        SkillImprove.Check(context, actor, CombatSkills.Bash, false, SkillMultiplier);

        actor.Position = Positions.Resting;
        WaitState(actor, beats * 3 / 2);
    }

    /// <summary>Runs <c>do_dirt</c> from <c>fight.c:3829</c>.</summary>
    /// <param name="actor">Character kicking the dirt.</param>
    /// <param name="argument">Target keyword list, or empty to use the current opponent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// Terrain decides most of it: water and air leave nothing to kick, a desert and open
    /// field help, and a city or an interior gets in the way. A hit blinds the victim with a
    /// zero duration affect, so it lasts until something strips it.
    /// </remarks>
    public void Dirt(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        CommandContext context = ContextFor(actor);
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);
        int chance = CombatMath.SkillPercent(actor, CombatSkills.Dirt);

        if (chance == 0
            || (actor.IsNpc && (actor.Offense & OffenseFlags.KickDirt) == 0)
            || (!actor.IsNpc && actor.Level < SkillTable.LevelOf(CombatSkills.Dirt, actor.Class)))
        {
            SendToCharacter.WriteLine(context, "{hYou get your feet dirty.{x");
            return;
        }

        if (!TryResolveTarget(context, actor, name, out Character? victim, includeSelf: true))
        {
            return;
        }

        if ((victim!.AffectedBy & AffectedBy.Blind) != 0)
        {
            Act.Write(context, "{h$E's already been blinded.{x", ActTarget.ToChar, victim);
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "Very funny.");
            return;
        }

        if (IsSafe(actor, victim) || RefuseKillStealing(context, actor, victim))
        {
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(actor.Master, victim))
        {
            Act.Write(context, "But $N is such a good friend!", ActTarget.ToChar, victim);
            return;
        }

        if (RefuseStunned(context, actor))
        {
            return;
        }

        MarkAttacker(actor, victim);

        chance += actor.GetCurrentStat(Stats.Dexterity);
        chance -= 2 * victim.GetCurrentStat(Stats.Dexterity);

        if (IsFast(actor))
        {
            chance += 10;
        }

        if (IsFast(victim))
        {
            chance -= 25;
        }

        chance += (actor.Level - victim.Level) * 2;

        // The source nudges every multiple of five by one so a real chance never reads as
        // the "no dirt here" zero.
        if (chance % 5 == 0)
        {
            chance++;
        }

        switch (actor.InRoom?.Prototype.SectorType)
        {
            case Sectors.Inside:
                chance -= 20;
                break;

            case Sectors.City:
                chance -= 10;
                break;

            case Sectors.Field:
                chance += 5;
                break;

            case Sectors.Mountain:
                chance -= 10;
                break;

            case Sectors.WaterSwim:
            case Sectors.WaterNoSwim:
            case Sectors.Air:
                chance = 0;
                break;

            case Sectors.Desert:
                chance += 10;
                break;

            default:
                break;
        }

        if (chance == 0)
        {
            SendToCharacter.WriteLine(context, "{hThere isn't any dirt to kick.{x");
            return;
        }

        int beats = SkillTable.BeatsOf(CombatSkills.Dirt);

        if (Roll.Percent(_random) < chance)
        {
            // The room line names the victim, not the kicker, which is why it is written
            // from the victim's own context.
            Act.Write(
                ContextFor(victim),
                "{k$n is blinded by the dirt in $s eyes!{x",
                ActTarget.ToRoom);

            Act.Write(
                context,
                "{i$n kicks dirt in your eyes!{x",
                ActTarget.ToVictim,
                victim);

            Damage(actor, victim, Roll.Range(_random, 2, 5), CombatSkills.Dirt, DamageClass.None, false);
            SendToCharacter.WriteLine(context, victim, "{DYou can't see a thing!{x");
            SkillImprove.Check(context, actor, CombatSkills.Dirt, true, DirtMultiplier);
            WaitState(actor, beats);

            AffectEngine.Add(victim, new Affect
            {
                Where = AffectWhere.Affects,
                Type = CombatSkills.Dirt,
                Level = actor.Level,
                Duration = 0,
                Location = ApplyLocations.HitRoll,
                Modifier = -4,
                BitVector = (ulong)AffectedBy.Blind,
            });

            return;
        }

        Damage(actor, victim, 0, CombatSkills.Dirt, DamageClass.None, true);
        SkillImprove.Check(context, actor, CombatSkills.Dirt, false, DirtMultiplier);
        WaitState(actor, beats);
    }

    /// <summary>Runs <c>do_trip</c> from <c>fight.c:4098</c>.</summary>
    /// <param name="actor">Character doing the tripping.</param>
    /// <param name="argument">Target keyword list, or empty to use the current opponent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    public void Trip(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        CommandContext context = ContextFor(actor);
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);
        int chance = CombatMath.SkillPercent(actor, CombatSkills.Trip);

        if (chance == 0
            || (actor.IsNpc && (actor.Offense & OffenseFlags.Trip) == 0)
            || (!actor.IsNpc && actor.Level < SkillTable.LevelOf(CombatSkills.Trip, actor.Class)))
        {
            SendToCharacter.WriteLine(context, "Tripping?  What's that?");
            return;
        }

        if (!TryResolveTarget(context, actor, name, out Character? resolved, includeSelf: true))
        {
            return;
        }

        Character target = resolved!;

        if (IsSafe(actor, target) || RefuseKillStealing(context, actor, target))
        {
            return;
        }

        if (RefuseStunned(context, actor))
        {
            return;
        }

        if ((target.AffectedBy & AffectedBy.Flying) != 0)
        {
            Act.Write(context, "{h$S feet aren't on the ground.{x", ActTarget.ToChar, target);
            return;
        }

        if (target.Position < Positions.Fighting)
        {
            Act.Write(context, "{h$N is already down.{c", ActTarget.ToChar, target);
            return;
        }

        int beats = SkillTable.BeatsOf(CombatSkills.Trip);

        if (ReferenceEquals(target, actor))
        {
            SendToCharacter.WriteLine(context, "{hYou fall flat on your face!{x");
            WaitState(actor, 2 * beats);
            Act.Write(context, "{k$n trips over $s own feet!{x", ActTarget.ToRoom);
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(actor.Master, target))
        {
            Act.Write(context, "$N is your beloved master.", ActTarget.ToChar, target);
            return;
        }

        MarkAttacker(actor, target);

        if (actor.Size < target.Size)
        {
            chance += (actor.Size - target.Size) * 10;
        }

        chance += actor.GetCurrentStat(Stats.Dexterity);
        chance -= target.GetCurrentStat(Stats.Dexterity) * 3 / 2;

        if (IsFast(actor))
        {
            chance += 10;
        }

        if (IsFast(target))
        {
            chance -= 20;
        }

        chance += (actor.Level - target.Level) * 2;

        if (Roll.Percent(_random) < chance)
        {
            Act.Write(context, "{i$n trips you and you go down!{x", ActTarget.ToVictim, target);
            Act.Write(context, "{hYou trip $N and $N goes down!{x", ActTarget.ToChar, target);
            Act.Write(
                context,
                "{k$n trips $N, sending $M to the ground.{x",
                ActTarget.ToNotVictim,
                target);

            SkillImprove.Check(context, actor, CombatSkills.Trip, true, SkillMultiplier);

            DazeState(target, 2 * PulseViolence);
            WaitState(actor, beats);
            target.Position = Positions.Resting;

            Damage(
                actor,
                target,
                Roll.Range(_random, 2, 2 + (2 * target.Size)),
                CombatSkills.Trip,
                DamageClass.Bash,
                true);

            return;
        }

        Damage(actor, target, 0, CombatSkills.Trip, DamageClass.Bash, true);
        WaitState(actor, beats * 2 / 3);
        SkillImprove.Check(context, actor, CombatSkills.Trip, false, SkillMultiplier);
    }

    /// <summary>Runs <c>do_kick</c> from <c>fight.c:4765</c>.</summary>
    /// <param name="actor">Character kicking.</param>
    /// <param name="argument">Ignored; the source always kicks the current opponent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    public void Kick(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        _ = argument;

        CommandContext context = ContextFor(actor);

        if (!actor.IsNpc && actor.Level < SkillTable.LevelOf(CombatSkills.Kick, actor.Class))
        {
            SendToCharacter.WriteLine(context, "You better leave the martial arts to fighters.");
            return;
        }

        if (actor.IsNpc && (actor.Offense & OffenseFlags.Kick) == 0)
        {
            return;
        }

        if (actor.Fighting is not Character victim)
        {
            SendToCharacter.WriteLine(context, "You aren't fighting anyone.");
            return;
        }

        if (RefuseStunned(context, actor))
        {
            return;
        }

        int floor = Roll.Range(_random, 1, actor.Level);
        WaitState(actor, SkillTable.BeatsOf(CombatSkills.Kick));

        if (CombatMath.SkillPercent(actor, CombatSkills.Kick) > Roll.Percent(_random))
        {
            Damage(
                actor,
                victim,
                Roll.Range(_random, floor, (int)(actor.Level * 1.5)),
                CombatSkills.Kick,
                DamageClass.Bash,
                true);

            SkillImprove.Check(context, actor, CombatSkills.Kick, true, SkillMultiplier);
            return;
        }

        Damage(actor, victim, 0, CombatSkills.Kick, DamageClass.Bash, true);
        SkillImprove.Check(context, actor, CombatSkills.Kick, false, SkillMultiplier);
    }

    /// <summary>Runs <c>do_disarm</c> from <c>fight.c:4811</c>.</summary>
    /// <param name="actor">Character doing the disarming.</param>
    /// <param name="argument">Ignored; the source always targets the current opponent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// Three weapon skills decide the chance: the attacker with their own weapon, the victim
    /// with theirs, and the attacker with the victim's. A victim holding the grip skill keeps
    /// the weapon four times in five.
    /// </remarks>
    public void Disarm(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        _ = argument;

        CommandContext context = ContextFor(actor);
        int handToHand = 0;
        int chance = CombatMath.SkillPercent(actor, CombatSkills.Disarm);

        if (chance == 0)
        {
            SendToCharacter.WriteLine(context, "You don't know how to disarm opponents.");
            return;
        }

        if (actor.GetEquipment(WearSlots.Wield) is null
            && ((handToHand = CombatMath.SkillPercent(actor, CombatSkills.HandToHand)) == 0
                || (actor.IsNpc && (actor.Offense & OffenseFlags.Disarm) == 0)))
        {
            SendToCharacter.WriteLine(context, "You must wield a weapon to disarm.");
            return;
        }

        if (actor.Fighting is not Character victim)
        {
            SendToCharacter.WriteLine(context, "You aren't fighting anyone.");
            return;
        }

        if (RefuseStunned(context, actor))
        {
            return;
        }

        if (victim.GetEquipment(WearSlots.Wield) is not GameObject weapon)
        {
            SendToCharacter.WriteLine(context, "{hYour opponent is not wielding a weapon.{x");
            return;
        }

        int chanceWeapon = CombatMath.WeaponSkillPercent(actor);
        int victimWeapon = CombatMath.WeaponSkillPercent(victim);
        int chVictimWeapon = CombatMath.WeaponSkillPercent(actor, CombatMath.WeaponSkillSlot(victim));

        chance = actor.GetEquipment(WearSlots.Wield) is null
            ? chance * handToHand / 150
            : chance * chanceWeapon / 100;

        chance += ((chVictimWeapon / 2) - victimWeapon) / 2;
        chance += actor.GetCurrentStat(Stats.Dexterity);
        chance -= 2 * victim.GetCurrentStat(Stats.Strength);
        chance += (actor.Level - victim.Level) * 2;
        chance /= 2;

        int beats = SkillTable.BeatsOf(CombatSkills.Disarm);

        if (Roll.Percent(_random) < chance)
        {
            int grip = CombatMath.SkillPercent(victim, CombatSkills.Grip);

            if (grip == 0
                || (!victim.IsNpc && victim.Level < SkillTable.LevelOf(CombatSkills.Grip, victim.Class)))
            {
                WaitState(actor, beats);
                DisarmWeapon(actor, victim, weapon);
                SkillImprove.Check(context, actor, CombatSkills.Disarm, true, SkillMultiplier);
                return;
            }

            if (Roll.Percent(_random) > grip / 5 * 4)
            {
                WaitState(actor, beats);
                DisarmWeapon(actor, victim, weapon);
                SkillImprove.Check(context, actor, CombatSkills.Disarm, true, SkillMultiplier);
                SkillImprove.Check(ContextFor(victim), victim, CombatSkills.Grip, false, SkillMultiplier);
                return;
            }

            SkillImprove.Check(ContextFor(victim), victim, CombatSkills.Grip, true, SkillMultiplier);
        }

        WaitState(actor, beats);
        Act.Write(context, "{hYou fail to disarm $N.{x", ActTarget.ToChar, victim);
        Act.Write(context, "{i$n tries to disarm you, but fails.{x", ActTarget.ToVictim, victim);
        Act.Write(
            context,
            "{k$n tries to disarm $N, but fails.{x",
            ActTarget.ToNotVictim,
            victim);

        SkillImprove.Check(context, actor, CombatSkills.Disarm, false, SkillMultiplier);
    }

    /// <summary>Runs <c>do_backstab</c> from <c>fight.c:4416</c>.</summary>
    /// <param name="actor">Character stabbing.</param>
    /// <param name="argument">Target keyword list.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// A backstab only works out of combat, so it is the opening blow of a fight. The
    /// <c>gsn_backstab</c> damage type is what makes <c>one_hit</c> treat the blow as an
    /// aimed strike and what stops <c>multi_hit</c> from adding the extra attacks after it.
    /// </remarks>
    public void Backstab(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        CommandContext context = ContextFor(actor);
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Backstab whom?");
            return;
        }

        if (actor.Fighting is not null)
        {
            SendToCharacter.WriteLine(context, "{hYou're facing the wrong end.{x");
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, actor.InRoom, name);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "How can you sneak up on yourself?");
            return;
        }

        if (IsSafe(actor, victim) || RefuseKillStealing(context, actor, victim))
        {
            return;
        }

        if (actor.GetEquipment(WearSlots.Wield) is null)
        {
            SendToCharacter.WriteLine(context, "{hYou need to wield a primary weapon to backstab.{x");
            return;
        }

        if (victim.Vitals.Hit < victim.Vitals.MaxHit / 3)
        {
            Act.Write(
                context,
                "$N is hurt and suspicious ... you can't sneak up.",
                ActTarget.ToChar,
                victim);

            return;
        }

        MarkAttacker(actor, victim);

        WaitState(actor, SkillTable.BeatsOf(CombatSkills.Backstab));

        int skill = CombatMath.SkillPercent(actor, CombatSkills.Backstab);

        if (Roll.Percent(_random) < skill || (skill >= 2 && !victim.IsAwake))
        {
            SkillImprove.Check(context, actor, CombatSkills.Backstab, true, SkillMultiplier);
            MultiHit(actor, victim, CombatSkills.Backstab);
            return;
        }

        SkillImprove.Check(context, actor, CombatSkills.Backstab, false, SkillMultiplier);
        Damage(actor, victim, 0, CombatSkills.Backstab, DamageClass.None, true);
    }

    /// <summary>Runs <c>do_circle</c> from <c>fight.c:4496</c>.</summary>
    /// <param name="actor">Character circling.</param>
    /// <param name="argument">Ignored; the source always targets the current opponent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    public void Circle(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        _ = argument;

        CommandContext context = ContextFor(actor);

        if (CombatMath.SkillPercent(actor, CombatSkills.Circle) == 0
            || (!actor.IsNpc && actor.Level < SkillTable.LevelOf(CombatSkills.Circle, actor.Class)))
        {
            SendToCharacter.WriteLine(context, "Circle? What's that?");
            return;
        }

        if (actor.Fighting is not Character victim)
        {
            SendToCharacter.WriteLine(context, "You aren't fighting anyone.");
            return;
        }

        if (actor.GetEquipment(WearSlots.Wield) is null)
        {
            SendToCharacter.WriteLine(context, "You need to wield a primary weapon to circle.");
            return;
        }

        if (victim.Vitals.Hit < victim.Vitals.MaxHit / 6)
        {
            Act.Write(
                context,
                "$N is hurt and suspicious ... you can't sneak around.",
                ActTarget.ToChar,
                victim);

            return;
        }

        if (RefuseStunned(context, actor))
        {
            return;
        }

        if (!Visibility.CanSee(actor, victim, _world))
        {
            SendToCharacter.WriteLine(context, "You stumble blindly into a wall.");
            return;
        }

        WaitState(actor, SkillTable.BeatsOf(CombatSkills.Circle));

        int skill = CombatMath.SkillPercent(actor, CombatSkills.Circle);

        if (Roll.Percent(_random) < skill || (skill >= 2 && !victim.IsAwake))
        {
            Act.Write(context, "{i$n circles around behind you.{x", ActTarget.ToVictim, victim);
            Act.Write(context, "{hYou circle around $N.{x", ActTarget.ToChar, victim);
            Act.Write(
                context,
                "{k$n circles around behind $N.{x",
                ActTarget.ToNotVictim,
                victim);

            SkillImprove.Check(context, actor, CombatSkills.Circle, true, SkillMultiplier);
            MultiHit(actor, victim, CombatSkills.Circle);
            return;
        }

        SkillImprove.Check(context, actor, CombatSkills.Circle, false, SkillMultiplier);
        Act.Write(context, "{i$n tries to circle around you.{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{h$N circles with you.{x", ActTarget.ToChar, victim);
        Act.Write(context, "{k$n tries to circle around $N.{x", ActTarget.ToNotVictim, victim);
        Damage(actor, victim, 0, CombatSkills.Circle, DamageClass.None, true);
    }

    /// <summary>Runs <c>do_berserk</c> from <c>fight.c:3294</c>.</summary>
    /// <param name="actor">Character going berserk.</param>
    /// <param name="argument">Ignored; the source takes no target.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// Berserk costs fifty mana and half the character's movement for hit roll, damage roll,
    /// and a worse armour class. Hit points below half help the roll and hit points above
    /// half hurt it, so the skill is easiest when the character is losing.
    /// </remarks>
    public void Berserk(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        _ = argument;

        CommandContext context = ContextFor(actor);
        int chance = CombatMath.SkillPercent(actor, CombatSkills.Berserk);

        if (chance == 0
            || (actor.IsNpc && (actor.Offense & OffenseFlags.Berserk) == 0)
            || (!actor.IsNpc && actor.Level < SkillTable.LevelOf(CombatSkills.Berserk, actor.Class)))
        {
            SendToCharacter.WriteLine(context, "{hYou turn {rred{h in the face, but nothing happens.{x");
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Berserk) != 0
            || AffectEngine.IsAffected(actor, CombatSkills.Berserk)
            || AffectEngine.IsAffected(actor, CombatSkills.Frenzy))
        {
            SendToCharacter.WriteLine(context, "{hYou get a little madder.{x");
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Calm) != 0)
        {
            SendToCharacter.WriteLine(context, "{hYou're feeling to mellow to berserk.{x");
            return;
        }

        if (actor.Vitals.Mana < 50)
        {
            SendToCharacter.WriteLine(context, "{hYou can't get up enough energy.{x");
            return;
        }

        if (actor.Position == Positions.Fighting)
        {
            chance += 10;
        }

        int hitPercent = 100 * actor.Vitals.Hit / actor.Vitals.MaxHit;
        chance += 25 - (hitPercent / 2);

        if (Roll.Percent(_random) < chance)
        {
            WaitState(actor, PulseViolence);
            actor.Vitals.Mana -= 50;
            actor.Vitals.Move /= 2;
            actor.Vitals.Hit = (short)Math.Min(actor.Vitals.Hit + (actor.Level * 2), actor.Vitals.MaxHit);

            SendToCharacter.WriteLine(context, "{hYour pulse races as you are consumed by {rrage!{x");
            Act.Write(context, "{k$n gets a {cw{gi{rl{yd{k look in $s eyes.{x", ActTarget.ToRoom);
            SkillImprove.Check(context, actor, CombatSkills.Berserk, true, BerserkMultiplier);

            int modifier = Math.Max(1, actor.Level / 5);
            int duration = Roll.Fuzzy(_random, actor.Level / 8);

            AffectEngine.Add(actor, new Affect
            {
                Where = AffectWhere.Affects,
                Type = CombatSkills.Berserk,
                Level = actor.Level,
                Duration = duration,
                Location = ApplyLocations.HitRoll,
                Modifier = modifier,
                BitVector = (ulong)AffectedBy.Berserk,
            });

            AffectEngine.Add(actor, new Affect
            {
                Where = AffectWhere.Affects,
                Type = CombatSkills.Berserk,
                Level = actor.Level,
                Duration = duration,
                Location = ApplyLocations.DamRoll,
                Modifier = modifier,
                BitVector = (ulong)AffectedBy.Berserk,
            });

            AffectEngine.Add(actor, new Affect
            {
                Where = AffectWhere.Affects,
                Type = CombatSkills.Berserk,
                Level = actor.Level,
                Duration = duration,
                Location = ApplyLocations.ArmorClass,
                Modifier = Math.Max(10, 10 * (actor.Level / 5)),
                BitVector = (ulong)AffectedBy.Berserk,
            });

            return;
        }

        WaitState(actor, 3 * PulseViolence);
        actor.Vitals.Mana -= 25;
        actor.Vitals.Move /= 2;
        SendToCharacter.WriteLine(context, "{hYour pulse speeds up, but nothing happens.{x");
        SkillImprove.Check(context, actor, CombatSkills.Berserk, false, BerserkMultiplier);
    }

    /// <summary>Runs <c>do_gouge</c> from <c>fight.c:3975</c>.</summary>
    /// <param name="actor">Character doing the gouging.</param>
    /// <param name="argument">Target keyword list, or empty to use the current opponent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// The blind twin of <c>dirt</c> with none of the terrain: dexterity and speed decide it,
    /// and a hit costs a hit roll of four for as long as nothing strips the affect. It works
    /// on anybody already blinded, so it refuses rather than stacking a second copy.
    /// </remarks>
    public void Gouge(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        CommandContext context = ContextFor(actor);
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);
        int chance = CombatMath.SkillPercent(actor, CombatSkills.Gouge);

        if (chance == 0
            || (!actor.IsNpc && actor.Level < SkillTable.LevelOf(CombatSkills.Gouge, actor.Class)))
        {
            SendToCharacter.WriteLine(context, "Gouge?  What's that?{x");
            return;
        }

        Character? victim;

        if (name.IsEmpty)
        {
            victim = actor.Fighting;

            if (victim is null)
            {
                SendToCharacter.WriteLine(context, "But you aren't in combat!");
                return;
            }
        }
        else if ((victim = FindTarget(context, actor, name, includeSelf: true)) is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if ((victim.AffectedBy & AffectedBy.Blind) != 0)
        {
            Act.Write(context, "{h$E's already been blinded.{x", ActTarget.ToChar, victim);
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "Very funny.");
            return;
        }

        if (IsSafe(actor, victim) || RefuseKillStealing(context, actor, victim))
        {
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0 && ReferenceEquals(actor.Master, victim))
        {
            Act.Write(context, "But $N is such a good friend!", ActTarget.ToChar, victim);
            return;
        }

        if (RefuseStunned(context, actor))
        {
            return;
        }

        MarkAttacker(actor, victim);

        chance += actor.GetCurrentStat(Stats.Dexterity);
        chance -= 2 * victim.GetCurrentStat(Stats.Dexterity);

        if (IsFast(actor))
        {
            chance += 10;
        }

        if (IsFast(victim))
        {
            chance -= 25;
        }

        chance += (actor.Level - victim.Level) * 2;

        // The same nudge dirt uses, so a real chance never reads as the refusal zero.
        if (chance % 5 == 0)
        {
            chance++;
        }

        int beats = SkillTable.BeatsOf(CombatSkills.Gouge);

        if (Roll.Percent(_random) < chance)
        {
            // The room line is anchored on the victim, because it names the victim.
            Act.Write(
                ContextFor(victim),
                "{k$n is blinded by a poke in the eyes!{x",
                ActTarget.ToRoom);

            Act.Write(context, "{i$n gouges at your eyes!{x", ActTarget.ToVictim, victim);
            Damage(actor, victim, Roll.Range(_random, 2, 5), CombatSkills.Gouge, DamageClass.None, false);
            SendToCharacter.WriteLine(context, victim, "{DYou see nothing but stars!{x");
            SkillImprove.Check(context, actor, CombatSkills.Gouge, true, GougeMultiplier);
            WaitState(actor, beats);

            AffectEngine.Add(victim, new Affect
            {
                Where = AffectWhere.Affects,
                Type = CombatSkills.Gouge,
                Level = actor.Level,
                Duration = 0,
                Location = ApplyLocations.HitRoll,
                Modifier = -4,
                BitVector = (ulong)AffectedBy.Blind,
            });

            return;
        }

        Damage(actor, victim, 0, CombatSkills.Gouge, DamageClass.None, true);
        SkillImprove.Check(context, actor, CombatSkills.Gouge, false, GougeMultiplier);
        WaitState(actor, beats);
    }

    /// <summary>Runs <c>do_feed</c> from <c>fight.c:4562</c>.</summary>
    /// <param name="actor">Character biting.</param>
    /// <param name="argument">Ignored; the source only ever bites the current opponent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// A quarter of the skill, or a sleeping victim once the skill is worth two percent, and
    /// the damage is negative energy between a third and two thirds of the two levels. A
    /// victim already below a sixth of their hit points is too wary to be reached at all.
    /// </remarks>
    public void Feed(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);
        _ = argument;

        CommandContext context = ContextFor(actor);
        int chance = CombatMath.SkillPercent(actor, CombatSkills.Feed);

        if (chance == 0
            || (!actor.IsNpc && actor.Level < SkillTable.LevelOf(CombatSkills.Feed, actor.Class)))
        {
            SendToCharacter.WriteLine(context, "Feed? What's that?");
            return;
        }

        if (actor.Fighting is not Character victim)
        {
            SendToCharacter.WriteLine(context, "You aren't fighting anyone.");
            return;
        }

        if (victim.Vitals.Hit < victim.Vitals.MaxHit / 6)
        {
            Act.Write(
                context,
                "$N is hurt and suspicious ... you can't get close enough.",
                ActTarget.ToChar,
                victim);
            return;
        }

        if (RefuseStunned(context, actor))
        {
            return;
        }

        WaitState(actor, SkillTable.BeatsOf(CombatSkills.Feed));

        bool caught = Roll.Percent(_random) < chance / 3
            || (chance >= 2 && victim.Position <= Positions.Sleeping);

        if (caught)
        {
            SkillImprove.Check(context, actor, CombatSkills.Feed, true, SkillMultiplier);

            Act.Write(context, "{i$n bites you.{x", ActTarget.ToVictim, victim);
            Act.Write(context, "{hYou bite $N.{x", ActTarget.ToChar, victim);
            Act.Write(context, "{k$n bites $N.{x", ActTarget.ToNotVictim, victim);

            int baseDamage = ((actor.Level / 2) + (victim.Level / 2)) / 3;
            Damage(
                actor,
                victim,
                Roll.Range(_random, baseDamage, baseDamage * 2),
                CombatSkills.Feed,
                DamageClass.Negative,
                true);

            return;
        }

        SkillImprove.Check(context, actor, CombatSkills.Feed, false, SkillMultiplier);

        Act.Write(context, "{i$n tries to bite you, but hits only air.{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{hYou chomp a mouthfull of air.{x", ActTarget.ToChar, victim);
        Act.Write(context, "{k$n tries to bite $N.{x", ActTarget.ToNotVictim, victim);
        Damage(actor, victim, 0, CombatSkills.Feed, DamageClass.Negative, true);
    }

    /// <summary>Runs <c>do_rescue</c> from <c>fight.c:4693</c>.</summary>
    /// <param name="actor">Character doing the rescuing.</param>
    /// <param name="argument">Name of the character to pull out of a fight.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// A success does not add a blow: it moves the fight. Both sides of the victim's bout are
    /// released and the rescuer is put into the attacker's place, which is what makes the
    /// attack that was aimed at the victim land on the rescuer instead.
    /// </remarks>
    public void Rescue(Character actor, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(actor);

        CommandContext context = ContextFor(actor);
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Rescue whom?");
            return;
        }

        if (FindTarget(context, actor, name, includeSelf: true) is not Character victim)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "What about {Yfleeing{x instead?");
            return;
        }

        if (!actor.IsNpc && victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, "Doesn't need your help!");
            return;
        }

        if (ReferenceEquals(actor.Fighting, victim))
        {
            SendToCharacter.WriteLine(context, "Too late.");
            return;
        }

        if (victim.Fighting is not Character attacker)
        {
            SendToCharacter.WriteLine(context, "That person is not fighting right now.");
            return;
        }

        if (attacker.IsNpc && !CombatMath.IsSameGroup(actor, victim))
        {
            SendToCharacter.WriteLine(context, "Kill stealing is not permitted.");
            return;
        }

        int chance = CombatMath.SkillPercent(actor, CombatSkills.Rescue);

        WaitState(actor, SkillTable.BeatsOf(CombatSkills.Rescue));

        if (Roll.Percent(_random) > chance)
        {
            SendToCharacter.WriteLine(context, "You fail the rescue.");
            SkillImprove.Check(context, actor, CombatSkills.Rescue, false, SkillMultiplier);
            return;
        }

        Act.Write(context, "{yYou rescue $N!{x", ActTarget.ToChar, victim);
        Act.Write(context, "{y$n rescues you!{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{y$n rescues $N!{x", ActTarget.ToNotVictim, victim);
        SkillImprove.Check(context, actor, CombatSkills.Rescue, true, SkillMultiplier);

        StopFighting(attacker, false);
        StopFighting(victim, false);

        SetFighting(actor, attacker);
        SetFighting(attacker, actor);
    }

    /// <summary>
    /// Resolves a skill's target: the current opponent when no name is given, otherwise a
    /// character in the room, the <c>do_bash</c> argument half.
    /// </summary>
    /// <param name="context">Command context of the attacker.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="name">Target keyword list, possibly empty.</param>
    /// <param name="victim">Resolved target, or null when the verb should stop.</param>
    /// <param name="includeSelf">
    /// Whether a name matching the speaker resolves to the speaker. The C <c>get_char_room</c>
    /// does, and the verbs that carry a self-target guard need that answer to be reachable;
    /// <c>RoomSearch</c> skips the speaker so that a misaimed <c>kill</c> cannot land on it.
    /// </param>
    /// <returns>Whether a target was found.</returns>
    private static bool TryResolveTarget(
        in CommandContext context,
        Character actor,
        ReadOnlySpan<char> name,
        out Character? victim,
        bool includeSelf = false)
    {
        if (name.IsEmpty)
        {
            victim = actor.Fighting;

            if (victim is null)
            {
                SendToCharacter.WriteLine(context, "But you aren't fighting anyone!");
                return false;
            }

            return true;
        }

        victim = FindTarget(context, actor, name, includeSelf);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Finds a character the speaker can see in their room, optionally including the speaker.
    /// </summary>
    /// <param name="context">Command context of the speaker.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="name">Target keyword list.</param>
    /// <param name="includeSelf">
    /// Whether a name matching the speaker resolves to the speaker. The C
    /// <c>get_char_room</c> returns the speaker, and the verbs that carry a self-target guard
    /// need that answer to be reachable; <c>RoomSearch</c> skips the speaker so that a
    /// misaimed <c>kill</c> cannot land on it.
    /// </param>
    /// <returns>The character, or null when nobody matches.</returns>
    private static Character? FindTarget(
        in CommandContext context,
        Character actor,
        ReadOnlySpan<char> name,
        bool includeSelf) =>
        includeSelf && KeywordResolver.IsName(name, actor.Name)
            ? actor
            : RoomSearch.FindCharacter(context, actor.InRoom, name);

    /// <summary>Refuses a skill aimed at a mobile another group is already fighting.</summary>
    /// <param name="context">Command context of the attacker.</param>
    /// <param name="actor">Attacker.</param>
    /// <param name="victim">Intended victim.</param>
    /// <returns>Whether the skill was refused.</returns>
    private static bool RefuseKillStealing(in CommandContext context, Character actor, Character victim)
    {
        if (!victim.IsNpc
            || victim.Fighting is null
            || CombatMath.IsSameGroup(actor, victim.Fighting))
        {
            return false;
        }

        SendToCharacter.WriteLine(context, "Kill stealing is not permitted.");
        return true;
    }

    /// <summary>Refuses a skill from a character still recovering from a stun.</summary>
    /// <param name="context">Command context of the attacker.</param>
    /// <param name="actor">Attacker.</param>
    /// <returns>Whether the skill was refused.</returns>
    private static bool RefuseStunned(in CommandContext context, Character actor)
    {
        if (actor.Vitals.Stun <= 0)
        {
            return false;
        }

        SendToCharacter.WriteLine(context, "You're still a little woozy.");
        return true;
    }

    /// <summary>Whether a character has the fast flag or the haste affect.</summary>
    /// <param name="character">Character to test.</param>
    /// <returns><see langword="true"/> when the character is unusually quick.</returns>
    private static bool IsFast(Character character) =>
        (character.Offense & OffenseFlags.Fast) != 0
        || (character.AffectedBy & AffectedBy.Haste) != 0;

    /// <summary>Sets a character's combat lag, the <c>WAIT_STATE</c> macro.</summary>
    /// <param name="actor">Character to slow.</param>
    /// <param name="pulses">Pulses to wait, never lowering a longer wait already running.</param>
    private static void WaitState(Character actor, int pulses) => actor.Wait = Math.Max(actor.Wait, pulses);

    /// <summary>Sets a character's daze, the <c>DAZE_STATE</c> macro.</summary>
    /// <param name="actor">Character to daze.</param>
    /// <param name="pulses">Pulses to stay dazed.</param>
    private static void DazeState(Character actor, int pulses) => actor.Daze = Math.Max(actor.Daze, pulses);

    /// <summary>Marks the character that started a player fight, the <c>attacker</c> flag.</summary>
    /// <param name="actor">Attacker.</param>
    /// <param name="victim">Character that started the player fight; never null.</param>
    private static void MarkAttacker(Character actor, Character victim)
    {
        if (actor.Fighting is null && !actor.IsNpc && !victim.IsNpc)
        {
            actor.Attacker = true;
            victim.Attacker = false;
        }
    }

    /// <summary>
    /// Knocks a weapon out of a victim's hand, the <c>disarm</c> helper from
    /// <c>fight.c:4911</c>.
    /// </summary>
    /// <param name="actor">Character doing the disarming.</param>
    /// <param name="victim">Character losing the weapon.</param>
    /// <param name="weapon">The weapon in the victim's wield slot.</param>
    /// <remarks>
    /// A no-remove or inventory weapon stays with the victim rather than hitting the floor.
    /// An unlagged mobile that can see its weapon picks it straight back up, which is what
    /// stops disarm from being a free win against a shopkeeper's guard.
    /// </remarks>
    private void DisarmWeapon(Character actor, Character victim, GameObject weapon)
    {
        CommandContext context = ContextFor(actor);

        if ((weapon.ExtraFlags & ExtraFlags.NoRemove) != 0)
        {
            Act.Write(context, "{j$S weapon won't budge!{x", ActTarget.ToChar, victim);
            Act.Write(
                context,
                "{j$n tries to disarm you, but your weapon won't budge!{x",
                ActTarget.ToVictim,
                victim);
            Act.Write(
                context,
                "{k$n tries to disarm $N, but fails.{x",
                ActTarget.ToNotVictim,
                victim);

            return;
        }

        Act.Write(context, "{j$n DISARMS you and sends your weapon flying!{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{jYou disarm $N!{x", ActTarget.ToChar, victim);
        Act.Write(context, "{k$n disarms $N!{x", ActTarget.ToNotVictim, victim);

        victim.Unwear(weapon);

        if ((weapon.ExtraFlags & (ExtraFlags.NoDrop | ExtraFlags.Inventory)) != 0
            || victim.InRoom is not Room room)
        {
            return;
        }

        weapon.MoveToRoom(room);

        if (victim.IsNpc && victim.Wait == 0 && Visibility.CanSeeObject(victim, weapon))
        {
            Retrieve(victim, weapon);
        }
    }

    /// <summary>
    /// Picks a dropped object back up, the part of <c>get_obj</c> that <c>disarm</c> needs.
    /// </summary>
    /// <param name="character">Character doing the pickup.</param>
    /// <param name="item">Object lying in the room.</param>
    /// <remarks>
    /// The weight and slot checks are in because a mobile that cannot carry the weapon must
    /// leave it on the floor, which is the whole point of disarming one.
    /// </remarks>
    private void Retrieve(Character character, GameObject item)
    {
        if (character.CheckCarry(item) != CarryLimit.None)
        {
            return;
        }

        item.MoveToCharacter(character);

        CommandContext context = ContextFor(character);
        SendToCharacter.Write(context, "You get ");
        SendToCharacter.Write(context, item.ShortDescription);
        SendToCharacter.Write(context, ".\n\r");
        Act.Write(context, "$n gets $p.", ActTarget.ToRoom, item: item);
    }
}
