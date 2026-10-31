// Ported from RoT 1.4 (ROT1_4Src/src/special.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using SpellBook = RotMud.Commands.Spells.Spells;
using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Specials;

/// <summary>
/// The twenty five mobile special procedures of <c>special.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A procedure is offered the mobile once per <c>PULSE_MOBILE</c>, after the charmed and
/// empty-area checks and before the scavenge and wander rolls, and answers whether the mobile
/// is done for the pulse. Returning true is what stops a dragon from wandering off mid-fight:
/// the breath itself does not touch the mobile's position.
/// </para>
/// <para>
/// The families are as the source wrote them. Six breed of dragon share one body
/// (<see cref="Dragon"/>) and five casters share one shape (pick a roll, pick a spell, mind the
/// level floor). The rest are one-off oddities: a mayor walking a hard-coded route, a dog
/// relieving itself, a troll and an ogre goading each other into a brawl.
/// </para>
/// </remarks>
public static class SpecProcs
{
    /// <summary><c>MOB_VNUM_PATROLMAN</c>: the mobile a troll or an ogre will not fight.</summary>
    private const int PatrolmanVnum = 2106;

    /// <summary><c>MOB_VNUM_CLAYTON</c>: the child <c>spec_boaz</c> protects.</summary>
    private const int ClaytonVnum = 10009;

    /// <summary><c>GROUP_VNUM_TROLLS</c>.</summary>
    private const int TrollGroup = 2100;

    /// <summary><c>GROUP_VNUM_OGRES</c>.</summary>
    private const int OgreGroup = 2101;

    /// <summary><c>OBJ_VNUM_WHISTLE</c>: what a patrolman blows to call the watch.</summary>
    private const int WhistleVnum = 2116;

    /// <summary>Alignment a guard's victim must beat to be the most evil in the room.</summary>
    private const int GuardWorstAlignment = 300;

    /// <summary>The routine behind a procedure, or null for <see cref="SpecFun.None"/>.</summary>
    /// <param name="function">Procedure.</param>
    /// <returns>The routine, or <see langword="null"/>.</returns>
    public static SpecProc? Find(SpecFun function) => function switch
    {
        SpecFun.Boaz => Boaz,
        SpecFun.BreathAny => BreathAny,
        SpecFun.BreathAcid => BreathAcid,
        SpecFun.BreathFire => BreathFire,
        SpecFun.BreathFrost => BreathFrost,
        SpecFun.BreathGas => BreathGas,
        SpecFun.BreathLightning => BreathLightning,
        SpecFun.CastAdept => CastAdept,
        SpecFun.CastCleric => CastCleric,
        SpecFun.CastJudge => CastJudge,
        SpecFun.CastMage => CastMage,
        SpecFun.CastUndead => CastUndead,
        SpecFun.CastClanAdept => CastClanAdept,
        SpecFun.Executioner => Executioner,
        SpecFun.Fido => Fido,
        SpecFun.Guard => Guard,
        SpecFun.Janitor => Janitor,
        SpecFun.Mayor => Mayor,
        SpecFun.Poison => Poison,
        SpecFun.Thief => Thief,
        SpecFun.Nasty => Nasty,
        SpecFun.TrollMember => TrollMember,
        SpecFun.OgreMember => OgreMember,
        SpecFun.Patrolman => Patrolman,
        SpecFun.DogPee => DogPee,
        _ => null,
    };

    /// <summary>
    /// Runs the mobile's own procedure, the two lines <c>mobile_update</c> spends on it.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the mobile is done for this pulse; false when it has no procedure.</returns>
    public static bool Run(in SpecContext context)
    {
        if (context.Mobile.Prototype is not MobileData prototype
            || Find(prototype.SpecFun) is not SpecProc routine)
        {
            return false;
        }

        return routine(context);
    }

    /// <summary>Swings one round at a target, the source's <c>multi_hit(ch, victim, TYPE_UNDEFINED)</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="victim">Character the mobile has decided to hit.</param>
    private static void Brawl(in SpecContext context, Character victim)
    {
        context.Fight.MultiHit(context.Mobile, victim, AttackTable.TypeUndefined);
    }

