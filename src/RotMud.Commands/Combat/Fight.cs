// Ported from RoT 1.4 (ROT1_4Src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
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
/// The combat engine: the <c>violence_update</c>, <c>multi_hit</c>, <c>one_hit</c>, and
/// <c>damage</c> bodies from <c>fight.c</c>, plus the death, reward, and flee steps that
/// hang off them.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// It lives in the command layer rather than the domain because almost every step speaks:
/// a blow is a message as much as a number, and the <c>act</c> engine, the <c>move_char</c>
/// port, and the sockets all sit here. The arithmetic it does not need a voice for is in
/// <see cref="CombatMath"/>, <see cref="KillReward"/>, and <see cref="AttackTable"/>.
/// </para>
/// <para>
/// Deferred, and each of them a real gap rather than an oversight: weapon poison, vampiric,
/// flaming, frost, and shocking procs; the shield reflection at the end of <c>one_hit</c>,
/// which needs <c>damage_old</c>; the food-to-trash conversion of a body part cut from
/// something inedible; the MobProg triggers; and wiznet. Corpses, the death cry, the loot
/// rights, and the autoloot, autogold, autosac, and autosplit tail of <c>damage</c> are all
/// here. The combat skills are in <c>Fight.Skills.cs</c>, and <c>mob_hit</c> reaches for them
/// when a round leaves it free.
/// </para>
/// </remarks>
public sealed partial class Fight
{
    /// <summary><c>PULSE_VIOLENCE</c>: pulses between combat rounds.</summary>
    public const int PulseViolence = PulseConstants.PulseViolence;

    /// <summary>The damage above which the source stops trusting the attacker.</summary>
    private const int CheatDamageCap = 1200;

    /// <summary>Longest combat message the engine builds, in characters.</summary>
    private const int MessageBufferLength = 256;

    /// <summary>The extra attacks a mobile rolls for, in the order <c>mob_hit</c> nests them.</summary>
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

    /// <summary>Learning multiplier for a defence that worked.</summary>
    private const int DefenceMultiplier = 6;

    /// <summary>Learning multiplier for a landed enhanced damage roll.</summary>
    private const int EnhancedDamageMultiplier = 6;

    /// <summary>Learning multiplier for the skills a character learns quickly from using.</summary>
    private const int SkillMultiplier = 1;

    /// <summary>Learning multiplier for dirt kicking, which is harder to learn from.</summary>
    private const int DirtMultiplier = 2;

    /// <summary>Learning multiplier for gouging, which is as hard to learn from as dirt.</summary>
    private const int GougeMultiplier = 2;

    /// <summary>Learning multiplier for a berserk attempt.</summary>
    private const int BerserkMultiplier = 2;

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

    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly Random _random;

    /// <summary>Creates an engine bound to one world and one output path.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="sink">Text sink for every message the engine sends.</param>
    /// <param name="random">Gameplay generator; production passes <see cref="Random.Shared"/>.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public Fight(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);

