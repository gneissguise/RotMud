// Ported from RoT 1.4 (ROT1_4Src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

namespace RotMud.Commands.Spells;

/// <summary>
/// The <c>gsn_*</c> slots of the spells that have a routine, resolved once per process the
/// way <c>CombatSkills</c> resolves the combat slots.
/// </summary>
/// <remarks>
/// A slot whose name the table does not carry resolves to -1, which never matches a cast and
/// therefore simply leaves that spell unimplemented.
/// </remarks>
public static class SpellSlots
{
    /// <summary><c>gsn_armor</c>.</summary>
    public static readonly int Armor = SkillTable.Lookup("armor");

    /// <summary><c>gsn_shield</c>.</summary>
    public static readonly int Shield = SkillTable.Lookup("shield");

    /// <summary><c>gsn_bless</c>.</summary>
    public static readonly int Bless = SkillTable.Lookup("bless");

    /// <summary><c>gsn_sanctuary</c>.</summary>
    public static readonly int Sanctuary = SkillTable.Lookup("sanctuary");

    /// <summary><c>gsn_cure_light</c>.</summary>
    public static readonly int CureLight = SkillTable.Lookup("cure light");

    /// <summary><c>gsn_cure_serious</c>.</summary>
    public static readonly int CureSerious = SkillTable.Lookup("cure serious");

    /// <summary><c>gsn_cure_critical</c>.</summary>
    public static readonly int CureCritical = SkillTable.Lookup("cure critical");

    /// <summary><c>gsn_cure_blindness</c>.</summary>
    public static readonly int CureBlindness = SkillTable.Lookup("cure blindness");

    /// <summary><c>gsn_cure_disease</c>.</summary>
    public static readonly int CureDisease = SkillTable.Lookup("cure disease");

    /// <summary><c>gsn_cure_poison</c>.</summary>
    public static readonly int CurePoison = SkillTable.Lookup("cure poison");

    /// <summary><c>gsn_detect_evil</c>.</summary>
    public static readonly int DetectEvil = SkillTable.Lookup("detect evil");

    /// <summary><c>gsn_detect_good</c>.</summary>
    public static readonly int DetectGood = SkillTable.Lookup("detect good");

    /// <summary><c>gsn_detect_hidden</c>.</summary>
    public static readonly int DetectHidden = SkillTable.Lookup("detect hidden");

    /// <summary><c>gsn_detect_invis</c>.</summary>
    public static readonly int DetectInvis = SkillTable.Lookup("detect invis");

    /// <summary><c>gsn_detect_magic</c>.</summary>
    public static readonly int DetectMagic = SkillTable.Lookup("detect magic");

    /// <summary><c>gsn_detect_poison</c>.</summary>
    public static readonly int DetectPoison = SkillTable.Lookup("detect poison");

    /// <summary><c>gsn_infravision</c>.</summary>
    public static readonly int Infravision = SkillTable.Lookup("infravision");

    /// <summary><c>gsn_fly</c>.</summary>
    public static readonly int Fly = SkillTable.Lookup("fly");

    /// <summary><c>gsn_giant_strength</c>.</summary>
    public static readonly int GiantStrength = SkillTable.Lookup("giant strength");

    /// <summary><c>gsn_haste</c>.</summary>
    public static readonly int Haste = SkillTable.Lookup("haste");

    /// <summary><c>gsn_refresh</c>.</summary>
    public static readonly int Refresh = SkillTable.Lookup("refresh");

    /// <summary><c>gsn_protection_evil</c>.</summary>
    public static readonly int ProtectionEvil = SkillTable.Lookup("protection evil");

    /// <summary><c>gsn_protection_good</c>.</summary>
    public static readonly int ProtectionGood = SkillTable.Lookup("protection good");

    /// <summary><c>gsn_blindness</c>.</summary>
    public static readonly int Blindness = SkillTable.Lookup("blindness");

    /// <summary><c>gsn_slow</c>, needed by haste's dispel.</summary>
    public static readonly int Slow = SkillTable.Lookup("slow");

    /// <summary><c>gsn_heal</c>.</summary>
    public static readonly int Heal = SkillTable.Lookup("heal");