    /// <summary>
    /// The <c>spec_boaz</c> routine: a shopping trip out of a bad situation comedy, which does
    /// nothing at all unless one of two rolls lands and only ever talks.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the hour was spent.</returns>
    private static bool Boaz(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (!IsFree(ch))
        {
            return false;
        }

        bool found = false;
        Character? victim = null;
        int count = 0;

        for (Character? other = ch.InRoom!.People; other is not null; other = other.NextInRoom)
        {
            if (!other.IsNpc)
            {
                found = true;
            }

            if (!other.IsNpc || ReferenceEquals(other, ch))
            {
                continue;
            }

            if (other.Prototype?.Vnum == ClaytonVnum)
            {
                if (Roll.Range(context.Random, 0, count) == 0)
                {
                    victim = other;
                }

                count++;
            }
        }

        if (!found || victim is null)
        {
            return false;
        }

        // The first switch assigns the word "blank" rather than a line, and its only effect is
        // to abandon the procedure on seven rolls out of ten. Kept as the gate it is.
        if (Roll.Range(context.Random, 0, 9) is not (2 or 5))
        {
            return false;
        }

        switch (Roll.Range(context.Random, 0, 9))
        {
            case 0:
                Act.Write(context.Commands, "$n yells '{aLeave me alone!{x'", ActTarget.ToAll, victim);
                break;

            case 1:
                Act.Write(context.Commands, "With a scream of rage, $n attacks $N.", ActTarget.ToAll, victim);
                break;

            case 2:
                Act.Write(context.Commands, "$n shouts '{aStop that! Stop that!{x' and attacks.", ActTarget.ToAll, victim);
                break;

            case 4:
                Act.Write(context.Commands, "$n snorts a line of cocaine.", ActTarget.ToAll, victim);
                break;

            case 5:
                Act.Write(context.Commands, "$n yells '{aGet out!{x'", ActTarget.ToAll, victim);
                break;

            case 6:
                Act.Write(context.Commands, "$n shouts '{aLeave mommy alone, you little shit!{x'", ActTarget.ToAll, victim);
                break;

            case 7:
                Act.Write(context.Commands, "$n lights up another cigarette.", ActTarget.ToAll, victim);
                break;

            default:
                break;
        }

        switch (Roll.Range(context.Random, 0, 8))
        {
            case 0:
                Act.Write(
                    context.Commands,
                    "$n yanks $N up by the arm and throws him through the door.",
                    ActTarget.ToAll,
                    victim);
                break;

            case 1:
                Act.Write(context.Commands, "$n slaps $N across the face.", ActTarget.ToAll, victim);
                break;

            case 3:
                Act.Write(context.Commands, "$n throws $N onto the couch.", ActTarget.ToAll, victim);
                break;

            case 5:
                Act.Write(context.Commands, "$n spanks $N.", ActTarget.ToAll, victim);
                break;

            case 6:
                Act.Write(context.Commands, "$n sits down and ignores $N.", ActTarget.ToAll, victim);
                break;

            default:
                break;
        }

        switch (Roll.Range(context.Random, 0, 6))
        {
            case 0:
                Act.Write(context.Commands, "$N screams at $n.", ActTarget.ToAll, victim);
                break;

            case 1:
                Act.Write(context.Commands, "$N screams in pain.", ActTarget.ToAll, victim);
                break;

            case 2:
                Act.Write(context.Commands, "$N lies down and cries.", ActTarget.ToAll, victim);
                break;

            case 3:
                Act.Write(context.Commands, "$N steals his mommy's cigarettes.", ActTarget.ToAll, victim);
                break;

            case 4:
                Act.Write(context.Commands, "$N screams in agony!", ActTarget.ToAll, victim);
                break;

            case 5:
                Act.Write(context.Commands, "$N starts wailing at the top of his lungs.", ActTarget.ToAll, victim);
                break;

            case 6:
                Act.Write(
                    context.Commands,
                    "$N runs to you to get away from his mommy.",
                    ActTarget.ToAll,
                    victim);
                break;

            default:
                break;
        }

        return true;
    }

    /// <summary>Runs <c>spec_troll_member</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a brawl started.</returns>
    private static bool TrollMember(in SpecContext context) =>
        Member(
            context,
            OgreGroup,
            "With a scream of rage, $n attacks $N.",
            "$n says '{aWhat's slimy Ogre trash like you doing around here?{x'");

    /// <summary>Runs <c>spec_ogre_member</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a brawl started.</returns>
    /// <remarks>
    /// The source's case 1 carries a stray closing apostrophe, so the room reads
    /// <c>... attacks you.'</c>. Kept, because it is what a player sees.
    /// </remarks>
    private static bool OgreMember(in SpecContext context) =>
        Member(
            context,
            TrollGroup,
            "With a scream of rage, $n attacks $N.'",
            "$n says '{aWhat's Troll filth like you doing around here?{x'");

