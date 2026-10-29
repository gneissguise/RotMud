// Ported from RoT 1.4 (ROT1_4Src/src/const.c and ROT1_4Src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

namespace RotMud.Core.Combat;

/// <summary>
/// The <c>gsn_*</c> slots the combat code reaches for by name, resolved once at startup
/// instead of on every swing.
/// </summary>
/// <remarks>
/// <para>
/// In C every <c>gsn_</c> is an integer filled in at boot from
/// <c>skill_table[i].pgsn</c>. The port has the table, so the slot is a name lookup, and
/// doing it once per process keeps a swing from scanning 156 names.
/// </para>
/// <para>
/// A name the table does not carry resolves to -1, which every caller treats the way the C
/// code treats a missing skill: zero percent chance and no improvement.
/// </para>
/// </remarks>
public static class CombatSkills
{
    /// <summary><c>gsn_hand_to_hand</c>, the skill a bare-handed blow practises.</summary>
    public static readonly int HandToHand = SkillTable.Lookup("hand to hand");

    /// <summary><c>gsn_sword</c>.</summary>
    public static readonly int Sword = SkillTable.Lookup("sword");

    /// <summary><c>gsn_dagger</c>.</summary>
    public static readonly int Dagger = SkillTable.Lookup("dagger");

    /// <summary><c>gsn_spear</c>.</summary>
    public static readonly int Spear = SkillTable.Lookup("spear");

    /// <summary><c>gsn_mace</c>.</summary>
    public static readonly int Mace = SkillTable.Lookup("mace");

    /// <summary><c>gsn_axe</c>.</summary>
    public static readonly int Axe = SkillTable.Lookup("axe");

    /// <summary><c>gsn_flail</c>.</summary>
    public static readonly int Flail = SkillTable.Lookup("flail");

    /// <summary><c>gsn_whip</c>.</summary>
    public static readonly int Whip = SkillTable.Lookup("whip");

    /// <summary><c>gsn_polearm</c>.</summary>
    public static readonly int Polearm = SkillTable.Lookup("polearm");

    /// <summary><c>gsn_parry</c>.</summary>
    public static readonly int Parry = SkillTable.Lookup("parry");

    /// <summary><c>gsn_dodge</c>.</summary>
    public static readonly int Dodge = SkillTable.Lookup("dodge");

    /// <summary><c>gsn_shield_block</c>.</summary>
    public static readonly int ShieldBlock = SkillTable.Lookup("shield block");

    /// <summary><c>gsn_enhanced_damage</c>.</summary>
    public static readonly int EnhancedDamage = SkillTable.Lookup("enhanced damage");

    /// <summary><c>gsn_second_attack</c>.</summary>
    public static readonly int SecondAttack = SkillTable.Lookup("second attack");

    /// <summary><c>gsn_third_attack</c>.</summary>
    public static readonly int ThirdAttack = SkillTable.Lookup("third attack");

    /// <summary><c>gsn_fourth_attack</c>.</summary>
    public static readonly int FourthAttack = SkillTable.Lookup("fourth attack");

    /// <summary><c>gsn_fifth_attack</c>.</summary>
    public static readonly int FifthAttack = SkillTable.Lookup("fifth attack");

    /// <summary><c>gsn_dual_wield</c>.</summary>
    public static readonly int DualWield = SkillTable.Lookup("dual wield");

    /// <summary><c>gsn_backstab</c>.</summary>
    public static readonly int Backstab = SkillTable.Lookup("backstab");

    /// <summary><c>gsn_circle</c>.</summary>
    public static readonly int Circle = SkillTable.Lookup("circle");

    /// <summary><c>gsn_berserk</c>.</summary>
    public static readonly int Berserk = SkillTable.Lookup("berserk");

    /// <summary><c>gsn_kick</c>.</summary>
    public static readonly int Kick = SkillTable.Lookup("kick");

    /// <summary><c>gsn_trip</c>.</summary>
    public static readonly int Trip = SkillTable.Lookup("trip");

    /// <summary><c>gsn_bash</c>.</summary>
    public static readonly int Bash = SkillTable.Lookup("bash");

    /// <summary><c>gsn_disarm</c>.</summary>
    public static readonly int Disarm = SkillTable.Lookup("disarm");

    /// <summary><c>gsn_rescue</c>.</summary>
    public static readonly int Rescue = SkillTable.Lookup("rescue");

    /// <summary><c>gsn_recall</c>.</summary>
    public static readonly int Recall = SkillTable.Lookup("recall");

    /// <summary><c>gsn_sneak</c>.</summary>
    public static readonly int Sneak = SkillTable.Lookup("sneak");

    /// <summary><c>gsn_hide</c>.</summary>
    public static readonly int Hide = SkillTable.Lookup("hide");

    /// <summary><c>gsn_dirt</c>, the <c>dirt kicking</c> row a kicked handful practises.</summary>
    public static readonly int Dirt = SkillTable.Lookup("dirt kicking");

    /// <summary><c>gsn_gouge</c>.</summary>
    public static readonly int Gouge = SkillTable.Lookup("gouge");

    /// <summary><c>gsn_feed</c>.</summary>
    public static readonly int Feed = SkillTable.Lookup("feed");

    /// <summary><c>gsn_stun</c>, the chance a landing bash leaves the victim reeling.</summary>
    public static readonly int Stun = SkillTable.Lookup("stun");

    /// <summary><c>gsn_grip</c>, the victim's chance to keep hold of a weapon being disarmed.</summary>
    public static readonly int Grip = SkillTable.Lookup("grip");

    /// <summary><c>gsn_frenzy</c>, which shares berserk's refusal.</summary>
    public static readonly int Frenzy = SkillTable.Lookup("frenzy");
}