    /// <summary><c>gsn_magic_missile</c>.</summary>
    public static readonly int MagicMissile = SkillTable.Lookup("magic missile");

    /// <summary><c>gsn_shocking_grasp</c>.</summary>
    public static readonly int ShockingGrasp = SkillTable.Lookup("shocking grasp");

    /// <summary><c>gsn_chill_touch</c>.</summary>
    public static readonly int ChillTouch = SkillTable.Lookup("chill touch");

    /// <summary><c>gsn_fireball</c>.</summary>
    public static readonly int Fireball = SkillTable.Lookup("fireball");

    /// <summary><c>gsn_burning_hands</c>.</summary>
    public static readonly int BurningHands = SkillTable.Lookup("burning hands");

    /// <summary><c>gsn_poison</c>, needed by the tick that applies its damage.</summary>
    public static readonly int Poison = SkillTable.Lookup("poison");

    /// <summary><c>gsn_plague</c>, needed by the tick that applies its damage.</summary>
    public static readonly int Plague = SkillTable.Lookup("plague");

    /// <summary><c>gsn_curse</c>.</summary>
    public static readonly int Curse = SkillTable.Lookup("curse");

    /// <summary><c>gsn_fireproof</c>.</summary>
    public static readonly int Fireproof = SkillTable.Lookup("fireproof");

    /// <summary><c>gsn_remove_curse</c>.</summary>
    public static readonly int RemoveCurse = SkillTable.Lookup("remove curse");

    /// <summary><c>gsn_enchant_armor</c>.</summary>
    public static readonly int EnchantArmor = SkillTable.Lookup("enchant armor");

    /// <summary><c>gsn_enchant_weapon</c>.</summary>
    public static readonly int EnchantWeapon = SkillTable.Lookup("enchant weapon");

    /// <summary><c>gsn_invis</c>.</summary>
    public static readonly int Invisibility = SkillTable.Lookup("invis");

    /// <summary><c>gsn_mass_invis</c>.</summary>
    public static readonly int MassInvisibility = SkillTable.Lookup("mass invis");

    /// <summary><c>gsn_sleep</c>.</summary>
    public static readonly int Sleep = SkillTable.Lookup("sleep");

    /// <summary><c>gsn_charm_person</c>, stripped when a charmed follower is released.</summary>
    public static readonly int CharmPerson = SkillTable.Lookup("charm person");

    /// <summary><c>gsn_acid_blast</c>.</summary>
    public static readonly int AcidBlast = SkillTable.Lookup("acid blast");

    /// <summary><c>gsn_cancellation</c>.</summary>
    public static readonly int Cancellation = SkillTable.Lookup("cancellation");

    /// <summary><c>gsn_cause_light</c>.</summary>
    public static readonly int CauseLight = SkillTable.Lookup("cause light");

    /// <summary><c>gsn_cause_serious</c>.</summary>
    public static readonly int CauseSerious = SkillTable.Lookup("cause serious");

    /// <summary><c>gsn_cause_critical</c>.</summary>
    public static readonly int CauseCritical = SkillTable.Lookup("cause critical");

    /// <summary><c>gsn_chain_lightning</c>.</summary>
    public static readonly int ChainLightning = SkillTable.Lookup("chain lightning");

    /// <summary><c>gsn_colour_spray</c>.</summary>
    public static readonly int ColourSpray = SkillTable.Lookup("colour spray");

    /// <summary><c>gsn_dispel_evil</c>.</summary>
    public static readonly int DispelEvil = SkillTable.Lookup("dispel evil");

    /// <summary><c>gsn_dispel_good</c>.</summary>
    public static readonly int DispelGood = SkillTable.Lookup("dispel good");

    /// <summary><c>gsn_dispel_magic</c>.</summary>
    public static readonly int DispelMagic = SkillTable.Lookup("dispel magic");

    /// <summary><c>gsn_earthquake</c>.</summary>
    public static readonly int Earthquake = SkillTable.Lookup("earthquake");

    /// <summary><c>gsn_flamestrike</c>.</summary>
    public static readonly int Flamestrike = SkillTable.Lookup("flamestrike");

