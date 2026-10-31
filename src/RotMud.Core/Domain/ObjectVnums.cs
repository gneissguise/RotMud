// Ported from RoT 1.4 (ROT1_4Src/src/merc.h and ROT1_4Src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The object vnums the engine needs by number rather than by name: the coins, the corpses,
/// and the body parts a death can leave behind.
/// </summary>
/// <remarks>
/// All of them live in <c>limbo.are</c>, which is why the money and corpse code can assume
/// the prototypes exist in a real world. A test world registers the ones it needs.
/// </remarks>
public static class ObjectVnums
{
    /// <summary><c>OBJ_VNUM_CORPSE_NPC</c>: the body of a dead mobile.</summary>
    public const int CorpseNpc = 10;

    /// <summary><c>OBJ_VNUM_CORPSE_PC</c>: the body of a dead player.</summary>
    public const int CorpsePlayer = 11;

    /// <summary><c>OBJ_VNUM_SEVERED_HEAD</c>.</summary>
    public const int SeveredHead = 12;

    /// <summary><c>OBJ_VNUM_TORN_HEART</c>.</summary>
    public const int TornHeart = 13;

    /// <summary><c>OBJ_VNUM_SLICED_ARM</c>.</summary>
    public const int SlicedArm = 14;

    /// <summary><c>OBJ_VNUM_SLICED_LEG</c>.</summary>
    public const int SlicedLeg = 15;

    /// <summary><c>OBJ_VNUM_GUTS</c>.</summary>
    public const int Guts = 16;

    /// <summary><c>OBJ_VNUM_BRAINS</c>.</summary>
    public const int Brains = 17;

    /// <summary><c>OBJ_VNUM_BLOOD</c>.</summary>
    public const int Blood = 18;

    /// <summary><c>OBJ_VNUM_DISC</c>: the floating disc spell's container.</summary>
    public const int Disc = 23;

    /// <summary><c>OBJ_VNUM_PORTAL</c>: the gate a portal or nexus spell raises.</summary>
    public const int Portal = 25;

    /// <summary><c>OBJ_VNUM_QUEST_SIGN</c>: the floating sign <c>sign</c> posts.</summary>
    public const int QuestSign = 1118;

    /// <summary><c>OBJ_VNUM_VOODOO</c>: the doll <c>voodoo</c>, <c>protection voodoo</c>, and <c>load voodoo</c> use.</summary>
    public const int Voodoo = 51;

    /// <summary><c>OBJ_VNUM_PIT</c>: the general donation pit.</summary>
    public const int Pit = 3010;

    /// <summary><c>OBJ_VNUM_DPOUCH</c>: the leather gem pouch, which takes gems only.</summary>
    public const int GemPouch = 3383;

    /// <summary><c>OBJ_VNUM_POTION</c>: the blank potion <c>empower</c> fills in.</summary>
    public const int Potion = 3384;

    /// <summary><c>OBJ_VNUM_SCROLL</c>: the blank scroll <c>empower</c> fills in.</summary>
    public const int Scroll = 3385;

    /// <summary><c>OBJ_VNUM_CUBIC</c>: cubic zirconium, the one thing a silk pouch takes.</summary>
    public const int Cubic = 3386;

    /// <summary><c>OBJ_VNUM_CPOUCH</c>: the silk gem pouch, which takes cubic zirconium only.</summary>
    public const int CubicPouch = 3387;

    /// <summary><c>OBJ_VNUM_SCHOOL_MACE</c>, handed out by <c>outfit</c> to a mace fighter.</summary>
    public const int SchoolMace = 3700;

    /// <summary><c>OBJ_VNUM_SCHOOL_DAGGER</c>.</summary>
    public const int SchoolDagger = 3701;

    /// <summary><c>OBJ_VNUM_SCHOOL_SWORD</c>, the fallback weapon and the one a new player starts with.</summary>
    public const int SchoolSword = 3702;

    /// <summary><c>OBJ_VNUM_SCHOOL_VEST</c>.</summary>
    public const int SchoolVest = 3703;

    /// <summary><c>OBJ_VNUM_SCHOOL_SHIELD</c>.</summary>
    public const int SchoolShield = 3704;

    /// <summary><c>OBJ_VNUM_SCHOOL_BANNER</c>, the light source.</summary>
    public const int SchoolBanner = 3716;

    /// <summary><c>OBJ_VNUM_SCHOOL_SPEAR</c>, also handed out to a staff fighter.</summary>
    public const int SchoolSpear = 3717;

    /// <summary><c>OBJ_VNUM_SCHOOL_STAFF</c>.</summary>
    public const int SchoolStaff = 3718;

    /// <summary><c>OBJ_VNUM_SCHOOL_AXE</c>.</summary>
    public const int SchoolAxe = 3719;

    /// <summary><c>OBJ_VNUM_SCHOOL_FLAIL</c>.</summary>
    public const int SchoolFlail = 3720;

    /// <summary><c>OBJ_VNUM_SCHOOL_WHIP</c>.</summary>
    public const int SchoolWhip = 3721;

    /// <summary><c>OBJ_VNUM_SCHOOL_POLEARM</c>.</summary>
    public const int SchoolPolearm = 3722;

    /// <summary>
    /// Every vnum the corpse and money code can instantiate, which is the set a test world
    /// has to register to exercise a death.
    /// </summary>
    /// <returns>The vnums, in ascending order.</returns>
    public static ReadOnlySpan<int> DeathAndMoney =>
    [
        1, 2, 3, 4, 5, 6, 7,
        CorpseNpc, CorpsePlayer, SeveredHead, TornHeart, SlicedArm, SlicedLeg, Guts, Brains, Blood,
    ];
}
