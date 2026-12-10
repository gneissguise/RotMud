// Ported from RoT 1.4 (rot14-src/src/special.c).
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
public static partial class SpecProcs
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

    /// <summary>Finds a whistle in either neck slot, the source's <c>WEAR_NECK_1</c> and <c>_2</c> pair.</summary>
    /// <param name="mobile">Character to search.</param>
    /// <returns>The whistle, or null when neither slot holds one.</returns>
    private static GameObject? FindWhistle(Character mobile) =>
        mobile.GetEquipment(WearSlots.NeckFirst) is { } first && first.Prototype.Vnum == WhistleVnum
            ? first
            : mobile.GetEquipment(WearSlots.NeckSecond) is { } second && second.Prototype.Vnum == WhistleVnum
                ? second
                : null;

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
}
