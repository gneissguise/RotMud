// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobProg;
using RotMud.Commands.Money;
using RotMud.Commands.Progression;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Progression;

namespace RotMud.Commands.Combat;

/// <summary>
/// One combat round: <c>violence_update</c>, <c>multi_hit</c>, <c>one_hit</c>, and the mobile
/// attack ladder.
/// </summary>
/// <remarks>
/// The order of these steps is the behaviour. The class owns only the state the round needs and
/// calls back into <see cref="Fight"/> for the facade and the skill verbs.
/// </remarks>
internal sealed class CombatRound
{
    private readonly Fight _fight;
    private readonly MudWorld _world;
    private readonly Random _random;

    internal CombatRound(Fight fight, MudWorld world, Random random)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(random);

        _fight = fight;
        _world = world;
        _random = random;
    }

    private static readonly int[] MobileAttackRungs =
        [
            CombatSkills.SecondAttack,
        CombatSkills.ThirdAttack,
        CombatSkills.FourthAttack,
        CombatSkills.FifthAttack,
    ];

    /// <summary>Learning multiplier for a successful offhand blow, the source's second argument.</summary>
    private const int DualWieldMultiplier = 1;

    /// <summary>Learning multiplier for a successful second attack.</summary>
    private const int SecondAttackMultiplier = 5;

    /// <summary>Learning multiplier for a successful third attack and beyond.</summary>
    private const int LaterAttackMultiplier = 6;

    /// <summary>Learning multiplier for a hit with a weapon, in <c>one_hit</c>.</summary>
    private const int WeaponHitMultiplier = 5;

    /// <summary>Learning multiplier for a landed enhanced damage roll.</summary>
    private const int EnhancedDamageMultiplier = 6;

    /// <summary>Lowest damage an ice shield returns to whoever struck its wearer.</summary>
    private const int IceShieldLow = 5;

    /// <summary>Highest damage an ice shield returns.</summary>
    private const int IceShieldHigh = 15;

    /// <summary>Lowest damage a fire shield returns to whoever struck its wearer.</summary>
    private const int FireShieldLow = 10;

    /// <summary>Highest damage a fire shield returns.</summary>
    private const int FireShieldHigh = 20;

    /// <summary>Lowest damage a shock shield returns to whoever struck its wearer.</summary>
    private const int ShockShieldLow = 15;

    /// <summary>Highest damage a shock shield returns.</summary>
    private const int ShockShieldHigh = 25;

    /// <summary>
    /// Runs one combat round for every character that is fighting, the
    /// <c>violence_update</c> port.
    /// </summary>
    /// <remarks>
    /// The character list is snapshotted first because a round can kill a mobile, and a
    /// killed mobile leaves the list. A character whose opponent has left the room stops
    /// fighting rather than swinging at a memory.
    /// </remarks>
    public void ViolenceUpdate()
    {
        using EntitySnapshot<Character> characters = new(_world.Characters);

        foreach (Character ch in characters.Span)
        {
            if (ch.Fighting is not Character victim || ch.InRoom is null)
            {
                continue;
            }

            if (ch.IsAwake && ReferenceEquals(ch.InRoom, victim.InRoom))
            {
                MultiHit(ch, victim, AttackTable.TypeUndefined);
            }
            else
            {
                _fight.StopFighting(ch, false);
            }

            if (ch.Fighting is not Character opponent)
            {
                continue;
            }

            _fight.CheckAssist(ch, opponent);

            if (ch.IsNpc)
            {
                if (Triggers.Has(ch, MobProgTrigger.Fight))
                {
                    Triggers.Percent(_fight.ContextFor(ch), ch, opponent, null, null, MobProgTrigger.Fight);
                }

                if (Triggers.Has(ch, MobProgTrigger.Hpcnt))
                {
                    Triggers.HitPercent(_fight.ContextFor(ch), ch, opponent);
                }
            }
        }
    }


    /// <summary>Runs one character's attacks for a round, the <c>multi_hit</c> port.</summary>
    /// <param name="ch">Attacker.</param>
    /// <param name="victim">Target.</param>
    /// <param name="damageType">Skill slot, <c>TYPE_HIT</c> offset, or <see cref="AttackTable.TypeUndefined"/>.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// The lag and daze counters drop by one round for every attacker. The source only does
    /// this for a character with no descriptor, because in ROT 1.4 a connected player's lag
    /// is set but never read; decrementing for everyone is the only way the counters can
    /// settle, and a settled counter is what the wimp-out and mobile skill checks expect.
    /// </remarks>
    public void MultiHit(Character ch, Character victim, int damageType)
    {
        ArgumentNullException.ThrowIfNull(ch);
        ArgumentNullException.ThrowIfNull(victim);

        ch.Wait = Math.Max(0, ch.Wait - Fight.PulseViolence);
        ch.Daze = Math.Max(0, ch.Daze - Fight.PulseViolence);

        if (ch.Position < Positions.Resting)
        {
            return;
        }

        if (ch.Vitals.Stun > 0)
        {
            if (ch.Vitals.DecrementStun())
            {
                SendToCharacter.WriteLine(_fight.ContextFor(ch), "You regain your equilibrium.");
                Act.Write(_fight.ContextFor(ch), "$n regains $m equilibrium.", ActTarget.ToRoom);
            }

            return;
        }

        if (ch.IsNpc)
        {
            MobHit(ch, victim, damageType);
            return;
        }

        OneHit(ch, victim, damageType, false);

        if (ch.GetEquipment(WearSlots.WieldSecondary) is not null)
        {
            int chance = CombatMath.SkillPercent(ch, CombatSkills.DualWield) / 3 * 2 + 33;

            if (Roll.Percent(_random) < chance)
            {
                OneHit(ch, victim, damageType, true);
                SkillImprove.Check(_fight.ContextFor(ch), ch, CombatSkills.DualWield, true, DualWieldMultiplier);
            }

            if (!ReferenceEquals(ch.Fighting, victim))
            {
                return;
            }
        }

        if (!ReferenceEquals(ch.Fighting, victim))
        {
            return;
        }

        if ((ch.AffectedBy & AffectedBy.Haste) != 0)
        {
            OneHit(ch, victim, damageType, false);
        }

        if (!ReferenceEquals(ch.Fighting, victim)
            || damageType == CombatSkills.Backstab
            || damageType == CombatSkills.Circle)
        {
            return;
        }

        if (!RollAttack(ch, CombatSkills.SecondAttack, victim, damageType, SecondAttackMultiplier))
        {
            return;
        }

        if (!RollAttack(ch, CombatSkills.ThirdAttack, victim, damageType, LaterAttackMultiplier))
        {
            return;
        }

        if (!RollAttack(ch, CombatSkills.FourthAttack, victim, damageType, LaterAttackMultiplier))
        {
            return;
        }

        RollAttack(ch, CombatSkills.FifthAttack, victim, damageType, LaterAttackMultiplier);
    }


    /// <summary>
    /// One blow, the <c>one_hit</c> port from <c>fight.c:526</c>.
    /// </summary>
    /// <param name="ch">Attacker.</param>
    /// <param name="victim">Target.</param>
    /// <param name="damageType">Skill slot, <c>TYPE_HIT</c> offset, or <see cref="AttackTable.TypeUndefined"/>.</param>
    /// <param name="secondary">Whether the blow uses the secondary weapon.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// The order of the steps is the contract: the message type is resolved from the weapon,
    /// the attack roll is computed from thac0 against the victim's armour, one five bit roll
    /// decides the blow, and only then is damage rolled, scaled by the victim's state, and
    /// handed to <see cref="Damage"/>.
    /// </remarks>
    public void OneHit(Character ch, Character victim, int damageType, bool secondary)
    {
        ArgumentNullException.ThrowIfNull(ch);
        ArgumentNullException.ThrowIfNull(victim);

        if (ReferenceEquals(victim, ch))
        {
            return;
        }

        if (ResolveSwing(ch, victim, damageType, secondary) is not Swing swing)
        {
            return;
        }

        if (!swing.Landed)
        {
            _fight.Damage(ch, victim, 0, swing.DamageType, swing.DamageClass, true);
            return;
        }

        if (!_fight.Damage(ch, victim, swing.Damage, swing.DamageType, swing.DamageClass, true))
        {
            return;
        }

        if (swing.Wield is GameObject wield)
        {
            _fight.ApplyWeaponProcs(ch, victim, wield);
        }

        ReflectShields(ch, victim);
    }


    /// <summary>The numbers one swing produced, before anything is applied.</summary>
    /// <param name="Wield">Weapon in hand, if any, so the caller can run its procs.</param>
    /// <param name="Landed">Whether the attack roll beat the victim's armour.</param>
    /// <param name="Damage">Damage rolled, or 0 for a miss.</param>
    /// <param name="DamageType">Resolved message type, a skill slot or a <c>TYPE_HIT</c> offset.</param>
    /// <param name="DamageClass">Damage class the armour slot and the immunity roll use.</param>
    internal readonly record struct Swing(
        GameObject? Wield,
        bool Landed,
        int Damage,
        int DamageType,
        int DamageClass);

    /// <summary>
    /// Rolls one swing and reports its numbers without applying anything, which is what both
    /// <c>one_hit</c> and <c>one_hit_mock</c> share.
    /// </summary>
    /// <param name="ch">Attacker.</param>
    /// <param name="victim">Target.</param>
    /// <param name="damageType">Skill slot, or <c>TYPE_UNDEFINED</c> for an ordinary blow.</param>
    /// <param name="secondary">Whether the blow uses the secondary weapon.</param>
    /// <returns>The swing, or null when the blow cannot happen at all.</returns>
    /// <remarks>
    /// The source writes this arithmetic twice, once in <c>one_hit</c> and once in
    /// <c>one_hit_mock</c>, and the two bodies differ only in what they call at the end. The port
    /// keeps one copy, so <c>mock</c> cannot report a number the real blow would not roll. Skill
    /// training stays here rather than in the callers because the mock swing trains too.
    /// </remarks>
    internal Swing? ResolveSwing(Character ch, Character victim, int damageType, bool secondary)
    {
        if (victim.Position == Positions.Dead)
        {
            return null;
        }

        if (!ReferenceEquals(ch.InRoom, victim.InRoom))
        {
            return null;
        }

        GameObject? wield = ch.GetEquipment(secondary ? WearSlots.WieldSecondary : WearSlots.Wield);
        bool wieldIsWeapon = wield is not null && wield.ItemType == ItemTypes.Weapon;

        int resolved = damageType == AttackTable.TypeUndefined
            ? AttackTable.TypeHit + (wieldIsWeapon ? wield!.Value[3] : ch.DamageType)
            : damageType;

        int damageClass = resolved < AttackTable.TypeHit
            ? AttackTable.ClassOf(wieldIsWeapon ? wield!.Value[3] : ch.DamageType)
            : AttackTable.ClassOf(resolved - AttackTable.TypeHit);

        int skill = 20 + CombatMath.WeaponSkillPercent(ch);
        int weaponSkill = CombatMath.WeaponSkillSlot(ch);

        int thac0 = CombatMath.Thac0(ch);
        thac0 -= CombatMath.HitRoll(ch) * skill / 100;
        thac0 += 5 * (100 - skill) / 100;

        if (damageType == CombatSkills.Backstab)
        {
            thac0 -= 10 * (100 - CombatMath.SkillPercent(ch, CombatSkills.Backstab));
        }

        if (damageType == CombatSkills.Circle)
        {
            thac0 -= 10 * (100 - CombatMath.SkillPercent(ch, CombatSkills.Circle));
        }

        int victimArmor = CombatMath.ArmorRating(victim, CombatMath.ArmorSlotFor(damageClass)) / 10;

        if (victimArmor < -15)
        {
            victimArmor = ((victimArmor + 15) / 5) - 15;
        }

        if (!Visibility.CanSee(ch, victim, _world))
        {
            victimArmor -= 4;
        }

        if (victim.Position < Positions.Fighting)
        {
            victimArmor += 4;
        }

        if (victim.Position < Positions.Resting)
        {
            victimArmor += 6;
        }

        int roll;
        do
        {
            roll = Roll.Bits(_random, 5);
        }
        while (roll >= 20);

        if (roll == 0 || (roll != 19 && roll < thac0 - victimArmor))
        {
            return new Swing(wield, Landed: false, Damage: 0, resolved, damageClass);
        }

        int damage;
        bool newFormatMobile = ch.Prototype?.NewFormat ?? false;

        // The source's outer test reads the prototype format, not the weapon's, and counts any
        // wielded object rather than only a weapon.
        if (ch.IsNpc && (!newFormatMobile || wield is null))
        {
            if (!newFormatMobile)
            {
                damage = Roll.Range(_random, ch.Level / 2, ch.Level * 3 / 2);

                if (wield is not null)
                {
                    damage += damage / 2;
                }
            }
            else
            {
                damage = ch.Damage.Roll(_random);
            }
        }
        else
        {
            // A landed blow is a chance to learn the weapon, before the damage is rolled.
            SkillImprove.Check(_fight.ContextFor(ch), ch, weaponSkill, true, WeaponHitMultiplier);

            if (wield is not null)
            {
                if (wield!.Clan != 0)
                {
                    damage = new DiceRoll(ch.Level / 3, 3).Roll(_random) * skill / 100;
                }
                else if (wield.Prototype.NewFormat)
                {
                    damage = new DiceRoll(wield.Value[1], wield.Value[2]).Roll(_random) * skill / 100;
                }
                else
                {
                    damage = Roll.Range(
                        _random,
                        wield.Value[1] * skill / 100,
                        wield.Value[2] * skill / 100);
                }

                if (ch.GetEquipment(WearSlots.Shield) is null)
                {
                    damage = damage * 11 / 10;
                }

                if (wield.Value.Length > 4 && ((WeaponFlags)wield.Value[4] & WeaponFlags.Sharp) != 0)
                {
                    int percent = Roll.Percent(_random);

                    if (percent <= skill / 8)
                    {
                        damage = (2 * damage) + (damage * 2 * percent / 100);
                    }
                }
            }
            else
            {
                damage = Roll.Range(
                    _random,
                    1 + (4 * skill / 100),
                    2 * ch.Level / 3 * skill / 100);
            }
        }

        int enhanced = CombatMath.SkillPercent(ch, CombatSkills.EnhancedDamage);

        if (enhanced > 0)
        {
            int percent = Roll.Percent(_random);

            if (percent <= enhanced)
            {
                SkillImprove.Check(_fight.ContextFor(ch), ch, CombatSkills.EnhancedDamage, true, EnhancedDamageMultiplier);
                damage += 2 * (damage * percent / 300);
            }
        }

        if (!victim.IsAwake)
        {
            damage *= 2;
        }
        else if (victim.Position < Positions.Fighting)
        {
            damage = damage * 3 / 2;
        }

        if (damageType == CombatSkills.Backstab && wield is not null)
        {
            damage *= wield.Value[0] != 2
                ? 2 + (ch.Level / 10)
                : 2 + (ch.Level / 8);
        }

        if (damageType == CombatSkills.Circle && wield is not null)
        {
            damage *= wield.Value[0] != 2
                ? 2 + (ch.Level / 15)
                : 2 + (ch.Level / 12);
        }

        damage += CombatMath.DamRoll(ch) * Math.Min(100, skill) / 100;

        if (damage <= 0)
        {
            damage = 1;
        }

        return new Swing(wield, Landed: true, damage, resolved, damageClass);
    }


    /// <summary>
    /// Bounces elemental damage back at whoever just landed a blow, the shield block at the end
    /// of <c>one_hit</c> (<c>fight.c:838</c>).
    /// </summary>
    /// <param name="attacker">Character who landed the blow.</param>
    /// <param name="victim">Character who was struck.</param>
    /// <remarks>
    /// Each shield fires on its own, so a character wearing two of them bites back twice. The
    /// source guards each block with the attacker's own shield bit, which is what stops two
    /// shielded characters from trading the same damage forever, and it wraps the whole thing
    /// in <c>if (ch-&gt;fighting == victim);</c>. That stray semicolon leaves the condition
    /// empty, so the block always runs; the port keeps the source's behaviour rather than the
    /// one it meant.
    /// </remarks>
    private void ReflectShields(Character attacker, Character victim)
    {
        if ((victim.ShieldedBy & ShieldFlags.Ice) != 0 && (attacker.ShieldedBy & ShieldFlags.Ice) == 0)
        {
            _fight.DamageOld(
                victim,
                attacker,
                Roll.Range(_random, IceShieldLow, IceShieldHigh),
                SpellSlots.IceShield,
                DamageClass.Cold,
                true);
        }

        if ((victim.ShieldedBy & ShieldFlags.Fire) != 0 && (attacker.ShieldedBy & ShieldFlags.Fire) == 0)
        {
            _fight.DamageOld(
                victim,
                attacker,
                Roll.Range(_random, FireShieldLow, FireShieldHigh),
                SpellSlots.FireShield,
                DamageClass.Fire,
                true);
        }

        if ((victim.ShieldedBy & ShieldFlags.Shock) != 0 && (attacker.ShieldedBy & ShieldFlags.Shock) == 0)
        {
            _fight.DamageOld(
                victim,
                attacker,
                Roll.Range(_random, ShockShieldLow, ShockShieldHigh),
                SpellSlots.ShockShield,
                DamageClass.Lightning,
                true);
        }
    }


    /// <summary>
    /// The attacker's side of a fight, the <c>mob_hit</c> body: one blow, then the extra
    /// attacks a mobile's flags and skills allow.
    /// </summary>
    private void MobHit(Character ch, Character victim, int damageType)
    {
        OneHit(ch, victim, damageType, false);

        if (!ReferenceEquals(ch.Fighting, victim))
        {
            return;
        }

        if (ch.Vitals.Stun > 0)
        {
            return;
        }

        if ((ch.Offense & OffenseFlags.AreaAttack) != 0 && ch.InRoom is Room room)
        {
            using EntitySnapshot<Character> occupants = EntitySnapshot<Character>.FromRoom(room);

            foreach (Character other in occupants.Span)
            {
                if (!ReferenceEquals(other, victim) && ReferenceEquals(other.Fighting, ch))
                {
                    OneHit(ch, other, damageType, false);
                }
            }
        }

        if (!ReferenceEquals(ch.Fighting, victim))
        {
            return;
        }

        if (ch.GetEquipment(WearSlots.WieldSecondary) is not null)
        {
            int chance = CombatMath.SkillPercent(ch, CombatSkills.DualWield) / 3 * 2 + 33;

            if (Roll.Percent(_random) < chance)
            {
                OneHit(ch, victim, damageType, true);
            }

            if (!ReferenceEquals(ch.Fighting, victim))
            {
                return;
            }
        }

        bool fast = (ch.Offense & OffenseFlags.Fast) != 0;
        bool slow = (ch.AffectedBy & AffectedBy.Slow) != 0;

        if ((ch.AffectedBy & AffectedBy.Haste) != 0 || (fast && !slow))
        {
            OneHit(ch, victim, damageType, false);
        }

        if (!ReferenceEquals(ch.Fighting, victim)
            || damageType == CombatSkills.Backstab
            || damageType == CombatSkills.Circle)
        {
            return;
        }

        if (!MobileAttackLadder(ch, victim, damageType, fast, MobileAttackRungs))
        {
            return;
        }

        // A mobile that is still recovering from its own skill does nothing more this round.
        if (ch.Wait > 0)
        {
            return;
        }

        // The mobile's cast branches are commented out in the source, but the roll that would
        // have picked between them still happens, so the generator is drawn from here.
        _ = Roll.Range(_random, 0, 2);

        // Now the skills: one pick from nine, then the act and offense bits decide whether the
        // pick turns into a verb.
        switch (Roll.Range(_random, 0, 8))
        {
            case 0:
                if ((ch.Offense & OffenseFlags.Bash) != 0)
                {
                    _fight.Bash(ch, default);
                }

                break;

            case 1:
                if ((ch.Offense & OffenseFlags.Berserk) != 0
                    && (ch.AffectedBy & AffectedBy.Berserk) == 0)
                {
                    _fight.Berserk(ch, default);
                }

                break;

            case 2:
                if ((ch.Offense & OffenseFlags.Disarm) != 0
                    || (CombatMath.WeaponSkillSlot(ch) != CombatSkills.HandToHand
                        && (ch.Act & (ActFlags.Warrior | ActFlags.Vampire | ActFlags.Thief)) != 0))
                {
                    _fight.Disarm(ch, default);
                }

                break;

            case 3:
                if ((ch.Offense & OffenseFlags.Kick) != 0)
                {
                    _fight.Kick(ch, default);
                }

                break;

            case 4:
                if ((ch.Offense & OffenseFlags.KickDirt) != 0)
                {
                    _fight.Dirt(ch, default);
                }

                break;

            case 5:
                // do_tail is not ported; the source's branch is empty too.
                break;

            case 6:
                if ((ch.Offense & OffenseFlags.Trip) != 0)
                {
                    _fight.Trip(ch, default);
                }

                break;

            case 7:
                // do_crush is not ported; the source's branch is empty too.
                break;

            default:
                if ((ch.Offense & OffenseFlags.Backstab) != 0)
                {
                    _fight.Backstab(ch, default);
                }

                break;
        }
    }

    private bool RollAttack(Character ch, int skill, Character victim, int damageType, int multiplier)
    {
        int chance = CombatMath.SkillPercent(ch, skill) / 2;

        if ((ch.AffectedBy & AffectedBy.Slow) != 0)
        {
            if (skill == CombatSkills.FifthAttack)
            {
                chance = 0;
            }
            else if (skill == CombatSkills.FourthAttack)
            {
                chance /= 3;
            }
            else
            {
                chance /= 2;
            }
        }

        if (Roll.Percent(_random) >= chance)
        {
            return false;
        }

        OneHit(ch, victim, damageType, false);
        SkillImprove.Check(_fight.ContextFor(ch), ch, skill, true, multiplier);

        return ReferenceEquals(ch.Fighting, victim);
    }

    private bool RollMobileAttack(Character ch, int skill, Character victim, int damageType, bool fast)
    {
        int chance = CombatMath.SkillPercent(ch, skill) / 2;

        if ((ch.AffectedBy & AffectedBy.Slow) != 0 && !fast)
        {
            chance = skill == CombatSkills.FifthAttack ? 0 : chance / 2;
        }

        if (Roll.Percent(_random) >= chance)
        {
            return false;
        }

        OneHit(ch, victim, damageType, false);

        return true;
    }

    /// <summary>
    /// The second to fifth attack ladder of <c>mob_hit</c>, which the source writes as four
    /// nested blocks.
    /// </summary>
    /// <param name="ch">Attacker.</param>
    /// <param name="victim">Target.</param>
    /// <param name="damageType">Skill slot or <c>TYPE_HIT</c> offset.</param>
    /// <param name="fast">Whether the mobile carries the fast flag.</param>
    /// <param name="ladder">Rungs still to try, highest first.</param>
    /// <returns><see langword="false"/> when the fight ended and the round must stop.</returns>
    /// <remarks>
    /// A missed rung ends the ladder but not the round: the source falls through to the skill
    /// picks afterwards, which is the whole reason a mobile that cannot multi-attack still
    /// kicks.
    /// </remarks>
    private bool MobileAttackLadder(
        Character ch,
        Character victim,
        int damageType,
        bool fast,
        ReadOnlySpan<int> ladder)
    {
        if (ladder.IsEmpty || !RollMobileAttack(ch, ladder[0], victim, damageType, fast))
        {
            return true;
        }

        if (!ReferenceEquals(ch.Fighting, victim))
        {
            return false;
        }

        return MobileAttackLadder(ch, victim, damageType, fast, ladder[1..]);
    }
}
