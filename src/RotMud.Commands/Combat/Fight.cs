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
/// The tail of <c>one_hit</c> is split across collaborators rather than left out: the five
/// weapon procs and the elemental effects are <c>Fight.Procs.cs</c> and <c>Effects.cs</c>, the
/// round, its shield reflections, and <c>mob_hit</c> are <see cref="CombatRound"/>, the damage
/// arithmetic is <see cref="DamageCalculator"/>, and corpses, the death cry, the loot rights, the
/// body-part conversion, and the autoloot tail are <see cref="DeathHandler"/>. The MobProg
/// triggers are <c>Triggers.cs</c>, the staff lines go through <c>WiznetBroadcast</c>, and the
/// combat skills and assist ladder stay on this facade.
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

    /// <summary>Learning multiplier for a defence that worked.</summary>
    private const int DefenceMultiplier = 6;

    /// <summary>Learning multiplier for the skills a character learns quickly from using.</summary>
    private const int SkillMultiplier = 1;

    /// <summary>Learning multiplier for dirt kicking, which is harder to learn from.</summary>
    private const int DirtMultiplier = 2;

    /// <summary>Learning multiplier for gouging, which is as hard to learn from as dirt.</summary>
    private const int GougeMultiplier = 2;

    /// <summary>Learning multiplier for a berserk attempt.</summary>
    private const int BerserkMultiplier = 2;

    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly Random _random;
    private readonly CombatRound _round;
    private readonly DeathHandler _death;
    private readonly FleeHandler _flee;

    /// <summary>Creates an engine bound to one world and one output path.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="sink">Text sink for every message the engine sends.</param>
    /// <param name="random">Gameplay generator; production passes <see cref="GameplayRandom.Shared"/>.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public Fight(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);

        _world = world;
        _sink = sink;
        _random = random;
        _round = new CombatRound(this, world, random);
        _death = new DeathHandler(this, world, random);
        _flee = new FleeHandler(this, random);
    }

    /// <summary>Runs one combat round for every character that is fighting.</summary>
    public void ViolenceUpdate() => _round.ViolenceUpdate();

    /// <summary>Runs one character's attacks for a round.</summary>
    /// <param name="ch">Attacker.</param>
    /// <param name="victim">Target.</param>
    /// <param name="damageType">Skill slot, <c>TYPE_HIT</c> offset, or <see cref="AttackTable.TypeUndefined"/>.</param>
    public void MultiHit(Character ch, Character victim, int damageType) =>
        _round.MultiHit(ch, victim, damageType);

    /// <summary>One blow, the <c>one_hit</c> port.</summary>
    /// <param name="ch">Attacker.</param>
    /// <param name="victim">Target.</param>
    /// <param name="damageType">Skill slot, <c>TYPE_HIT</c> offset, or <see cref="AttackTable.TypeUndefined"/>.</param>
    /// <param name="secondary">Whether the blow uses the secondary weapon.</param>
    public void OneHit(Character ch, Character victim, int damageType, bool secondary) =>
        _round.OneHit(ch, victim, damageType, secondary);

    /// <summary>Ends a life, the <c>raw_kill</c> port.</summary>
    /// <param name="victim">Character that died.</param>
    /// <param name="killer">Character that killed them, or null.</param>
    public void RawKill(Character victim, Character? killer) => _death.RawKill(victim, killer);

    /// <summary>Turns a body into a corpse, the <c>make_corpse</c> port.</summary>
    /// <param name="victim">Character that died.</param>
    /// <param name="killer">Character that killed them, or null.</param>
    public void MakeCorpse(Character victim, Character? killer) => _death.MakeCorpse(victim, killer);

    /// <summary>The room's death cry, the <c>death_cry</c> port.</summary>
    /// <param name="victim">Character that died.</param>
    public void DeathCry(Character victim) => _death.DeathCry(victim);

    /// <summary>Runs away, the <c>do_flee</c> body.</summary>
    /// <param name="ch">Character fleeing.</param>
    public void Flee(Character ch) => _flee.Flee(ch);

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

        if (ch.OnQuest)
        {
            SendToCharacter.WriteLine(context, "Not while you are on a quest.");
            return true;
        }

        if (victim.OnQuest)
        {
            SendToCharacter.WriteLine(context, "They are on a quest, leave them alone.");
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
            || ch.OnQuest
            || victim.OnQuest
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

                    // A mobile that has just been engaged gets its kill trigger, which is how
                    // a program reacts to being attacked rather than to attacking.
                    if (victim.IsNpc && Triggers.Has(victim, MobProgTrigger.Kill))
                    {
                        Triggers.Percent(ContextFor(victim), victim, ch, null, null, MobProgTrigger.Kill);
                    }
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
                    _round.MultiHit(ch, master, AttackTable.TypeUndefined);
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

        dam = DamageCalculator.Modify(dam, ch, victim);

        if (damageType >= AttackTable.TypeHit && ch is not null && !ReferenceEquals(ch, victim))
        {
            if (CheckParry(ch, victim) || CheckDodge(ch, victim) || CheckShieldBlock(ch, victim))
            {
                return false;
            }
        }

        DamageCalculator.ImmunityResult immunity = DamageCalculator.ApplyImmunity(dam, victim, damageClass);
        dam = immunity.Damage;
        bool immune = immunity.Immune;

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

            // The death trigger runs before the body is torn down, and the source stands the
            // victim up first so a program reading `pos` sees a living mobile.
            if (victim.IsNpc && Triggers.Has(victim, MobProgTrigger.Death))
            {
                victim.Position = Positions.Standing;
                Triggers.Percent(ContextFor(victim), victim, ch, null, null, MobProgTrigger.Death);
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

            WiznetLines.Toasted(_world, _sink, victim, ch);

            _death.RawKill(victim, ch);

            if (ch is not null
                && !ReferenceEquals(ch, victim)
                && !ch.IsNpc
                && (!ClanTable.IsSameClan(ch, victim) || ClanTable.At(victim.Clan).Independent))
            {
                victim.Act &= ~(ActFlags)PlayerFlags.Twit;
            }

            if (ch is not null && !ch.IsNpc)
            {
                _death.AutoLoot(ch, victim);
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

    internal CommandContext ContextFor(Character character) => new(character, _world, _sink, _random);

    private void GroupGain(Character ch, Character victim)
    {
        if (ReferenceEquals(victim, ch) || ch.InRoom is not Room room)
        {
            return;
        }

        int members = 0;
        int groupLevels = 0;

        for (Character? gch = room.People; gch is not null; gch = gch.NextInRoom)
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

        for (Character? gch = room.People; gch is not null; gch = gch.NextInRoom)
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

            ExperienceGrant grant = Experience.Grant(gch, experience, _random, ContextFor(gch).World.NowSeconds);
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
}