    /// <summary><c>gsn_harm</c>.</summary>
    public static readonly int Harm = SkillTable.Lookup("harm");

    /// <summary><c>gsn_heat_metal</c>.</summary>
    public static readonly int HeatMetal = SkillTable.Lookup("heat metal");

    /// <summary><c>gsn_fireshield</c>.</summary>
    public static readonly int FireShield = SkillTable.Lookup("fireshield");

    /// <summary><c>gsn_iceshield</c>.</summary>
    public static readonly int IceShield = SkillTable.Lookup("iceshield");

    /// <summary><c>gsn_shockshield</c>.</summary>
    public static readonly int ShockShield = SkillTable.Lookup("shockshield");

    /// <summary><c>gsn_locate_object</c>.</summary>
    public static readonly int LocateObject = SkillTable.Lookup("locate object");

    /// <summary><c>gsn_nexus</c>.</summary>
    public static readonly int Nexus = SkillTable.Lookup("nexus");

    /// <summary><c>gsn_portal</c>.</summary>
    public static readonly int Portal = SkillTable.Lookup("portal");

    /// <summary><c>gsn_summon</c>.</summary>
    public static readonly int Summon = SkillTable.Lookup("summon");

    /// <summary><c>gsn_teleport</c>.</summary>
    public static readonly int Teleport = SkillTable.Lookup("teleport");

    /// <summary><c>gsn_word_of_recall</c>.</summary>
    public static readonly int WordOfRecall = SkillTable.Lookup("word of recall");

    /// <summary><c>gsn_continual_light</c>.</summary>
    public static readonly int ContinualLight = SkillTable.Lookup("continual light");

    /// <summary><c>gsn_control_weather</c>.</summary>
    public static readonly int ControlWeather = SkillTable.Lookup("control weather");

    /// <summary><c>gsn_create_food</c>.</summary>
    public static readonly int CreateFood = SkillTable.Lookup("create food");

    /// <summary><c>gsn_create_rose</c>.</summary>
    public static readonly int CreateRose = SkillTable.Lookup("create rose");

    /// <summary><c>gsn_create_spring</c>.</summary>
    public static readonly int CreateSpring = SkillTable.Lookup("create spring");

    /// <summary><c>gsn_create_water</c>.</summary>
    public static readonly int CreateWater = SkillTable.Lookup("create water");

    /// <summary><c>gsn_know_alignment</c>.</summary>
    public static readonly int KnowAlignment = SkillTable.Lookup("know alignment");

    /// <summary><c>gsn_mass_healing</c>.</summary>
    public static readonly int MassHealing = SkillTable.Lookup("mass healing");

    /// <summary><c>gsn_restore_mana</c>.</summary>
    public static readonly int RestoreMana = SkillTable.Lookup("restore mana");

    /// <summary><c>gsn_ventriloquate</c>.</summary>
    public static readonly int Ventriloquate = SkillTable.Lookup("ventriloquate");

    /// <summary><c>gsn_quest_pill</c>.</summary>
    public static readonly int QuestPill = SkillTable.Lookup("quest pill");

    /// <summary><c>gsn_farsight</c>.</summary>
    public static readonly int FarSight = SkillTable.Lookup("farsight");

    /// <summary><c>gsn_protection_voodoo</c>.</summary>
    public static readonly int ProtectionVoodoo = SkillTable.Lookup("protection voodoo");

    /// <summary><c>gsn_voodoo</c>.</summary>
    public static readonly int Voodoo = SkillTable.Lookup("voodoo");

    /// <summary><c>gsn_ray_of_truth</c>.</summary>
    public static readonly int RayOfTruth = SkillTable.Lookup("ray of truth");

    /// <summary><c>gsn_holy_word</c>.</summary>
    public static readonly int HolyWord = SkillTable.Lookup("holy word");

    /// <summary><c>gsn_demonfire</c>.</summary>
    public static readonly int Demonfire = SkillTable.Lookup("demonfire");

    /// <summary><c>gsn_energy_drain</c>.</summary>
    public static readonly int EnergyDrain = SkillTable.Lookup("energy drain");