    /// <summary>
    /// The shared body of the troll and the ogre, which differ only in which group they hate
    /// and in two of the seven lines.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="enemyGroup">Group number the mobile picks a fight with.</param>
    /// <param name="scream">Second line of the seven.</param>
    /// <param name="taunt">Third line of the seven.</param>
    /// <returns>Whether a brawl started.</returns>
    private static bool Member(in SpecContext context, int enemyGroup, string scream, string taunt)
    {
        Character ch = context.Mobile;

        if (!IsFree(ch))
        {
            return false;
        }

        Character? victim = null;
        int count = 0;

        for (Character? other = ch.InRoom!.People; other is not null; other = other.NextInRoom)
        {
            if (!other.IsNpc || ReferenceEquals(other, ch))
            {
                continue;
            }

            // The watch is standing right there, so nobody starts anything.
            if (other.Prototype?.Vnum == PatrolmanVnum)
            {
                return false;
            }

            if (other.Prototype?.Group == enemyGroup
                && ch.Level > other.Level - 2
                && !context.Fight.IsSafe(ch, other))
            {
                if (Roll.Range(context.Random, 0, count) == 0)
                {
                    victim = other;
                }

                count++;
            }
        }

        if (victim is null)
        {
            return false;
        }

        switch (Roll.Range(context.Random, 0, 6))
        {
            case 0:
                Act.Write(
                    context.Commands,
                    "$n yells '{aI've been looking for you, punk!{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 1:
                Act.Write(context.Commands, scream, ActTarget.ToAll, victim);
                break;

            case 2:
                Act.Write(context.Commands, taunt, ActTarget.ToAll, victim);
                break;

            case 3:
                Act.Write(
                    context.Commands,
                    "$n cracks his knuckles and says '{SDo ya feel lucky?{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 4:
                Act.Write(
                    context.Commands,
                    "$n says '{aThere's no cops to save you this time!{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 5:
                Act.Write(context.Commands, "$n says '{aTime to join your brother, spud.{x'", ActTarget.ToAll, victim);
                break;

            case 6:
                Act.Write(context.Commands, "$n says '{aLet's rock.{x'", ActTarget.ToAll, victim);
                break;

            default:
                break;
        }

        Brawl(context, victim);
        return true;
    }

    /// <summary>Runs <c>spec_patrolman</c>: break up the fight, or blow the whistle.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the patrolman acted.</returns>
    /// <remarks>
    /// The mobile's own kind is spared, so two patrolmen in one room do not arrest each other.
    /// The whistle is a neck slot and sends its line to everybody elsewhere in the area, which
    /// is the only proc in the file that talks to a different room.
    /// </remarks>
    private static bool Patrolman(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (!IsFree(ch))
        {
            return false;
        }

        Character? victim = null;
        int count = 0;

        for (Character? other = ch.InRoom!.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other, ch))
            {
                continue;
            }

            if (other.Fighting is not null)
            {
                if (Roll.Range(context.Random, 0, count) == 0)
                {
                    victim = other.Level > other.Fighting.Level ? other : other.Fighting;
                }

                count++;
            }
        }

        if (victim is null
            || (victim.IsNpc && victim.Prototype?.SpecFun == ch.Prototype?.SpecFun))
        {
            return false;
        }

        // Both neck slots are searched, so a scarf in the first does not hide the whistle in
        // the second, which is what the source's two term test does.
        GameObject? whistle = FindWhistle(ch);

        if (whistle is not null)
        {
            Act.Write(context.Commands, "You blow down hard on $p.", ActTarget.ToChar, null, whistle);
            Act.Write(context.Commands, "$n blows on $p, ***WHEEEEEEEEEEEET***", ActTarget.ToRoom, null, whistle);

            Room room = ch.InRoom;

            foreach (Character other in context.World.Characters)
            {
                if (other.InRoom is not Room here)
                {
                    continue;
                }

                if (!ReferenceEquals(here, room) && ReferenceEquals(here.Area, room.Area))
                {
                    SendToCharacter.WriteLine(context.Commands.For(other), "You hear a shrill whistling sound.");
                }
            }
        }

        switch (Roll.Range(context.Random, 0, 6))
        {
            case 0:
                Act.Write(context.Commands, "$n yells '{aAll roit! All roit! break it up!{x'", ActTarget.ToAll, victim);
                break;

            case 1:
                Act.Write(
                    context.Commands,
                    "$n says '{aSociety's to blame, but what's a bloke to do?{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 2:
                Act.Write(
                    context.Commands,
                    "$n mumbles '{abloody kids will be the death of us all.{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 3:
                Act.Write(context.Commands, "$n shouts '{aStop that! Stop that!{T' and attacks.", ActTarget.ToAll, victim);
                break;

            case 4:
                Act.Write(context.Commands, "$n pulls out his billy and goes to work.", ActTarget.ToAll, victim);
                break;

            case 5:
                Act.Write(
                    context.Commands,
                    "$n sighs in resignation and proceeds to break up the fight.",
                    ActTarget.ToAll,
                    victim);
                break;

            case 6:
                Act.Write(context.Commands, "$n says '{aSettle down, you hooligans!{x'", ActTarget.ToAll, victim);
                break;

            default:
                break;
        }

        Brawl(context, victim);
        return true;
    }

    /// <summary>Runs <c>spec_dog_pee</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the dog relieved itself on somebody.</returns>
    private static bool DogPee(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (!ch.IsAwake)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = ch.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (!ReferenceEquals(other, ch)
                && Visibility.CanSee(ch, other, context.World)
                && Roll.Bits(context.Random, 1) == 0
                && !other.IsNpc)
            {
                victim = other;
                break;
            }
        }

        if (victim is null)
        {
            return false;
        }

        if (Roll.Bits(context.Random, 3) != 2)
        {
            return false;
        }

        Act.Write(
            context.Commands,
            "$n lifts $s hind leg, and pees on $N's feet.",
            ActTarget.ToNotVictim,
            victim);

        Act.Write(
            context.Commands,
            "$n lifts $s hind leg, and pees on your feet.",
            ActTarget.ToVictim,
            victim);

        return true;
    }

    /// <summary>Runs <c>spec_nasty</c>: backstab the strongest player near, then rob and run.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the mobile acted.</returns>
    private static bool Nasty(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (!ch.IsAwake)
        {
            return false;
        }

        if (ch.Position != Positions.Fighting)
        {
            for (Character? other = ch.InRoom?.People; other is not null; other = other.NextInRoom)
            {
                if (!other.IsNpc
                    && other.Level > ch.Level
                    && other.Level < ch.Level + 10)
                {
                    context.Fight.Backstab(ch, other.Name);

                    if (ch.Position != Positions.Fighting)
                    {
                        MurderCommand.Execute(context.Commands, other.Name);
                    }

                    return true;
                }
            }

            return false;
        }

        if (ch.Fighting is not Character victim)
        {
            return false;
        }

        switch (Roll.Bits(context.Random, 2))
        {
            case 0:
                Act.Write(
                    context.Commands,
                    "$n rips apart your coin purse, spilling your gold!",
                    ActTarget.ToVictim,
                    victim);

                Act.Write(
                    context.Commands,
                    "You slash apart $N's coin purse and gather his gold.",
                    ActTarget.ToChar,
                    victim);

                Act.Write(
                    context.Commands,
                    "$N's coin purse is ripped apart!",
                    ActTarget.ToNotVictim,
                    victim);

                long gold = victim.Currency.Gold / 10;

                victim.Currency = victim.Currency with { Gold = victim.Currency.Gold - gold };
                ch.Currency = ch.Currency with { Gold = ch.Currency.Gold + gold };
                return true;

            case 1:
                context.Fight.Flee(ch);
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// The shared body of the four aimed breaths, the source's <c>dragon</c>: find whoever is
    /// fighting the mobile, then breathe.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="spell">Breath weapon to breathe.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool Dragon(in SpecContext context, int spell)
    {
        Character ch = context.Mobile;

        if (ch.Position != Positions.Fighting)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = ch.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other.Fighting, ch) && Roll.Bits(context.Random, 3) == 0)
            {
                victim = other;
                break;
            }
        }

        if (victim is null || IsStunned(ch))
        {
            return false;
        }

        context.Cast(spell, victim);
        return true;
    }

    /// <summary>Runs <c>spec_breath_any</c>: a dragon that has to choose.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a breath happened.</returns>
    private static bool BreathAny(in SpecContext context)
    {
        if (context.Mobile.Position != Positions.Fighting)
        {
            return false;
        }

        return Roll.Bits(context.Random, 3) switch
        {
            0 => BreathFire(context),
            1 or 2 => BreathLightning(context),
            3 => BreathGas(context),
            4 => BreathAcid(context),
            _ => BreathFrost(context),
        };
    }

    /// <summary>Runs <c>spec_breath_acid</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathAcid(in SpecContext context) => Dragon(context, SpellSlots.AcidBreath);

    /// <summary>Runs <c>spec_breath_fire</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathFire(in SpecContext context) => Dragon(context, SpellSlots.FireBreath);

    /// <summary>Runs <c>spec_breath_frost</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathFrost(in SpecContext context) => Dragon(context, SpellSlots.FrostBreath);

    /// <summary>Runs <c>spec_breath_lightning</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathLightning(in SpecContext context) => Dragon(context, SpellSlots.LightningBreath);

    /// <summary>
    /// Runs <c>spec_breath_gas</c>, which is the one breath with no aim: the cloud fills the
    /// room and the mobile's own allies breathe it.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the breath happened.</returns>
    private static bool BreathGas(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (ch.Position != Positions.Fighting || IsStunned(ch))
        {
            return false;
        }

        context.Cast(SpellSlots.GasBreath, null);
        return true;
    }

    /// <summary>Runs <c>spec_cast_adept</c>: a healer who blesses a passer-by.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    /// <remarks>
    /// The tenth roll of the source's table casts <c>heal</c> and then falls out of the switch
    /// into <c>return FALSE</c>, so the heal lands but the mobile still gets its wander roll.
    /// That is the source's behaviour and it is kept.
    /// </remarks>
    private static bool CastAdept(in SpecContext context) => Adept(context, clanOnly: false);

    /// <summary>Runs <c>spec_cast_clan_adept</c>, the adept that heals its own clan only.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool CastClanAdept(in SpecContext context) => Adept(context, clanOnly: true);

    /// <summary>The shared body of the two adepts.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="clanOnly">Whether the patient must share the room's clan, and at half level.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool Adept(in SpecContext context, bool clanOnly)
    {
        Character ch = context.Mobile;

        if (!ch.IsAwake || ch.InRoom is not Room room)
        {
            return false;
        }

        int patientLimit = clanOnly ? 51 : 31;
        Character? victim = null;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (!ReferenceEquals(other, ch)
                && Visibility.CanSee(ch, other, context.World)
                && Roll.Bits(context.Random, 1) == 0
                && !other.IsNpc
                && other.Level < patientLimit
                && (!clanOnly || other.Clan == room.Prototype.Clan))
            {
                victim = other;
                break;
            }
        }

        if (victim is null)
        {
            return false;
        }

        int level = clanOnly ? ch.Level / 2 : ch.Level;

        switch (Roll.Bits(context.Random, 4))
        {
            case 0:
                Act.Write(context.Commands, "$n utters the word 'abrazak'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Armor, level, victim);
                return true;

            case 1:
                Act.Write(context.Commands, "$n utters the word 'fido'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Bless, level, victim);
                return true;

            case 2:
                Act.Write(context.Commands, "$n utters the words 'judicandus noselacri'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.CureBlindness, level, victim);
                return true;

            case 3:
                Act.Write(context.Commands, "$n utters the words 'judicandus dies'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.CureLight, level, victim);
                return true;

            case 4:
                Act.Write(context.Commands, "$n utters the words 'judicandus sausabru'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.CurePoison, level, victim);
                return true;

            case 5:
                Act.Write(context.Commands, "$n utters the word 'candusima'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Refresh, level, victim);
                return true;

            case 6:
                Act.Write(context.Commands, "$n utters the words 'judicandus eugzagz'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.CureDisease, level, victim);
                return true;

            case 7:
                Act.Write(context.Commands, "$n utters the words 'judicandus eqtuyp'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Sanctuary, level, victim);
                return true;

            case 8:
                Act.Write(context.Commands, "$n utters the words 'qwerty'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Shield, level, victim);
                return true;

            case 9:
                Act.Write(context.Commands, "$n utters the words 'saspell'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Heal, level, victim);
                return false;

            default:
                return false;
        }
    }

    /// <summary>
    /// The shared body of the four fighting casters: find whoever is fighting the mobile,
    /// choose a spell the mobile can actually cast, and cast it.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="table">The caster's spell table, as the source's inline switches.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool Caster(in SpecContext context, ReadOnlySpan<(int Level, int Spell)> table)
    {
        Character ch = context.Mobile;

        if (ch.Position != Positions.Fighting)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = ch.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other.Fighting, ch) && Roll.Bits(context.Random, 2) == 0)
            {
                victim = other;
                break;
            }
        }

        if (victim is null)
        {
            return false;
        }

        int spell;
        int minimum;

        do
        {
            spell = PickSpell(context, table, out minimum);
        }
        while (ch.Level < minimum);

        if (IsStunned(ch))
        {
            return false;
        }

        context.Cast(spell, victim);
        return true;
    }

    /// <summary>
    /// Draws one row of a caster's table, the source's <c>switch (number_bits(4))</c>.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="table">The caster's table.</param>
    /// <param name="minimum">Level the mobile needs before it may cast the drawn spell.</param>
    /// <returns>The spell to cast.</returns>
    private static int PickSpell(in SpecContext context, ReadOnlySpan<(int Level, int Spell)> table, out int minimum)
    {
        (int Level, int Spell) row = table[Roll.Bits(context.Random, 4)];

        minimum = row.Level;
        return row.Spell;
    }

    /// <summary>Runs <c>spec_cast_cleric</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool CastCleric(in SpecContext context) => Caster(context, ClericTable);

    /// <summary>Runs <c>spec_cast_mage</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool CastMage(in SpecContext context) => Caster(context, MageTable);

    /// <summary>Runs <c>spec_cast_undead</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool CastUndead(in SpecContext context) => Caster(context, UndeadTable);

    /// <summary>Runs <c>spec_cast_judge</c>: one spell, and it is <c>high explosive</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the spell was cast.</returns>
    private static bool CastJudge(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (ch.Position != Positions.Fighting)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = ch.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other.Fighting, ch) && Roll.Bits(context.Random, 2) == 0)
            {
                victim = other;
                break;
            }
        }

        if (victim is null || IsStunned(ch))
        {
            return false;
        }

        context.Cast(SpellSlots.HighExplosive, victim);
        return true;
    }

    /// <summary>Runs <c>spec_executioner</c>: yell at the twitted and attack.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the executioner acted.</returns>
    private static bool Executioner(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (!ch.IsAwake || ch.Fighting is not null || ch.InRoom is not Room room)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (!other.IsNpc
                && (other.Act & (ActFlags)PlayerFlags.Twit) != 0
                && Visibility.CanSee(ch, other, context.World))
            {
                victim = other;
                break;
            }
        }

        if (victim is null)
        {
            return false;
        }

        string cry = $"{{a{victim.Name} is a TWIT!  PROTECT THE INNOCENT!  MORE BLOOOOD!!!{{x";

        ch.Comm &= ~CommFlags.NoShout;
        SpeakCommands.Yell(context.Commands, cry);
        Brawl(context, victim);
        return true;
    }

    /// <summary>Runs <c>spec_guard</c>: the twit first, then the most evil fighter.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the guard acted.</returns>
    /// <remarks>
    /// The source keeps two candidates in one loop and reads the loop variable afterwards to
    /// tell them apart: the walk ends null unless the twit branch broke out of it. The port
    /// keeps the two variables separate and says so.
    /// </remarks>
    private static bool Guard(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (!ch.IsAwake || ch.Fighting is not null || ch.InRoom is not Room room)
        {
            return false;
        }

        Character? criminal = null;
        Character? worst = null;
        int worstAlignment = GuardWorstAlignment;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (!other.IsNpc
                && (other.Act & (ActFlags)PlayerFlags.Twit) != 0
                && Visibility.CanSee(ch, other, context.World))
            {
                criminal = other;
                break;
            }

            if (other.Fighting is not null
                && !ReferenceEquals(other.Fighting, ch)
                && other.Alignment < worstAlignment)
            {
                worstAlignment = other.Alignment;
                worst = other;
            }
        }

        if (criminal is not null)
        {
            string cry = $"{{a{criminal.Name} is a TWIT!  PROTECT THE INNOCENT!!  BANZAI!!{{x";

            ch.Comm &= ~CommFlags.NoShout;
            SpeakCommands.Yell(context.Commands, cry);
            Brawl(context, criminal);
            return true;
        }

        if (worst is not null)
        {
            Act.Write(context.Commands, "$n screams '{aPROTECT THE INNOCENT!!  BANZAI!!{x", ActTarget.ToRoom);
            Brawl(context, worst);
            return true;
        }

        return false;
    }

    /// <summary>Runs <c>spec_fido</c>: eat one non-player corpse and spill what it held.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a corpse was eaten.</returns>
    private static bool Fido(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (!ch.IsAwake || ch.InRoom is not Room room)
        {
            return false;
        }

        List<GameObject> corpses = [];

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            corpses.Add(item);
        }

        foreach (GameObject corpse in corpses)
        {
            if (corpse.Prototype.ItemType != ItemTypes.CorpseNpc)
            {
                continue;
            }

            Act.Write(context.Commands, "$n savagely devours a corpse.", ActTarget.ToRoom);

            List<GameObject> contents = [];

            for (GameObject? item = corpse.Contains; item is not null; item = item.NextContent)
            {
                contents.Add(item);
            }

            foreach (GameObject item in contents)
            {
                item.Detach();
                room.AddObject(item);
            }

            SpellBook.Extract(context.World, ch, corpse);
            return true;
        }

        return false;
    }

    /// <summary>Runs <c>spec_janitor</c>: pick up one piece of junk.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether anything was picked up.</returns>
    private static bool Janitor(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (!ch.IsAwake || ch.InRoom is not Room room)
        {
            return false;
        }

        List<GameObject> floor = [];

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            floor.Add(item);
        }

        foreach (GameObject trash in floor)
        {
            if (!trash.IsTakeable || !LootRights.CanLoot(ch, trash, context.World))
            {
                continue;
            }

            if (trash.Prototype.ItemType is ItemTypes.DrinkContainer or ItemTypes.Trash
                || trash.Cost < 10)
            {
                Act.Write(context.Commands, "$n picks up some trash.", ActTarget.ToRoom);
                trash.MoveToCharacter(ch);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Runs <c>spec_mayor</c>: the walk that opens and closes the city gate at six and twenty.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Always false, except when the mayor is fighting and casts instead.</returns>
    /// <remarks>
    /// One character of the route is spent per pulse, and the route ends on a full stop. The
    /// state is shared by every mayor in the world, which is what the source's statics do.
    /// </remarks>
    private static bool Mayor(in SpecContext context)
    {
        Character ch = context.Mobile;
        MayorRoute route = context.World.Mayor;

        if (!route.Moving)
        {
            if (context.World.Time.Hour == MayorRoute.OpenHour)
            {
                route.Path = MayorRoute.OpenRoute;
                route.Moving = true;
                route.Position = 0;
            }

            if (context.World.Time.Hour == MayorRoute.CloseHour)
            {
                route.Path = MayorRoute.CloseRoute;
                route.Moving = true;
                route.Position = 0;
            }
        }

        if (ch.Fighting is not null)
        {
            return CastMage(context);
        }

        if (!route.Moving || ch.Position < Positions.Sleeping)
        {
            return false;
        }

        char step = route.Position < route.Path.Length ? route.Path[route.Position] : '.';

        switch (step)
        {
            case >= '0' and <= '3':
                MovementCommands.Move(context.Commands, step - '0', quiet: false);
                break;

            case 'W':
                ch.Position = Positions.Standing;
                Act.Write(context.Commands, "$n awakens and groans loudly.", ActTarget.ToRoom);
                break;

            case 'S':
                ch.Position = Positions.Sleeping;
                Act.Write(context.Commands, "$n lies down and falls asleep.", ActTarget.ToRoom);
                break;

            case 'a':
                Act.Write(context.Commands, "{x$n says '{aHello Honey!{x'", ActTarget.ToRoom);
                break;

            case 'b':
                Act.Write(
                    context.Commands,
                    "{x$n says '{aWhat a view!  I must do something about that dump!{x'",
                    ActTarget.ToRoom);
                break;

            case 'c':
                Act.Write(
                    context.Commands,
                    "{x$n says '{aVandals!  Youngsters have no respect for anything!{x'",
                    ActTarget.ToRoom);
                break;

            case 'd':
                Act.Write(context.Commands, "{x$n says '{aGood day, citizens!{x'", ActTarget.ToRoom);
                break;

            case 'e':
                Act.Write(
                    context.Commands,
                    "{x$n says '{aI hereby declare the city of Midgaard open!{x'",
                    ActTarget.ToRoom);
                break;

            case 'E':
                Act.Write(
                    context.Commands,
                    "{x$n says '{aI hereby declare the city of Midgaard closed!{x'",
                    ActTarget.ToRoom);
                break;

            case 'O':
                DoorCommands.Open(context.Commands, "gate");
                break;

            case 'C':
                DoorCommands.Close(context.Commands, "gate");
                break;

            case '.':
                route.Moving = false;
                break;

            default:
                break;
        }

        route.Position++;
        return false;
    }

    /// <summary>Runs <c>spec_poison</c>: bite the opponent and poison it.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the bite landed.</returns>
    private static bool Poison(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (ch.Position != Positions.Fighting
            || ch.Fighting is not Character victim
            || Roll.Percent(context.Random) > 2 * ch.Level)
        {
            return false;
        }

        if (IsStunned(ch))
        {
            return false;
        }

        Act.Write(context.Commands, "You bite $N!", ActTarget.ToChar, victim);
        Act.Write(context.Commands, "$n bites $N!", ActTarget.ToNotVictim, victim);
        Act.Write(context.Commands, "$n bites you!", ActTarget.ToVictim, victim);
        context.Cast(SpellSlots.Poison, victim);
        return true;
    }

    /// <summary>Runs <c>spec_thief</c>: lift a purse, or be caught trying.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the thief acted.</returns>
    /// <remarks>
    /// One player in thirty two is a candidate, and an awake one notices on a roll against the
    /// thief's level. Every attempt costs the mark something, caught or not, and the caps are
    /// square in the thief's level rather than in the mark's purse.
    /// </remarks>
    private static bool Thief(in SpecContext context)
    {
        Character ch = context.Mobile;

        if (ch.Position != Positions.Standing || ch.InRoom is not Room room)
        {
            return false;
        }

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (other.IsNpc
                || other.Level >= Levels.Immortal
                || Roll.Bits(context.Random, 5) != 0
                || !Visibility.CanSee(ch, other, context.World))
            {
                continue;
            }

            Character victim = other;

            if (victim.IsAwake && Roll.Range(context.Random, 0, ch.Level) == 0)
            {
                Act.Write(
                    context.Commands,
                    "You discover $n's hands in your {zwallet!{x",
                    ActTarget.ToVictim,
                    victim);

                Act.Write(
                    context.Commands,
                    "$N discovers $n's hands in $S {zwallet!{x",
                    ActTarget.ToNotVictim,
                    victim);

                return true;
            }

            long gold = victim.Currency.Gold
                * Math.Min(Roll.Range(context.Random, 1, 20), ch.Level / 2) / 100;

            gold = Math.Min(gold, ch.Level * ch.Level * 10);

            long silver = victim.Currency.Silver
                * Math.Min(Roll.Range(context.Random, 1, 20), ch.Level / 2) / 100;

            silver = Math.Min(silver, ch.Level * ch.Level * 25);

            ch.Currency = ch.Currency with
            {
                Gold = ch.Currency.Gold + gold,
                Silver = ch.Currency.Silver + silver,
            };

            victim.Currency = victim.Currency with
            {
                Gold = victim.Currency.Gold - gold,
                Silver = victim.Currency.Silver - silver,
            };

            return true;
        }

        return false;
    }

    /// <summary>Finds a whistle in either neck slot, the source's <c>WEAR_NECK_1</c> and <c>_2</c> pair.</summary>
    /// <param name="mobile">Character to search.</param>
    /// <returns>The whistle, or null when neither slot holds one.</returns>
    private static GameObject? FindWhistle(Character mobile) =>
        mobile.GetEquipment(WearSlots.NeckFirst) is { } first && first.Prototype.Vnum == WhistleVnum
            ? first
            : mobile.GetEquipment(WearSlots.NeckSecond) is { } second && second.Prototype.Vnum == WhistleVnum
                ? second
                : null;

    /// <summary>Casts one spell routine through the shared spec state.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="spell">Skill slot.</param>
    /// <param name="level">Level to cast at.</param>
    /// <param name="victim">Target.</param>
    private static void CastAt(in SpecContext context, int spell, int level, Character victim)
    {
        if (SpellBook.Find(spell) is SpellRoutine routine)
        {
            routine(context.Spells, spell, level, context.Mobile, victim, null);
        }
    }

    /// <summary>The gates the brawling procedures share, the source's four-way <c>if</c>.</summary>
    /// <param name="mobile">Character to test.</param>
    /// <returns>Whether the mobile is awake, calm, placed, uncharmed, and not fighting.</returns>
    private static bool IsFree(Character mobile) =>
        mobile.IsAwake
        && (mobile.AffectedBy & AffectedBy.Calm) == 0
        && mobile.InRoom is not null
        && (mobile.AffectedBy & AffectedBy.Charm) == 0
        && mobile.Fighting is null;

    private static bool IsStunned(Character mobile) => mobile.Vitals.Stun > 0;

    /// <summary>The cleric's <c>switch (number_bits(4))</c>, in the source's row order.</summary>
    private static readonly (int Level, int Spell)[] ClericTable =
    [
        (0, SpellSlots.Blindness),
        (3, SpellSlots.CauseSerious),
        (7, SpellSlots.Earthquake),
        (9, SpellSlots.CauseCritical),
        (10, SpellSlots.DispelEvil),
        (12, SpellSlots.Curse),
        (12, SpellSlots.ChangeSex),
        (13, SpellSlots.Flamestrike),
        (15, SpellSlots.Harm),
        (15, SpellSlots.Harm),
        (15, SpellSlots.Harm),
        (15, SpellSlots.Plague),
        (16, SpellSlots.DispelMagic),
        (16, SpellSlots.DispelMagic),
        (16, SpellSlots.DispelMagic),
        (16, SpellSlots.DispelMagic),
    ];

    /// <summary>The mage's <c>switch (number_bits(4))</c>, in the source's row order.</summary>
    private static readonly (int Level, int Spell)[] MageTable =
    [
        (0, SpellSlots.Blindness),
        (3, SpellSlots.ChillTouch),
        (7, SpellSlots.Weaken),
        (8, SpellSlots.Teleport),
        (11, SpellSlots.ColourSpray),
        (12, SpellSlots.ChangeSex),
        (13, SpellSlots.EnergyDrain),
        (15, SpellSlots.Fireball),
        (15, SpellSlots.Fireball),
        (15, SpellSlots.Fireball),
        (20, SpellSlots.Plague),
        (20, SpellSlots.AcidBlast),
        (20, SpellSlots.AcidBlast),
        (20, SpellSlots.AcidBlast),
        (20, SpellSlots.AcidBlast),
        (20, SpellSlots.AcidBlast),
    ];

    /// <summary>The undead caster's <c>switch (number_bits(4))</c>, in the source's row order.</summary>
    private static readonly (int Level, int Spell)[] UndeadTable =
    [
        (0, SpellSlots.Curse),
        (3, SpellSlots.Weaken),
        (6, SpellSlots.ChillTouch),
        (9, SpellSlots.Blindness),
        (12, SpellSlots.Poison),
        (15, SpellSlots.EnergyDrain),
        (18, SpellSlots.Harm),
        (21, SpellSlots.Teleport),
        (20, SpellSlots.Plague),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
    ];
}