        _world = world;
        _sink = sink;
        _random = random;
    }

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
        Character[] characters = [.. _world.Characters];

        foreach (Character ch in characters)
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
                StopFighting(ch, false);
            }

            if (ch.Fighting is not Character opponent)
            {
                continue;
            }

            CheckAssist(ch, opponent);
        }
    }

    /// <summary>Whether a blow would be refused, the <c>is_safe</c> port from <c>fight.c:1862</c>.</summary>
    /// <param name="ch">Attacker.</param>
    /// <param name="victim">Intended victim.</param>
    /// <returns><see langword="true"/> when the attack is not allowed.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// The refusals are split by what the victim is. A mobile is protected by a safe room, a
    /// shopkeeper, or a role that acts as a service, and a player's pets and charmed
    /// monsters are protected from everyone but their owner. A player is protected by the
    /// clan and tier rules, which is why the clan table exists before the clan commands do.
    /// </remarks>
    public bool IsSafe(Character ch, Character victim)
    {
        ArgumentNullException.ThrowIfNull(ch);
        ArgumentNullException.ThrowIfNull(victim);

        if (victim.InRoom is null || ch.InRoom is null)
        {
            return true;
        }

        if (ReferenceEquals(victim.Fighting, ch) || ReferenceEquals(victim, ch))
        {
            return false;
        }

        if (!ch.IsNpc && ch.IsImmortal)
        {
            return false;
        }

        CommandContext context = ContextFor(ch);

        if (victim.IsNpc)
        {
            if ((victim.InRoom.Flags & RoomFlags.Safe) != 0)
            {
                SendToCharacter.WriteLine(context, "Not in this room.");
                return true;
            }

            if (!ReferenceEquals(victim, ch)
                && victim.Prototype is MobileData keeperPrototype
                && _world.GetShop(keeperPrototype.Vnum) is not null)
            {
                SendToCharacter.WriteLine(context, "The shopkeeper wouldn't like that.");
                return true;
            }

            const ActFlags Services =
                ActFlags.Train | ActFlags.Practice | ActFlags.IsHealer | ActFlags.IsChanger
                | ActFlags.IsSatan | ActFlags.IsPriest;

            if ((victim.Act & Services) != 0)
            {
                Act.Write(context, "I don't think $G would approve.", ActTarget.ToChar);
                return true;
            }

            if (ch.IsNpc)
            {
                return false;
            }

            if ((victim.Act & ActFlags.Pet) != 0)
            {
                Act.Write(context, "But $N looks so cute and cuddly...", ActTarget.ToChar, victim);
                return true;
            }

            if ((victim.AffectedBy & AffectedBy.Charm) != 0 && !ReferenceEquals(ch, victim.Master))
            {
                SendToCharacter.WriteLine(context, "You don't own that monster.");
                return true;
            }

            return false;
        }

        if (ch.IsNpc)
        {
            if ((victim.InRoom.Flags & RoomFlags.Safe) != 0)
            {
                SendToCharacter.WriteLine(context, "Not in this room.");
                return true;
            }

            if ((ch.AffectedBy & AffectedBy.Charm) != 0
                && ch.Master is not null
                && !ReferenceEquals(ch.Master.Fighting, victim))
            {
                SendToCharacter.WriteLine(context, "Players are your friends!");
                return true;
            }

            return false;
        }

        if (((ulong)victim.Act & (ulong)PlayerFlags.Twit) != 0)
        {
            return false;
        }

        // A doll carrying the attacker's name makes the victim fair game below hero level,
        // whatever the clans would otherwise say. This is the one hole in the player fight
        // rules, and it is the whole point of the voodoo subsystem.
        if ((victim.Level > 19 || (victim.Class >= Levels.TierClassMinimum && victim.Level > 14))
            && VoodooCommands.IsVoodood(ch, victim))
        {
            return false;
        }

        if ((victim.InRoom.Flags & RoomFlags.Safe) != 0)
        {
            SendToCharacter.WriteLine(context, "Not in this room.");
            return true;
        }

        if (!ClanTable.IsClan(ch))
        {
            SendToCharacter.WriteLine(context, "Join a clan if you want to fight players.");
            return true;
        }

        if (!ClanTable.IsPlayerKill(ch))
        {
            SendToCharacter.WriteLine(context, "Your clan does not allow player fighting.");
            return true;
        }

        if (!ClanTable.IsClan(victim))
        {
            SendToCharacter.WriteLine(context, "They aren't in a clan, leave them alone.");
            return true;
        }

        if (!ClanTable.IsPlayerKill(victim))
        {
            SendToCharacter.WriteLine(context, "They are in a no pkill clan, leave them alone.");
            return true;
        }

        if (ClanTable.IsSameClan(ch, victim))
        {
            SendToCharacter.WriteLine(context, "You can't fight your own clan members.");
            return true;
        }

        bool sameTier = (ch.Class < Levels.TierClassMinimum) == (victim.Class < Levels.TierClassMinimum);

        if (!sameTier)
        {
            SendToCharacter.WriteLine(context, "Pick on someone in your own tier.");
            return true;
        }

        if (ch.Level > victim.Level + 10 || ch.Level < victim.Level - 10)
        {
            SendToCharacter.WriteLine(context, "Pick on someone your own size.");
            return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a spell may not affect a character, the <c>is_safe_spell</c> port from
    /// <c>fight.c:2066</c>.
    /// </summary>
    /// <param name="ch">Character casting.</param>
    /// <param name="victim">Character the spell would hit.</param>
    /// <param name="area">Whether the spell reaches the whole room.</param>
    /// <returns><see langword="true"/> when the spell must skip that character.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// The silent twin of <see cref="IsSafe"/>, which is why it can be asked about every
    /// occupant of a room: it answers rather than telling anybody why. The area flag exempts
    /// the caster outright and keeps an area spell off a charmed monster even when the caster
    /// owns it, so a room-wide spell cannot be used to shield a pet.
    /// </remarks>
    public bool IsSafeSpell(Character ch, Character victim, bool area)
    {
        ArgumentNullException.ThrowIfNull(ch);
        ArgumentNullException.ThrowIfNull(victim);

        if (victim.InRoom is null || ch.InRoom is null)
        {
            return true;
        }

        if (ReferenceEquals(victim, ch) && area)
        {
            return true;
        }

        if (ReferenceEquals(victim.Fighting, ch) || ReferenceEquals(victim, ch))
        {
            return false;
        }

        if (!ch.IsNpc && ch.IsImmortal)
        {
            return false;
        }

        if (victim.IsNpc)
        {
            if ((victim.InRoom.Flags & RoomFlags.Safe) != 0)
            {
                return true;
            }

            if (victim.Prototype is MobileData keeperPrototype
                && _world.GetShop(keeperPrototype.Vnum) is not null)
            {
                return true;
            }

            const ActFlags Services =
                ActFlags.Train | ActFlags.Practice | ActFlags.IsHealer | ActFlags.IsChanger
                | ActFlags.IsSatan | ActFlags.IsPriest;

            if ((victim.Act & Services) != 0)
            {
                return true;
            }

            if (ch.IsNpc)
            {
                // An area spell does not reach other mobiles unless they share the fight.
                return area && !CombatMath.IsSameGroup(victim, ch.Fighting);
            }

            if ((victim.Act & ActFlags.Pet) != 0)
            {
                return true;
            }

            if ((victim.AffectedBy & AffectedBy.Charm) != 0
                && (area || !ReferenceEquals(ch, victim.Master)))
            {
                return true;
            }

            return victim.Fighting is not null && !CombatMath.IsSameGroup(ch, victim.Fighting);
        }

        if (area && victim.IsImmortal && victim.Level > Levels.Immortal)
        {
            return true;
        }

        if (ch.IsNpc)
        {
            if ((ch.AffectedBy & AffectedBy.Charm) != 0
                && ch.Master is not null
                && !ReferenceEquals(ch.Master.Fighting, victim))
            {
                return true;
            }

            if ((victim.InRoom.Flags & RoomFlags.Safe) != 0)
            {
                return true;
            }

            return ch.Fighting is not null && !CombatMath.IsSameGroup(ch.Fighting, victim);
        }

        if (((ulong)victim.Act & (ulong)PlayerFlags.Twit) != 0)
        {
            return false;
        }

        if ((victim.Level > 19 || (victim.Class >= Levels.TierClassMinimum && victim.Level > 14))
            && VoodooCommands.IsVoodood(ch, victim))
        {
            return false;
        }

        if (!ClanTable.IsClan(ch)
            || !ClanTable.IsPlayerKill(ch)
            || (victim.InRoom.Flags & RoomFlags.Safe) != 0
            || !ClanTable.IsClan(victim)
            || !ClanTable.IsPlayerKill(victim)
            || ClanTable.IsSameClan(ch, victim))
        {
            return true;
        }

        bool sameTier = (ch.Class < Levels.TierClassMinimum) == (victim.Class < Levels.TierClassMinimum);

        if (!sameTier)
        {
            return true;
        }

        return ch.Level > victim.Level + 10 || ch.Level < victim.Level - 10;
    }

    /// <summary>Starts a fight, the <c>set_fighting</c> port.</summary>
    /// <param name="ch">Character entering the fight.</param>
    /// <param name="victim">Opponent.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public void SetFighting(Character ch, Character victim)
    {
        ArgumentNullException.ThrowIfNull(ch);
        ArgumentNullException.ThrowIfNull(victim);

        if (ch.Fighting is not null)
        {
            return;
        }

        ch.StartFighting(victim);
    }

    /// <summary>Ends a fight, the <c>stop_fighting</c> port.</summary>
    /// <param name="ch">Character to release.</param>
    /// <param name="both">Whether to release the other side as well.</param>
    /// <exception cref="ArgumentNullException"><paramref name="ch"/> is null.</exception>
    public void StopFighting(Character ch, bool both)
    {
        ArgumentNullException.ThrowIfNull(ch);

        ch.StopFighting();
        UpdatePosition(ch);

        if (!both)
        {
            return;
        }

        foreach (Character other in _world.Characters)
        {
            if (ReferenceEquals(other.Fighting, ch))
            {
                other.StopFighting();
                UpdatePosition(other);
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

        ch.Wait = Math.Max(0, ch.Wait - PulseViolence);
        ch.Daze = Math.Max(0, ch.Daze - PulseViolence);

        if (ch.Position < Positions.Resting)
        {
            return;
        }

        if (ch.Vitals.Stun > 0)
        {
            if (ch.Vitals.DecrementStun())
            {
                SendToCharacter.WriteLine(ContextFor(ch), "You regain your equilibrium.");
                Act.Write(ContextFor(ch), "$n regains $m equilibrium.", ActTarget.ToRoom);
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
                SkillImprove.Check(ContextFor(ch), ch, CombatSkills.DualWield, true, DualWieldMultiplier);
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
            Damage(ch, victim, 0, swing.DamageType, swing.DamageClass, true);
            return;
        }

        if (!Damage(ch, victim, swing.Damage, swing.DamageType, swing.DamageClass, true))
        {
            return;
        }

        if (swing.Wield is GameObject wield)
        {
            ApplyWeaponProcs(ch, victim, wield);
        }

        ReflectShields(ch, victim);
    }

    /// <summary>The numbers one swing produced, before anything is applied.</summary>
    /// <param name="Wield">Weapon in hand, if any, so the caller can run its procs.</param>
    /// <param name="Landed">Whether the attack roll beat the victim's armour.</param>
    /// <param name="Damage">Damage rolled, or 0 for a miss.</param>
    /// <param name="DamageType">Resolved message type, a skill slot or a <c>TYPE_HIT</c> offset.</param>
    /// <param name="DamageClass">Damage class the armour slot and the immunity roll use.</param>
    private readonly record struct Swing(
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
    private Swing? ResolveSwing(Character ch, Character victim, int damageType, bool secondary)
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
        bool wieldIsWeapon = wield is not null && wield.Prototype.ItemType == ItemTypes.Weapon;

        int resolved = damageType == AttackTable.TypeUndefined
            ? AttackTable.TypeHit + (wieldIsWeapon ? wield!.Value[3] : ch.DamageType)
            : damageType;

        int damageClass = resolved < AttackTable.TypeHit
            ? AttackTable.ClassOf(wieldIsWeapon ? wield!.Value[3] : ch.DamageType)
            : AttackTable.ClassOf(resolved - AttackTable.TypeHit);

        int skill = 20 + CombatMath.WeaponSkillPercent(ch);
        int weaponSkill = CombatMath.WeaponSkillSlot(ch);

        int thac0 = CombatMath.Thac0(ch);
        thac0 -= ch.HitRoll * skill / 100;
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
            SkillImprove.Check(ContextFor(ch), ch, weaponSkill, true, WeaponHitMultiplier);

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
                SkillImprove.Check(ContextFor(ch), ch, CombatSkills.EnhancedDamage, true, EnhancedDamageMultiplier);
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

        damage += ch.DamRoll * Math.Min(100, skill) / 100;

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
            DamageOld(
                victim,
                attacker,
                Roll.Range(_random, IceShieldLow, IceShieldHigh),
                SpellSlots.IceShield,
                DamageClass.Cold,
                true);
        }

        if ((victim.ShieldedBy & ShieldFlags.Fire) != 0 && (attacker.ShieldedBy & ShieldFlags.Fire) == 0)
        {
            DamageOld(
                victim,
                attacker,
                Roll.Range(_random, FireShieldLow, FireShieldHigh),
                SpellSlots.FireShield,
                DamageClass.Fire,
                true);
        }

        if ((victim.ShieldedBy & ShieldFlags.Shock) != 0 && (attacker.ShieldedBy & ShieldFlags.Shock) == 0)
        {
            DamageOld(
                victim,
                attacker,
                Roll.Range(_random, ShockShieldLow, ShockShieldHigh),
                SpellSlots.ShockShield,
                DamageClass.Lightning,
                true);
        }
    }

    /// <summary>
    /// Applies damage and every consequence of it, the <c>damage</c> port from
    /// <c>fight.c:1105</c>.
    /// </summary>
    /// <param name="ch">Attacker, or null for damage with no source.</param>
    /// <param name="victim">Character being hurt.</param>
    /// <param name="dam">Raw damage before the modifiers.</param>
    /// <param name="damageType">Skill slot or <c>TYPE_HIT</c> offset, for the message.</param>
    /// <param name="damageClass">Damage class, for resistance and armour.</param>
    /// <param name="show">Whether to send the blow message.</param>
    /// <returns><see langword="true"/> when the blow landed and did something.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="victim"/> is null.</exception>
    public bool Damage(
        Character? ch,
        Character victim,
        int dam,
        int damageType,
        int damageClass,
        bool show) =>
        DamageCore(ch, victim, dam, damageType, damageClass, show, legacy: false);

    /// <summary>
    /// The <c>damage_old</c> port from <c>fight.c:1544</c>, which is what every offensive spell
    /// calls.
    /// </summary>
    /// <param name="ch">Attacker, or null for damage with no source.</param>
    /// <param name="victim">Character being hurt.</param>
    /// <param name="dam">Raw damage before the modifiers.</param>
    /// <param name="damageType">Skill slot or <c>TYPE_HIT</c> offset, for the message.</param>
    /// <param name="damageClass">Damage class, for resistance and armour.</param>
    /// <param name="show">Whether to send the blow message.</param>
    /// <returns><see langword="true"/> when the blow landed and did something.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="victim"/> is null.</exception>
    /// <remarks>
    /// The body is the same one <see cref="Damage"/> runs, because the source duplicates three
    /// hundred lines to change three things: a charmed mobile may turn on the attacker's master
    /// instead, the death penalty takes two thirds of the level instead of five sixths, and the
    /// incapacitated line does not blink.
    /// </remarks>
    public bool DamageOld(
        Character? ch,
        Character victim,
        int dam,
        int damageType,
        int damageClass,
        bool show) =>
        DamageCore(ch, victim, dam, damageType, damageClass, show, legacy: true);

    private bool DamageCore(
        Character? ch,
        Character victim,
        int dam,
        int damageType,
        int damageClass,
        bool show,
        bool legacy)
    {
        ArgumentNullException.ThrowIfNull(victim);

        if (victim.Position == Positions.Dead)
        {
            return false;
        }

        if (dam > CheatDamageCap && damageType >= AttackTable.TypeHit && !(ch?.IsImmortal ?? false))
        {
            dam = CheatDamageCap;

            if (ch is not null)
            {
                SendToCharacter.WriteLine(ContextFor(ch), "{cYou {z{Breally{x{c shouldn't cheat.{x");

                if (ch.GetEquipment(WearSlots.Wield) is GameObject weapon)
                {
                    weapon.Detach();
                    _world.RemoveGameObject(weapon);
                }
            }
        }

        // The two compression steps, in this order. Reversing them changes every big hit.
        if (dam > 35)
        {
            dam = ((dam - 35) / 2) + 35;
        }

        if (dam > 80)
        {
            dam = ((dam - 80) / 2) + 80;
        }

        if (ch is not null && !ReferenceEquals(victim, ch))
        {
            if (IsSafe(ch, victim))
            {
                return false;
            }

            if (victim.Position > Positions.Stunned)
            {
                if (victim.Fighting is null)
                {
                    SetFighting(victim, ch);
                }

                if (victim.Timer <= 4)
                {
                    victim.Position = Positions.Fighting;
                }
            }

            if (victim.Position > Positions.Stunned && ch.Fighting is null)
            {
                SetFighting(ch, victim);

                if (legacy
                    && ch.IsNpc
                    && victim.IsNpc
                    && (victim.AffectedBy & AffectedBy.Charm) != 0
                    && victim.Master is Character master
                    && ReferenceEquals(master.InRoom, ch.InRoom)
                    && Roll.Bits(_random, 3) == 0)
                {
                    StopFighting(ch, false);
                    MultiHit(ch, master, AttackTable.TypeUndefined);
                    return false;
                }
            }

            if (ReferenceEquals(victim.Master, ch))
            {
                victim.Master = null;
                victim.Leader = null;
                victim.AffectedBy &= ~AffectedBy.Charm;
            }
        }

        if (ch is not null && (ch.ShieldedBy & ShieldFlags.Invisible) != 0)
        {
            ch.ShieldedBy &= ~ShieldFlags.Invisible;
            Act.Write(ContextFor(ch), "$n fades into existence.", ActTarget.ToRoom);
        }

        dam = ModifyDamage(dam, ch, victim);

        if (damageType >= AttackTable.TypeHit && ch is not null && !ReferenceEquals(ch, victim))
        {
            if (CheckParry(ch, victim) || CheckDodge(ch, victim) || CheckShieldBlock(ch, victim))
            {
                return false;
            }
        }

        dam = ApplyImmunity(dam, victim, damageClass, out bool immune);

        if (show)
        {
            DamageMessage(ch, victim, dam, damageType, immune);
        }

        if (dam == 0)
        {
            return false;
        }

        victim.Vitals.Hit = (short)Math.Clamp(victim.Vitals.Hit - dam, short.MinValue, short.MaxValue);

        if (!victim.IsNpc && victim.Level >= Levels.Immortal && victim.Vitals.Hit < 1)
        {
            victim.Vitals.Hit = 1;
        }

        UpdatePosition(victim);
        WritePositionMessage(victim, dam, legacy);

        if (!victim.IsAwake)
        {
            StopFighting(victim, false);
        }

        if (victim.Position == Positions.Dead)
        {
            if (ch is not null)
            {
                GroupGain(ch, victim);
            }

            if (!victim.IsNpc)
            {
                long cost = Experience.Cost(victim);

                if (victim.Experience > cost * victim.Level)
                {
                    long owed = (cost * victim.Level) - victim.Experience;
                    ExperienceGrant penalty = Experience.Grant(
                        victim,
                        legacy ? (2 * owed / 3) + 50 : (5 * owed / 6) + 50,
                        _random);

                    LevelUps.Announce(ContextFor(victim), victim, penalty);
                }
            }

            RawKill(victim, ch);

            if (ch is not null
                && !ReferenceEquals(ch, victim)
                && !ch.IsNpc
                && (!ClanTable.IsSameClan(ch, victim) || ClanTable.At(victim.Clan).Independent))
            {
                victim.Act &= ~(ActFlags)PlayerFlags.Twit;
            }

            if (ch is not null && !ch.IsNpc)
            {
                AutoLoot(ch, victim);
            }

            return true;
        }

        if (ReferenceEquals(victim, ch))
        {
            return true;
        }

        WimpOut(victim, dam);

        return true;
    }

    /// <summary>
    /// Applies the victim's damage modifiers, the <c>Damage modifiers.</c> block of
    /// <c>damage</c> and <c>damage_mock</c>.
    /// </summary>
    /// <param name="dam">Damage after the two compression steps.</param>
    /// <param name="ch">Attacker, or null for damage with no source.</param>
    /// <param name="victim">Character being hurt.</param>
    /// <returns>The modified damage.</returns>
    /// <remarks>
    /// A drunk victim shrugs off a tenth, sanctuary halves the blow, and protection from the
    /// attacker's alignment takes a quarter. The three tests all read <c>dam &gt; 1</c>, so a
    /// value that a previous step already zeroed is left alone, which is why the immunity roll
    /// can safely run afterwards.
    /// </remarks>
    private static int ModifyDamage(int dam, Character? ch, Character victim)
    {
        if (dam > 1 && !victim.IsNpc && victim.Conditions[Conditions.Drunk] > 10)
        {
            dam = 9 * dam / 10;
        }

        if (dam > 1 && (victim.ShieldedBy & ShieldFlags.Sanctuary) != 0)
        {
            dam /= 2;
        }

        if (dam > 1 && ch is not null)
        {
            AlignmentBand attacker = CombatMath.AlignmentOf(ch);

            if (((victim.ShieldedBy & ShieldFlags.ProtectEvil) != 0 && attacker == AlignmentBand.Evil)
                || ((victim.ShieldedBy & ShieldFlags.ProtectGood) != 0 && attacker == AlignmentBand.Good))
            {
                dam -= dam / 4;
            }
        }

        return dam;
    }

    /// <summary>
    /// Applies the victim's immunity, resistance, or vulnerability, the
    /// <c>check_immune</c> switch every damage routine runs.
    /// </summary>
    /// <param name="dam">Damage after the modifiers.</param>
    /// <param name="victim">Character being hurt.</param>
    /// <param name="damageClass">Damage class being tested.</param>
    /// <param name="immune">Whether the victim is immune, which the message needs.</param>
    /// <returns>The modified damage, which is zero for an immune victim.</returns>
    private static int ApplyImmunity(int dam, Character victim, int damageClass, out bool immune)
    {
        switch (CombatMath.CheckImmunity(victim, damageClass))
        {
            case DamageResponse.Immune:
                immune = true;
                return 0;

            case DamageResponse.Resistant:
                immune = false;
                return dam - (dam / 3);

            case DamageResponse.Vulnerable:
                immune = false;
                return dam + (dam / 2);

            default:
                immune = false;
                return dam;
        }
    }

    /// <summary>
    /// Ends a life, the <c>raw_kill</c> port from <c>fight.c:2812</c>.
    /// </summary>
    /// <param name="victim">Character that died.</param>
    /// <param name="killer">Character that killed them, or null.</param>
    /// <remarks>
    /// A mobile leaves the world, which the reset counters see as one fewer live instance. A
    /// player is moved to their clan's death room with their vitals at one and their armour
    /// back to its starting value. Both drop what they carried first, which is the port's
    /// stand-in for a corpse.
    /// </remarks>
    public void RawKill(Character victim, Character? killer)
    {
        ArgumentNullException.ThrowIfNull(victim);

        DeathCry(victim);
        StopFighting(victim, true);
        Followers.Die(ContextFor(victim), victim);
        MakeCorpse(victim, killer);

        Room? deathRoom = victim.InRoom;

        if (victim.IsNpc)
        {
            victim.LeaveRoom();
            _world.RemoveCharacter(victim);
            return;
        }

        victim.LeaveRoom();

        PlayerRace? race = RaceTable.At(victim.Race);
        victim.AffectedBy = race?.AffectedBy ?? AffectedBy.None;
        victim.ShieldedBy = race?.ShieldedBy ?? ShieldFlags.None;

        int[] armor = victim.ArmorClass;

        for (int index = 0; index < armor.Length; index++)
        {
            armor[index] = CombatMath.StartingArmor;
        }

        victim.Position = Positions.Resting;
        victim.Vitals.Hit = (short)Math.Max(1, (int)victim.Vitals.Hit);
        victim.Vitals.Mana = (short)Math.Max(1, (int)victim.Vitals.Mana);
        victim.Vitals.Move = (short)Math.Max(1, (int)victim.Vitals.Move);

        ClanData clan = ClanTable.At(victim.Clan);
        int hall = clan.Hall == ClanTable.AltarVnum && victim.Alignment < 0
            ? ClanTable.EvilAltarVnum
            : clan.Hall;

        Room? destination = _world.GetRoom(hall) ?? deathRoom;

        if (destination is not null)
        {
            victim.MoveToRoom(destination);
        }
    }

    /// <summary>
    /// Runs away, the <c>do_flee</c> body from <c>fight.c:4619</c>.
    /// </summary>
    /// <param name="ch">Character fleeing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="ch"/> is null.</exception>
    /// <remarks>
    /// Up to six doors are tried; a closed door, a dazed character, or a room mobiles may not
    /// enter all fail the attempt. A successful escape costs a tenth of experience, and a
    /// player fight that the fleeing side started costs a quarter of their hit points to the
    /// wrath of Thoth instead.
    /// </remarks>
    public void Flee(Character ch)
    {
        ArgumentNullException.ThrowIfNull(ch);

        CommandContext context = ContextFor(ch);

        if (ch.Fighting is not Character victim)
        {
            if (ch.Position == Positions.Fighting)
            {
                ch.Position = Positions.Standing;
            }

            SendToCharacter.WriteLine(context, "You aren't fighting anyone.");
            return;
        }

        if (ch.InRoom is not Room from)
        {
            return;
        }

        for (int attempt = 0; attempt < 6; attempt++)
        {
            int door = Roll.Bits(_random, 3);
            Exit? exit = from.Exits[door];

            if (exit?.ToRoom is not Room destination
                || (exit.Flags & ExitFlags.Closed) != 0
                || Roll.Range(_random, 0, ch.Daze) != 0
                || (ch.IsNpc && (destination.Flags & RoomFlags.NoMob) != 0))
            {
                continue;
            }

            MovementCommands.Move(context, door, quiet: false);

            if (ReferenceEquals(ch.InRoom, from))
            {
                continue;
            }

            Act.WriteToRoom(context, from, "$n has {Yfled{x!", ActTarget.ToRoom);

            if (!ch.IsNpc)
            {
                SendToCharacter.WriteLine(context, "{BYou {Yflee{B from combat!{x");

                bool thief = ch.Class == 2 || ch.Class == Levels.TierClassMinimum + 1;

                if (thief && Roll.Percent(_random) < 3 * (ch.Level / 2))
                {
                    if (victim.IsNpc || !ch.Attacker)
                    {
                        SendToCharacter.WriteLine(context, "You {Ysnuck away{x safely.");
                    }
                    else
                    {
                        SendToCharacter.WriteLine(
                            context,
                            "You feel something singe your butt on the way out.");
                        Act.Write(
                            context,
                            "$n is nearly {Yzapped{x in the butt by a lightning bolt from above!",
                            ActTarget.ToRoom);
                        ch.Vitals.Hit = (short)Math.Max(0, ch.Vitals.Hit - (ch.Vitals.Hit / 8));
                    }
                }
                else
                {
                    if (!victim.IsNpc && ch.Attacker)
                    {
                        SendToCharacter.WriteLine(
                            context,
                            "The {RWrath of Thoth {YZAPS{x your butt on the way out!");
                        Act.Write(
                            context,
                            "$n is {Yzapped{x in the butt by a lightning bolt from above!",
                            ActTarget.ToRoom);
                        ch.Vitals.Hit = (short)Math.Max(0, ch.Vitals.Hit - (ch.Vitals.Hit / 4));
                    }

                    SendToCharacter.WriteLine(context, "You lost 10 exp.");
                    Experience.Grant(ch, -10, _random);
                }
            }

            StopFighting(ch, true);
            return;
        }

        SendToCharacter.WriteLine(context, "{z{CPANIC!{x{B You couldn't escape!{x");
    }

    /// <summary>
    /// The <c>dam_message</c> port from <c>fight.c:3140</c>, which picks the verb from the
    /// damage and the noun from the attack.
    /// </summary>
    /// <param name="ch">Attacker, or null to say nothing.</param>
    /// <param name="victim">Character being described.</param>
    /// <param name="dam">Damage after the modifiers.</param>
    /// <param name="damageType">Skill slot or <c>TYPE_HIT</c> offset.</param>
    /// <param name="immune">Whether the victim ignored the blow outright.</param>
    public void DamageMessage(Character? ch, Character victim, int dam, int damageType, bool immune)
    {
        ArgumentNullException.ThrowIfNull(victim);

        if (ch is null)
        {
            return;
        }

        (string singular, string plural) = DamageVerb(dam);
        char punct = dam <= 24 ? '.' : '!';

        Span<char> buffer = stackalloc char[MessageBufferLength];
        PhraseBuilder phrase = new(buffer);

        if (damageType == AttackTable.TypeHit)
        {
            if (ReferenceEquals(ch, victim))
            {
                phrase.Append("{k$n ", plural, " $melf");
                phrase.Append(punct);
                phrase.Append("{x");
                Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToRoom);

                phrase.Clear();
                phrase.Append("{hYou ", singular, " yourself");
                phrase.Append(punct);
                phrase.Append("{x");
                Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToChar);
                return;
            }

            phrase.Append("{k$n ", plural, " $N");
            phrase.Append(punct);
            phrase.Append("{x");
            Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToNotVictim, victim);

            phrase.Clear();
            phrase.Append("{hYou ", singular, " $N");
            phrase.Append(punct);
            phrase.Append("{x");
            Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToChar, victim);

            phrase.Clear();
            phrase.Append("{i$n ", plural, " you");
            phrase.Append(punct);
            phrase.Append("{x");
            Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToVictim, victim);
            return;
        }

        ReadOnlySpan<char> attack = AttackNoun(damageType);

        if (immune)
        {
            if (ReferenceEquals(ch, victim))
            {
                phrase.Append("{k$n is unaffected by $s own ");
                phrase.Append(attack);
                phrase.Append(".{x");
                Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToRoom);

                phrase.Clear();
                phrase.Append("{hLuckily, you are immune to that.{x");
                Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToChar);
                return;
            }

            phrase.Append("{k$N is unaffected by $n's ");
            phrase.Append(attack);
            phrase.Append("!{x");
            Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToNotVictim, victim);

            phrase.Clear();
            phrase.Append("{h$N is unaffected by your ");
            phrase.Append(attack);
            phrase.Append("!{x");
            Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToChar, victim);

            phrase.Clear();
            phrase.Append("{i$n's ");
            phrase.Append(attack);
            phrase.Append(" is powerless against you.{x");
            Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToVictim, victim);
            return;
        }

        if (ReferenceEquals(ch, victim))
        {
            phrase.Append("{k$n's ", attack, " ", plural, " $m");
            phrase.Append(punct);
            phrase.Append("{x");
            Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToRoom);

            phrase.Clear();
            phrase.Append("{hYour ", attack, " ", plural, " you");
            phrase.Append(punct);
            phrase.Append("{x");
            Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToChar);
            return;
        }

        phrase.Append("{k$n's ", attack, " ", plural, " $N");
        phrase.Append(punct);
        phrase.Append("{x");
        Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToNotVictim, victim);

        phrase.Clear();
        phrase.Append("{hYour ", attack, " ", plural, " $N");
        phrase.Append(punct);
        phrase.Append("{x");
        Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToChar, victim);

        phrase.Clear();
        phrase.Append("{i$n's ", attack, " ", plural, " you");
        phrase.Append(punct);
        phrase.Append("{x");
        Act.Write(ContextFor(ch), phrase.Text, ActTarget.ToVictim, victim);
    }

    /// <summary>The verb pair for a damage total, the tier table in <c>dam_message</c>.</summary>
    /// <param name="dam">Damage after the modifiers.</param>
    /// <returns>The singular and plural forms.</returns>
    public static (string Singular, string Plural) DamageVerb(int dam) => dam switch
    {
        <= 0 => ("miss", "misses"),
        <= 4 => ("scratch", "scratches"),
        <= 8 => ("graze", "grazes"),
        <= 12 => ("hit", "hits"),
        <= 16 => ("injure", "injures"),
        <= 20 => ("wound", "wounds"),
        <= 24 => ("maul", "mauls"),
        <= 28 => ("decimate", "decimates"),
        <= 32 => ("devastate", "devastates"),
        <= 36 => ("maim", "maims"),
        <= 40 => ("MUTILATE", "MUTILATES"),
        <= 44 => ("DISEMBOWEL", "DISEMBOWELS"),
        <= 48 => ("DISMEMBER", "DISMEMBERS"),
        <= 52 => ("MASSACRE", "MASSACRES"),
        <= 56 => ("MANGLE", "MANGLES"),
        <= 60 => ("*** DEMOLISH ***", "*** DEMOLISHES ***"),
        <= 75 => ("*** DEVASTATE ***", "*** DEVASTATES ***"),
        <= 100 => ("=== OBLITERATE ===", "=== OBLITERATES ==="),
        <= 125 => (">>> ANNIHILATE <<<", ">>> ANNIHILATES <<<"),
        <= 150 => ("<<< ERADICATE >>>", "<<< ERADICATES >>>"),
        _ => ("do UNSPEAKABLE things to", "does UNSPEAKABLE things to"),
    };

    /// <summary>The noun a skill or attack uses in a damage message.</summary>
    /// <param name="damageType">Skill slot or <c>TYPE_HIT</c> offset.</param>
    /// <returns>The noun, or <c>hit</c> when the type is unknown.</returns>
    public static ReadOnlySpan<char> AttackNoun(int damageType)
    {
        if (damageType >= 0 && damageType < SkillTable.Count)
        {
            ReadOnlySpan<char> noun = SkillTable.NounDamageOf(damageType);

            if (!noun.IsEmpty)
            {
                return noun;
            }
        }

        if (damageType >= AttackTable.TypeHit
            && damageType < AttackTable.TypeHit + AttackTable.MaxDamageMessage)
        {
            return AttackTable.NounOf(damageType - AttackTable.TypeHit);
        }

        return AttackTable.NounOf(0);
    }

    /// <summary>Sets a character's position from their hit points, the <c>update_pos</c> port.</summary>
    /// <param name="victim">Character to update.</param>
    /// <exception cref="ArgumentNullException"><paramref name="victim"/> is null.</exception>
    public static void UpdatePosition(Character victim)
    {
        ArgumentNullException.ThrowIfNull(victim);

        if (victim.Vitals.Hit > 0)
        {
            if (victim.Position <= Positions.Stunned)
            {
                victim.Position = Positions.Standing;
            }

            return;
        }

        if (victim.IsNpc && victim.Vitals.Hit < 1)
        {
            victim.Position = Positions.Dead;
            return;
        }

        if (victim.Vitals.Hit <= -11)
        {
            victim.Position = Positions.Dead;
        }
        else if (victim.Vitals.Hit <= -6)
        {
            victim.Position = Positions.Mortal;
        }
        else if (victim.Vitals.Hit <= -3)
        {
            victim.Position = Positions.Incap;
        }
        else
        {
            victim.Position = Positions.Stunned;
        }
    }

    private CommandContext ContextFor(Character character) => new(character, _world, _sink, _random);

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
            Character[] occupants = [.. Occupants(room)];

            foreach (Character other in occupants)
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
                    Bash(ch, default);
                }

                break;

            case 1:
                if ((ch.Offense & OffenseFlags.Berserk) != 0
                    && (ch.AffectedBy & AffectedBy.Berserk) == 0)
                {
                    Berserk(ch, default);
                }

                break;

            case 2:
                if ((ch.Offense & OffenseFlags.Disarm) != 0
                    || (CombatMath.WeaponSkillSlot(ch) != CombatSkills.HandToHand
                        && (ch.Act & (ActFlags.Warrior | ActFlags.Vampire | ActFlags.Thief)) != 0))
                {
                    Disarm(ch, default);
                }

                break;

            case 3:
                if ((ch.Offense & OffenseFlags.Kick) != 0)
                {
                    Kick(ch, default);
                }

                break;

            case 4:
                if ((ch.Offense & OffenseFlags.KickDirt) != 0)
                {
                    Dirt(ch, default);
                }

                break;

            case 5:
                // do_tail is not ported; the source's branch is empty too.
                break;

            case 6:
                if ((ch.Offense & OffenseFlags.Trip) != 0)
                {
                    Trip(ch, default);
                }

                break;

            case 7:
                // do_crush is not ported; the source's branch is empty too.
                break;

            default:
                if ((ch.Offense & OffenseFlags.Backstab) != 0)
                {
                    Backstab(ch, default);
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
        SkillImprove.Check(ContextFor(ch), ch, skill, true, multiplier);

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

    private void CheckAssist(Character ch, Character victim)
    {
        if (ch.InRoom is not Room room)
        {
            return;
        }

        Character[] occupants = [.. Occupants(room)];

        foreach (Character rch in occupants)
        {
            if (!rch.IsAwake || rch.Fighting is not null || ReferenceEquals(rch, ch))
            {
                continue;
            }

            if (!ch.IsNpc
                && rch.IsNpc
                && (rch.Offense & OffenseFlags.AssistPlayers) != 0
                && rch.Level + 6 > victim.Level)
            {
                Act.Write(ContextFor(rch), "{Rscreams and attacks!{x", ActTarget.ToRoom);
                MultiHit(rch, victim, AttackTable.TypeUndefined);
                continue;
            }

            if (!ch.IsNpc || (ch.AffectedBy & AffectedBy.Charm) != 0)
            {
                bool autoAssist = !rch.IsNpc && ((ulong)rch.Act & (ulong)PlayerFlags.AutoAssist) != 0;
                bool charmed = (rch.AffectedBy & AffectedBy.Charm) != 0;

                if ((autoAssist || charmed)
                    && CombatMath.IsSameGroup(ch, rch)
                    && !IsSafe(rch, victim))
                {
                    MultiHit(rch, victim, AttackTable.TypeUndefined);
                }

                continue;
            }

            if (!rch.IsNpc || (rch.AffectedBy & AffectedBy.Charm) != 0)
            {
                continue;
            }

            bool assists = (rch.Offense & OffenseFlags.AssistAll) != 0
                || (rch.Group != 0 && rch.Group == ch.Group)
                || (rch.Race == ch.Race && (rch.Offense & OffenseFlags.AssistRace) != 0)
                || ((rch.Offense & OffenseFlags.AssistAlign) != 0
                    && CombatMath.AlignmentOf(rch) == CombatMath.AlignmentOf(ch))
                || (ReferenceEquals(rch.Prototype, ch.Prototype)
                    && (rch.Offense & OffenseFlags.AssistVnum) != 0);

            if (!assists || Roll.Bits(_random, 1) == 0)
            {
                continue;
            }

            Character? target = null;
            int count = 0;

            foreach (Character vch in occupants)
            {
                if (!ReferenceEquals(vch, ch)
                    && Visibility.CanSee(rch, vch, _world)
                    && CombatMath.IsSameGroup(vch, victim)
                    && Roll.Range(_random, 0, count) == 0)
                {
                    target = vch;
                    count++;
                }
            }

            if (target is not null)
            {
                Act.Write(ContextFor(rch), "{Rscreams and attacks!{x", ActTarget.ToRoom);
                MultiHit(rch, target, AttackTable.TypeUndefined);
            }
        }
    }

    private void GroupGain(Character ch, Character victim)
    {
        if (ReferenceEquals(victim, ch) || ch.InRoom is not Room room)
        {
            return;
        }

        int members = 0;
        int groupLevels = 0;

        foreach (Character gch in Occupants(room))
        {
            if (CombatMath.IsSameGroup(gch, ch))
            {
                members++;
                groupLevels += gch.IsNpc ? gch.Level / 2 : gch.Level;
            }
        }

        if (members == 0)
        {
            members = 1;
            groupLevels = ch.Level;
        }

        _ = members;

        Span<char> buffer = stackalloc char[MessageBufferLength];

        foreach (Character gch in Occupants(room))
        {
            if (!CombatMath.IsSameGroup(gch, ch) || gch.IsNpc)
            {
                continue;
            }

            int experience = KillReward.Compute(gch, victim, groupLevels, _random);

            PhraseBuilder phrase = new(buffer);
            phrase.Append("{BYou receive {W");
            phrase.Append(experience);
            phrase.Append("{B experience points.{x");
            SendToCharacter.WriteLine(ContextFor(gch), phrase.Text);

            ExperienceGrant grant = Experience.Grant(gch, experience, _random);
            LevelUps.Announce(ContextFor(gch), gch, grant);

            ZapMisalignedObjects(ch);
        }
    }

    private void ZapMisalignedObjects(Character ch)
    {
        AlignmentBand alignment = CombatMath.AlignmentOf(ch);
        GameObject? item = ch.Carrying;

        while (item is not null)
        {
            GameObject? next = item.NextContent;

            if (item.WearLoc != WearSlots.None)
            {
                ExtraFlags flags = item.ExtraFlags;
                bool misaligned =
                    ((flags & ExtraFlags.AntiEvil) != 0 && alignment == AlignmentBand.Evil)
                    || ((flags & ExtraFlags.AntiGood) != 0 && alignment == AlignmentBand.Good)
                    || ((flags & ExtraFlags.AntiNeutral) != 0 && alignment == AlignmentBand.Neutral);

                if (misaligned && ch.InRoom is Room room)
                {
                    Act.Write(ContextFor(ch), "{cYou are {Wzapped{c by $p.{x", ActTarget.ToChar, null, item);
                    Act.Write(ContextFor(ch), "$n is {Wzapped{x by $p.", ActTarget.ToRoom, null, item);
                    item.MoveToRoom(room);
                }
            }

            item = next;
        }
    }

    private void WimpOut(Character victim, int dam)
    {
        bool mayFlee = victim.Wait < PulseViolence / 2;

        if (!mayFlee)
        {
            return;
        }

        if (victim.IsNpc)
        {
            bool scared = (victim.Act & ActFlags.Wimpy) != 0
                && Roll.Bits(_random, 2) == 0
                && victim.Vitals.Hit < victim.Vitals.MaxHit / 5;

            bool abandoned = (victim.AffectedBy & AffectedBy.Charm) != 0
                && victim.Master is not null
                && !ReferenceEquals(victim.Master.InRoom, victim.InRoom);

            if (dam > 0 && (scared || abandoned))
            {
                Flee(victim);
            }

            return;
        }

        if (victim.Vitals.Hit > 0 && victim.Vitals.Hit <= victim.Wimpy)
        {
            Flee(victim);
        }
    }

    private void WritePositionMessage(Character victim, int dam, bool legacy)
    {
        CommandContext context = ContextFor(victim);

        switch (victim.Position)
        {
            case Positions.Mortal:
                Act.Write(
                    context,
                    "{c$n is mortally wounded, and will die soon, if not aided.{x",
                    ActTarget.ToRoom);
                SendToCharacter.WriteLine(
                    context,
                    "{cYou are mortally wounded, and will die soon, if not aided.{x");
                break;

            case Positions.Incap:
                Act.Write(
                    context,
                    "{c$n is incapacitated and will slowly die, if not aided.{x",
                    ActTarget.ToRoom);
                SendToCharacter.WriteLine(
                    context,
                    legacy
                        ? "{cYou are incapacitated and will slowly {Rdie{c, if not aided.{x"
                        : "{cYou are incapacitated and will slowly {z{Rdie{x{c, if not aided.{x");
                break;

            case Positions.Stunned:
                Act.Write(
                    context,
                    "{c$n is stunned, but will probably recover.{x",
                    ActTarget.ToRoom);
                SendToCharacter.WriteLine(context, "{cYou are stunned, but will probably recover.{x");
                break;

            case Positions.Dead:
                Act.Write(context, "{c$n is {CDEAD!!{x", ActTarget.ToRoom);
                SendToCharacter.WriteLine(context, "{cYou have been {RKILLED!!{x");
                break;

            default:
                if (dam > victim.Vitals.MaxHit / 4)
                {
                    SendToCharacter.WriteLine(context, "{cThat really did {RHURT!{x");
                }

                if (victim.Vitals.Hit < victim.Vitals.MaxHit / 4)
                {
                    SendToCharacter.WriteLine(context, "{cYou sure are {z{RBLEEDING!{x");
                }

                break;
        }
    }

    private bool CheckParry(Character ch, Character victim)
    {
        if (!victim.IsAwake)
        {
            return false;
        }

        int chance = CombatMath.SkillPercent(victim, CombatSkills.Parry) / 2;

        if (victim.GetEquipment(WearSlots.Wield) is null)
        {
            if (!victim.IsNpc)
            {
                return false;
            }

            chance /= 2;
        }

        if (victim.Vitals.Stun > 0)
        {
            return false;
        }

        if (!Visibility.CanSee(ch, victim, _world))
        {
            chance /= 2;
        }

        if (Roll.Percent(_random) >= chance + victim.Level - ch.Level)
        {
            return false;
        }

        Act.Write(ContextFor(ch), "{iYou parry $n's attack.{x", ActTarget.ToVictim, victim);
        Act.Write(ContextFor(ch), "{h$N parries your attack.{x", ActTarget.ToChar, victim);
        SkillImprove.Check(ContextFor(victim), victim, CombatSkills.Parry, true, DefenceMultiplier);
        return true;
    }

    private bool CheckShieldBlock(Character ch, Character victim)
    {
        if (!victim.IsAwake)
        {
            return false;
        }

        int chance = (CombatMath.SkillPercent(victim, CombatSkills.ShieldBlock) / 5) + 3;

        if (victim.GetEquipment(WearSlots.Shield) is null)
        {
            return false;
        }

        if (Roll.Percent(_random) >= chance + victim.Level - ch.Level)
        {
            return false;
        }

        if (victim.Vitals.Stun > 0)
        {
            return false;
        }

        Act.Write(
            ContextFor(ch),
            "{iYou block $n's attack with your shield.{x",
            ActTarget.ToVictim,
            victim);
        Act.Write(
            ContextFor(ch),
            "{h$N blocks your attack with a shield.{x",
            ActTarget.ToChar,
            victim);
        SkillImprove.Check(ContextFor(victim), victim, CombatSkills.ShieldBlock, true, DefenceMultiplier);
        return true;
    }

    private bool CheckDodge(Character ch, Character victim)
    {
        if (!victim.IsAwake)
        {
            return false;
        }

        int chance = CombatMath.SkillPercent(victim, CombatSkills.Dodge) / 2;

        if (!Visibility.CanSee(victim, ch, _world))
        {
            chance /= 2;
        }

        if (Roll.Percent(_random) >= chance + victim.Level - ch.Level)
        {
            return false;
        }

        if (victim.Vitals.Stun > 0)
        {
            return false;
        }

        Act.Write(ContextFor(ch), "{iYou dodge $n's attack.{x", ActTarget.ToVictim, victim);
        Act.Write(ContextFor(ch), "{h$N dodges your attack.{x", ActTarget.ToChar, victim);
        SkillImprove.Check(ContextFor(victim), victim, CombatSkills.Dodge, true, DefenceMultiplier);
        return true;
    }

    /// <summary>
    /// The auto-loot, auto-gold, and auto-sacrifice tail of <c>damage</c>.
    /// </summary>
    /// <param name="ch">Killer, a player.</param>
    /// <param name="victim">Character that died, a mobile.</param>
    /// <remarks>
    /// These three flags save a player from typing the same three commands after every kill.
    /// The order matters: auto-loot takes everything, auto-gold takes only the coins and only
    /// when auto-loot is off, and auto-sacrifice burns the body unless auto-loot left treasure
    /// in it.
    /// </remarks>
    private void AutoLoot(Character ch, Character victim)
    {
        if (!victim.IsNpc || ch.InRoom is not Room room)
        {
            return;
        }

        GameObject? corpse = ObjectSearch.FindInList(ch, room.Contents, "corpse");

        if (corpse is null)
        {
            return;
        }

        ulong flags = (ulong)ch.Act;
        bool autoLoot = (flags & (ulong)PlayerFlags.AutoLoot) != 0;
        bool autoGold = (flags & (ulong)PlayerFlags.AutoGold) != 0;
        bool autoSac = (flags & (ulong)PlayerFlags.AutoSac) != 0;

        if (autoLoot && corpse.Contains is not null)
        {
            GetCommand.Execute(ContextFor(ch), "all corpse");
        }

        if (autoGold && !autoLoot && corpse.Contains is not null)
        {
            GetCommand.Execute(ContextFor(ch), "all.gcash corpse");
        }

        if (!autoSac)
        {
            return;
        }

        if (autoLoot && corpse.Contains is not null)
        {
            return;
        }

        SacrificeCommand.Execute(ContextFor(ch), "corpse");
    }

    /// <summary>
    /// Turns a body into a corpse, the <c>make_corpse</c> port from <c>fight.c:2386</c>.
    /// </summary>
    /// <param name="victim">Character that died.</param>
    /// <param name="killer">Character that killed them, or null.</param>
    /// <remarks>
    /// <para>
    /// Everything the body carried moves into the corpse, with potions and scrolls given a
    /// decay timer, and a mobile's purse moves in whole while a player's is halved and only
    /// when the death was a clan kill. The corpse itself takes its name from the body, which
    /// is why an object needs per-instance text.
    /// </para>
    /// <para>
    /// A mobile with <c>ACT_NO_BODY</c> leaves no corpse. Its belongings drop where it fell,
    /// or vanish with it when it also carries <c>ACT_NB_DROP</c>.
    /// </para>
    /// <para>
    /// Stock marked <c>ITEM_INVENTORY</c> is destroyed rather than buried, and an object in the
    /// float slot never reaches the corpse: it falls to the floor, or evaporates when it also
    /// carries <c>ITEM_ROT_DEATH</c>.
    /// </para>
    /// </remarks>
    public void MakeCorpse(Character victim, Character? killer)
    {
        ArgumentNullException.ThrowIfNull(victim);

        Room? room = victim.InRoom;

        if (room is null)
        {
            return;
        }

        if (victim.IsNpc && (victim.Act & ActFlags.NoBody) != 0)
        {
            if ((victim.Act & ActFlags.NoBodyDrop) != 0)
            {
                MoveCarriedToRoom(victim, room);
            }

            return;
        }

        int vnum = victim.IsNpc ? ObjectVnums.CorpseNpc : ObjectVnums.CorpsePlayer;

        if (_world.GetObjectPrototype(vnum) is not ObjectData prototype)
        {
            // No corpse prototype in this world: the belongings simply fall where they fell.
            MoveCarriedToRoom(victim, room);
            return;
        }

        GameObject corpse = GameObject.FromPrototype(prototype);
        corpse.Timer = victim.IsNpc ? Roll.Range(_random, 3, 6) : Roll.Range(_random, 25, 40);
        corpse.Cost = 0;
        corpse.Level = victim.Level;

        string name = victim.IsNpc ? victim.ShortDescription : victim.Name;

        corpse.ShortDescription = Fill(corpse.ShortDescription, name);
        corpse.Description = Fill(corpse.Description, name);
        corpse.Keywords = Fill(corpse.Keywords, name);

        _world.AddGameObject(corpse);

        if (victim.IsNpc)
        {
            if (victim.Currency.Platinum > 0 || victim.Currency.Gold > 0 || victim.Currency.Silver > 0)
            {
                if (MoneyFactory.Create(_world, victim.Currency) is GameObject coins)
                {
                    _world.AddGameObject(coins);
                    corpse.AddContent(coins);
                }

                victim.Currency = Currency.Zero;
            }
        }
        else
        {
            victim.Act &= ~(ActFlags)PlayerFlags.CanLoot;
            corpse.Owner = victim.Name;

            if (ClanTable.IsClan(victim))
            {
                corpse.Killer = killer?.Name ?? "";

                Currency half = new(victim.Currency.Platinum / 2, victim.Currency.Gold / 2, victim.Currency.Silver / 2);

                if (half.Platinum > 0 || half.Gold > 0 || half.Silver > 0)
                {
                    if (MoneyFactory.Create(_world, half) is GameObject coins)
                    {
                        _world.AddGameObject(coins);
                        corpse.AddContent(coins);
                    }

                    victim.Currency -= half;
                }
            }
        }

        GameObject? item = victim.Carrying;

        while (item is not null)
        {
            GameObject? next = item.NextContent;
            bool floating = item.WearLoc == WearSlots.Float;

            // The object leaves the body whatever happens to it next, so the slot it held is
            // cleared here rather than left on an object that now sits in a corpse.
            item.WearLoc = WearSlots.None;

            if (item.Prototype.ItemType == ItemTypes.Potion)
            {
                item.Timer = Roll.Range(_random, 500, 1000);
            }
            else if (item.Prototype.ItemType == ItemTypes.Scroll)
            {
                item.Timer = Roll.Range(_random, 1000, 2500);
            }

            if ((item.ExtraFlags & ExtraFlags.RotDeath) != 0 && !floating)
            {
                item.Timer = Roll.Range(_random, 5, 10);
                item.ExtraFlags &= ~ExtraFlags.RotDeath;
            }

            item.ExtraFlags &= ~ExtraFlags.VisDeath;

            if ((item.ExtraFlags & ExtraFlags.Inventory) != 0)
            {
                // Stock the prototype hands out forever is not worth looting, so it is
                // destroyed rather than buried.
                item.Detach();
                _world.RemoveGameObject(item);
            }
            else if (floating)
            {
                Evaporate(victim, room, item);
            }
            else
            {
                corpse.AddContent(item);
            }

            item = next;
        }

        room.AddObject(corpse);
    }

    /// <summary>
    /// Handles a floating object at a death, the <c>WEAR_FLOAT</c> branch of <c>make_corpse</c>.
    /// </summary>
    /// <param name="victim">Character that died.</param>
    /// <param name="room">Room the body fell in.</param>
    /// <param name="item">Floating object.</param>
    /// <remarks>
    /// A floating object never goes into the corpse, so it falls to the floor instead. One
    /// carrying <c>ITEM_ROT_DEATH</c> evaporates, and its contents are scattered first, which
    /// is the source's way of making a conjured weapon worthless to loot.
    /// </remarks>
    private void Evaporate(Character victim, Room room, GameObject item)
    {
        if ((item.ExtraFlags & ExtraFlags.RotDeath) == 0)
        {
            Act.Write(ContextFor(victim), "$p falls to the floor.", ActTarget.ToRoom, null, item);
            item.MoveToRoom(room);
            return;
        }

        CommandContext context = ContextFor(victim);

        if (item.Contains is not null)
        {
            Act.Write(
                context,
                "$p evaporates,scattering its contents.",
                ActTarget.ToRoom,
                null,
                item);

            GameObject? content = item.Contains;

            while (content is not null)
            {
                GameObject? nextContent = content.NextContent;
                content.MoveToRoom(room);
                content = nextContent;
            }
        }
        else
        {
            Act.Write(context, "$p evaporates.", ActTarget.ToRoom, null, item);
        }

        item.Detach();
        _world.RemoveGameObject(item);
    }

    /// <summary>
    /// The room's death cry, the <c>death_cry</c> port from <c>fight.c:2534</c>.
    /// </summary>
    /// <param name="victim">Character that died.</param>
    /// <remarks>
    /// <para>
    /// The line the room hears is picked from a table that depends on the body: a mobile with
    /// a body gets the full table, a player only past level nineteen, and everyone else hears
    /// the plain cry. The table often names a body part, which then lands on the floor as an
    /// object, and neighbouring rooms hear a muffled version.
    /// </para>
    /// <para>
    /// Deferred: the food-to-trash conversion for a body part cut from something inedible,
    /// which needs a per-instance item type that <see cref="GameObject"/> does not carry.
    /// </para>
    /// </remarks>
    public void DeathCry(Character victim)
    {
        ArgumentNullException.ThrowIfNull(victim);

        CommandContext context = ContextFor(victim);

        ReadOnlySpan<char> message = "You hear $n's death cry.";
        int vnum = 0;

        bool rollTable = (victim.IsNpc && (victim.Act & ActFlags.NoBody) == 0)
            || (!victim.IsNpc && victim.Level > 19);

        if (rollTable)
        {
            (message, vnum) = BodyCry(victim, Roll.Bits(_random, 4));
        }

        Act.Write(context, message, ActTarget.ToRoom);

        if (vnum == 0 && (victim.Act & ActFlags.NoBody) == 0)
        {
            // A second roll decides whether a pool of blood appears under the body.
            int again = Roll.Bits(_random, 4);
            vnum = again % 2 == 1 ? ObjectVnums.Blood : 0;
        }

        if (vnum != 0)
        {
            DropBodyPart(victim, vnum);
        }

        ReadOnlySpan<char> cry = victim.IsNpc
            ? "You hear something's death cry."
            : "You hear someone's death cry.";

        if (victim.InRoom is not Room room)
        {
            return;
        }

        for (int door = 0; door < 6; door++)
        {
            if (room.Exits[door]?.ToRoom is not Room neighbour || ReferenceEquals(neighbour, room))
            {
                continue;
            }

            Act.WriteToRoom(context, neighbour, cry, ActTarget.ToRoom);
        }
    }

    private (string Message, int Vnum) BodyCry(Character victim, int roll) => roll switch
    {
        0 => ("$n hits the ground ... DEAD.", ObjectVnums.Blood),
        1 => ("$n splatters blood on your armor.", ObjectVnums.Blood),
        2 when HasPart(victim, PartFlags.Guts) => ("$n spills $s guts all over the floor.", ObjectVnums.Guts),
        3 when HasPart(victim, PartFlags.Head) => ("$n's severed head plops on the ground.", ObjectVnums.SeveredHead),
        4 when HasPart(victim, PartFlags.Heart) => ("$n's heart is torn from $s chest.", ObjectVnums.TornHeart),
        5 when HasPart(victim, PartFlags.Arms) => ("$n's arm is sliced from $s dead body.", ObjectVnums.SlicedArm),
        6 when HasPart(victim, PartFlags.Legs) => ("$n's leg is sliced from $s dead body.", ObjectVnums.SlicedLeg),
        7 when HasPart(victim, PartFlags.Brains) =>
            ("$n's head is shattered, and $s brains splash all over you.", ObjectVnums.Brains),
        8 or 9 => ("$n hits the ground ... DEAD.", ObjectVnums.Blood),
        10 when HasPart(victim, PartFlags.Head) => ("$n's severed head plops on the ground.", ObjectVnums.SeveredHead),
        11 when HasPart(victim, PartFlags.Heart) => ("$n's heart is torn from $s chest.", ObjectVnums.TornHeart),
        12 when HasPart(victim, PartFlags.Arms) => ("$n's arm is sliced from $s dead body.", ObjectVnums.SlicedArm),
        13 when HasPart(victim, PartFlags.Legs) => ("$n's leg is sliced from $s dead body.", ObjectVnums.SlicedLeg),
        14 when HasPart(victim, PartFlags.Brains) =>
            ("$n's head is shattered, and $s brains splash all over you.", ObjectVnums.Brains),
        _ => ("You hear $n's death cry.", 0),
    };

    private static bool HasPart(Character victim, PartFlags part) => (victim.Parts & part) != 0;

    private void DropBodyPart(Character victim, int vnum)
    {
        if (_world.GetObjectPrototype(vnum) is not ObjectData prototype || victim.InRoom is not Room room)
        {
            return;
        }

        GameObject part = GameObject.FromPrototype(prototype);
        string name = victim.IsNpc ? victim.ShortDescription : victim.Name;

        part.Timer = vnum == ObjectVnums.Blood
            ? Roll.Range(_random, 1, 4)
            : victim.IsNpc ? Roll.Range(_random, 4, 7) : Roll.Range(_random, 12, 18);

        part.ShortDescription = Fill(part.ShortDescription, name);
        part.Description = Fill(part.Description, name);
        part.Keywords = Fill(part.Keywords, name);
        part.Value[4] = victim.IsNpc ? 0 : 1;

        // A part cut from a poisonous body poisons whoever eats it.
        if (part.Prototype.ItemType == ItemTypes.Food && (victim.Form & FormFlags.Poison) != 0)
        {
            part.Value[3] = 1;
        }

        _world.AddGameObject(part);
        room.AddObject(part);
    }

    private void MoveCarriedToRoom(Character victim, Room room)
    {
        GameObject? item = victim.Carrying;

        while (item is not null)
        {
            GameObject? next = item.NextContent;

            if (item.Prototype.ItemType == ItemTypes.Potion)
            {
                item.Timer = Roll.Range(_random, 500, 1000);
            }
            else if (item.Prototype.ItemType == ItemTypes.Scroll)
            {
                item.Timer = Roll.Range(_random, 1000, 2500);
            }

            if ((item.ExtraFlags & ExtraFlags.RotDeath) != 0)
            {
                item.Timer = Roll.Range(_random, 5, 10);
                item.ExtraFlags &= ~ExtraFlags.RotDeath;
            }

            item.ExtraFlags &= ~ExtraFlags.VisDeath;

            if ((item.ExtraFlags & ExtraFlags.Inventory) != 0)
            {
                item.Detach();
                _world.RemoveGameObject(item);
                item = next;
                continue;
            }

            item.MoveToRoom(room);
            item = next;
        }
    }

    private static string Fill(string template, string name)
    {
        int placeholder = template.IndexOf("%s", StringComparison.Ordinal);

        return placeholder < 0
            ? template
            : string.Concat(template[..placeholder], name, template[(placeholder + 2)..]);
    }

    private void DropCarried(Character victim)
    {
        Room? room = victim.InRoom;
        GameObject? item = victim.Carrying;

        while (item is not null)
        {
            GameObject? next = item.NextContent;

            if (room is not null)
            {
                item.MoveToRoom(room);
            }
            else
            {
                item.Detach();
                _world.RemoveGameObject(item);
            }

            item = next;
        }
    }

    private static IEnumerable<Character> Occupants(Room room)
    {
        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            yield return other;
        }
    }
}