    /// <summary><c>gsn_recharge</c>.</summary>
    public static readonly int Recharge = SkillTable.Lookup("recharge");

    /// <summary><c>gsn_lightning_bolt</c>.</summary>
    public static readonly int LightningBolt = SkillTable.Lookup("lightning bolt");

    /// <summary><c>gsn_calm</c>.</summary>
    public static readonly int Calm = SkillTable.Lookup("calm");

    /// <summary><c>gsn_change_sex</c>.</summary>
    public static readonly int ChangeSex = SkillTable.Lookup("change sex");

    /// <summary><c>gsn_faerie_fire</c>.</summary>
    public static readonly int FaerieFire = SkillTable.Lookup("faerie fire");

    /// <summary><c>gsn_fire_breath</c>, whose slot a fire effect stamps on the blindness it causes.</summary>
    public static readonly int FireBreath = SkillTable.Lookup("fire breath");

    /// <summary><c>gsn_frenzy</c>.</summary>
    public static readonly int Frenzy = SkillTable.Lookup("frenzy");

    /// <summary><c>gsn_stone_skin</c>.</summary>
    public static readonly int StoneSkin = SkillTable.Lookup("stone skin");

    /// <summary><c>gsn_weaken</c>.</summary>
    public static readonly int Weaken = SkillTable.Lookup("weaken");

    // The rest of the dispel list. This spell has no routine yet, but an affect of one can
    // still reach a character through an object or an area file, and a dispel has to be able
    // to strip it.

    /// <summary><c>gsn_pass_door</c>.</summary>
    public static readonly int PassDoor = SkillTable.Lookup("pass door");

    /// <summary><c>gsn_identify</c>.</summary>
    public static readonly int Identify = SkillTable.Lookup("identify");

    // The last rows of the table to get a routine: the three ordinary spells that were not
    // reached, the five breath weapons, the two gun spells, and the six that make a pet or bind
    // a spell into an object.

    /// <summary><c>gsn_call_lightning</c>.</summary>
    public static readonly int CallLightning = SkillTable.Lookup("call lightning");

    /// <summary><c>gsn_faerie_fog</c>.</summary>
    public static readonly int FaerieFog = SkillTable.Lookup("faerie fog");

    /// <summary><c>gsn_gate</c>.</summary>
    public static readonly int Gate = SkillTable.Lookup("gate");

    /// <summary><c>gsn_acid_breath</c>.</summary>
    public static readonly int AcidBreath = SkillTable.Lookup("acid breath");

    /// <summary><c>gsn_frost_breath</c>.</summary>
    public static readonly int FrostBreath = SkillTable.Lookup("frost breath");

    /// <summary><c>gsn_gas_breath</c>.</summary>
    public static readonly int GasBreath = SkillTable.Lookup("gas breath");

    /// <summary><c>gsn_lightning_breath</c>.</summary>
    public static readonly int LightningBreath = SkillTable.Lookup("lightning breath");

    /// <summary><c>gsn_general_purpose</c>, the first of the two gun spells.</summary>
    public static readonly int GeneralPurpose = SkillTable.Lookup("general purpose");

    /// <summary><c>gsn_high_explosive</c>.</summary>
    public static readonly int HighExplosive = SkillTable.Lookup("high explosive");

    /// <summary><c>gsn_animate</c>.</summary>
    public static readonly int Animate = SkillTable.Lookup("animate");

    /// <summary><c>gsn_conjure</c>.</summary>
    public static readonly int Conjure = SkillTable.Lookup("conjure");

    /// <summary><c>gsn_floating_disc</c>.</summary>
    public static readonly int FloatingDisc = SkillTable.Lookup("floating disc");

    /// <summary><c>gsn_resurrect</c>.</summary>
    public static readonly int Resurrect = SkillTable.Lookup("resurrect");

    /// <summary><c>gsn_empower</c>.</summary>
    public static readonly int Empower = SkillTable.Lookup("empower");

    /// <summary><c>gsn_transport</c>.</summary>
    public static readonly int Transport = SkillTable.Lookup("transport");
}
