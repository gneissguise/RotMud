// Ported from RoT 1.4 (rot14-src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Core.Combat;
using RotMud.Core.Domain;

namespace RotMud.Core.Flags;

/// <summary>
/// The display names of the flag vectors, the <c>bit_name</c> family from
/// <c>handler.c</c>: <c>affect_bit_name</c>, <c>shield_bit_name</c>, <c>extra_bit_name</c>,
/// <c>imm_bit_name</c>, <c>weapon_bit_name</c>, and <c>cont_bit_name</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each one concatenates the names of the bits it finds, space separated, in the source's own
/// order, and answers <c>none</c> when there are no bits at all. The order is not the bit
/// order: the source appends in the order it happens to list them, and a caller that prints a
/// flag vector expects that order, so it is kept.
/// </para>
/// </remarks>
public static class FlagNames
{
    /// <summary>Word returned when no bit is set, the source's <c>none</c>.</summary>
    public const string None = "none";

    private const char Separator = ' ';

    // The full extra-flag vector is the longest output at 234 characters; growth is safe.
    private const int BuilderCapacity = 256;

    /// <summary>Names the <c>AFF_*</c> bits in a vector, the <c>affect_bit_name</c> port.</summary>
    /// <param name="flags">Affected-by vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Affected(AffectedBy flags)
    {
        StringBuilder names = new(BuilderCapacity);

        Add(names, (ulong)flags, (ulong)AffectedBy.Blind, "blind");
        Add(names, (ulong)flags, (ulong)AffectedBy.DetectEvil, "detect_evil");
        Add(names, (ulong)flags, (ulong)AffectedBy.DetectGood, "detect_good");
        Add(names, (ulong)flags, (ulong)AffectedBy.DetectInvis, "detect_invis");
        Add(names, (ulong)flags, (ulong)AffectedBy.DetectMagic, "detect_magic");
        Add(names, (ulong)flags, (ulong)AffectedBy.DetectHidden, "detect_hidden");
        Add(names, (ulong)flags, (ulong)AffectedBy.FarSight, "farsight");
        Add(names, (ulong)flags, (ulong)AffectedBy.FaerieFire, "faerie_fire");
        Add(names, (ulong)flags, (ulong)AffectedBy.Infrared, "infrared");
        Add(names, (ulong)flags, (ulong)AffectedBy.Curse, "curse");
        Add(names, (ulong)flags, (ulong)AffectedBy.Poison, "poison");
        Add(names, (ulong)flags, (ulong)AffectedBy.Sleep, "sleep");
        Add(names, (ulong)flags, (ulong)AffectedBy.Sneak, "sneak");
        Add(names, (ulong)flags, (ulong)AffectedBy.Hide, "hide");
        Add(names, (ulong)flags, (ulong)AffectedBy.Charm, "charm");
        Add(names, (ulong)flags, (ulong)AffectedBy.Flying, "flying");
        Add(names, (ulong)flags, (ulong)AffectedBy.PassDoor, "pass_door");
        Add(names, (ulong)flags, (ulong)AffectedBy.Berserk, "berserk");
        Add(names, (ulong)flags, (ulong)AffectedBy.Calm, "calm");
        Add(names, (ulong)flags, (ulong)AffectedBy.Haste, "haste");
        Add(names, (ulong)flags, (ulong)AffectedBy.Slow, "slow");
        Add(names, (ulong)flags, (ulong)AffectedBy.Plague, "plague");
        Add(names, (ulong)flags, (ulong)AffectedBy.DarkVision, "dark_vision");

        return Text(names);
    }

    /// <summary>Names the <c>SHD_*</c> bits, the <c>shield_bit_name</c> port.</summary>
    /// <param name="flags">Shield vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Shield(ShieldFlags flags)
    {
        StringBuilder names = new(BuilderCapacity);

        Add(names, (ulong)flags, (ulong)ShieldFlags.ProtectVoodoo, "prot_voodoo");
        Add(names, (ulong)flags, (ulong)ShieldFlags.Invisible, "invisible");
        Add(names, (ulong)flags, (ulong)ShieldFlags.Ice, "ice");
        Add(names, (ulong)flags, (ulong)ShieldFlags.Fire, "fire");
        Add(names, (ulong)flags, (ulong)ShieldFlags.Shock, "shock");
        Add(names, (ulong)flags, (ulong)ShieldFlags.Sanctuary, "sanctuary");
        Add(names, (ulong)flags, (ulong)ShieldFlags.ProtectEvil, "prot_evil");
        Add(names, (ulong)flags, (ulong)ShieldFlags.ProtectGood, "prot_good");

        return Text(names);
    }

    /// <summary>Names the <c>ITEM_*</c> bits, the <c>extra_bit_name</c> port.</summary>
    /// <param name="flags">Extra flag vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Extra(ExtraFlags flags)
    {
        StringBuilder names = new(BuilderCapacity);

        Add(names, (ulong)flags, (ulong)ExtraFlags.Glow, "glow");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Hum, "hum");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Dark, "dark");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Lock, "lock");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Evil, "evil");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Invis, "invis");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Magic, "magic");
        Add(names, (ulong)flags, (ulong)ExtraFlags.NoDrop, "nodrop");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Bless, "bless");
        Add(names, (ulong)flags, (ulong)ExtraFlags.AntiGood, "anti-good");
        Add(names, (ulong)flags, (ulong)ExtraFlags.AntiEvil, "anti-evil");
        Add(names, (ulong)flags, (ulong)ExtraFlags.AntiNeutral, "anti-neutral");
        Add(names, (ulong)flags, (ulong)ExtraFlags.NoRemove, "noremove");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Inventory, "inventory");
        Add(names, (ulong)flags, (ulong)ExtraFlags.NoPurge, "nopurge");
        Add(names, (ulong)flags, (ulong)ExtraFlags.RotDeath, "rot_death");
        Add(names, (ulong)flags, (ulong)ExtraFlags.VisDeath, "vis_death");
        Add(names, (ulong)flags, (ulong)ExtraFlags.NoSac, "no_sac");
        Add(names, (ulong)flags, (ulong)ExtraFlags.NonMetal, "non_metal");
        Add(names, (ulong)flags, (ulong)ExtraFlags.NoLocate, "no_locate");
        Add(names, (ulong)flags, (ulong)ExtraFlags.MeltDrop, "melt_drop");
        Add(names, (ulong)flags, (ulong)ExtraFlags.HadTimer, "had_timer");
        Add(names, (ulong)flags, (ulong)ExtraFlags.SellExtract, "sell_extract");
        Add(names, (ulong)flags, (ulong)ExtraFlags.BurnProof, "burn_proof");
        Add(names, (ulong)flags, (ulong)ExtraFlags.NoUncurse, "no_uncurse");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Quest, "quest");
        Add(names, (ulong)flags, (ulong)ExtraFlags.Forced, "forced");
        Add(names, (ulong)flags, (ulong)ExtraFlags.QuestPoint, "questpoint");

        return Text(names);
    }

    /// <summary>
    /// Names a damage-immunity vector, the <c>imm_bit_name</c> port, which the source also uses
    /// for resistances and vulnerabilities.
    /// </summary>
    /// <param name="flags">Immunity vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Immunity(ImmunityFlags flags) =>
        DamageNames(
            (ulong)flags,
            (ulong)ImmunityFlags.Summon,
            (ulong)ImmunityFlags.Charm,
            (ulong)ImmunityFlags.Magic,
            (ulong)ImmunityFlags.Weapon,
            (ulong)ImmunityFlags.Bash,
            (ulong)ImmunityFlags.Pierce,
            (ulong)ImmunityFlags.Slash,
            (ulong)ImmunityFlags.Fire,
            (ulong)ImmunityFlags.Cold,
            (ulong)ImmunityFlags.Lightning,
            (ulong)ImmunityFlags.Acid,
            (ulong)ImmunityFlags.Poison,
            (ulong)ImmunityFlags.Negative,
            (ulong)ImmunityFlags.Holy,
            (ulong)ImmunityFlags.Energy,
            (ulong)ImmunityFlags.Mental,
            (ulong)ImmunityFlags.Disease,
            (ulong)ImmunityFlags.Drowning,
            (ulong)ImmunityFlags.Light,
            (ulong)ImmunityFlags.Iron,
            (ulong)ImmunityFlags.Wood,
            (ulong)ImmunityFlags.Silver);

    /// <summary>Names a damage-resistance vector.</summary>
    /// <param name="flags">Resistance vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Resistance(ResistanceFlags flags) =>
        DamageNames(
            (ulong)flags,
            (ulong)ResistanceFlags.Summon,
            (ulong)ResistanceFlags.Charm,
            (ulong)ResistanceFlags.Magic,
            (ulong)ResistanceFlags.Weapon,
            (ulong)ResistanceFlags.Bash,
            (ulong)ResistanceFlags.Pierce,
            (ulong)ResistanceFlags.Slash,
            (ulong)ResistanceFlags.Fire,
            (ulong)ResistanceFlags.Cold,
            (ulong)ResistanceFlags.Lightning,
            (ulong)ResistanceFlags.Acid,
            (ulong)ResistanceFlags.Poison,
            (ulong)ResistanceFlags.Negative,
            (ulong)ResistanceFlags.Holy,
            (ulong)ResistanceFlags.Energy,
            (ulong)ResistanceFlags.Mental,
            (ulong)ResistanceFlags.Disease,
            (ulong)ResistanceFlags.Drowning,
            (ulong)ResistanceFlags.Light,
            (ulong)ResistanceFlags.Iron,
            (ulong)ResistanceFlags.Wood,
            (ulong)ResistanceFlags.Silver);

    /// <summary>Names a damage-vulnerability vector.</summary>
    /// <param name="flags">Vulnerability vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Vulnerability(VulnerabilityFlags flags) =>
        DamageNames(
            (ulong)flags,
            (ulong)VulnerabilityFlags.Summon,
            (ulong)VulnerabilityFlags.Charm,
            (ulong)VulnerabilityFlags.Magic,
            (ulong)VulnerabilityFlags.Weapon,
            (ulong)VulnerabilityFlags.Bash,
            (ulong)VulnerabilityFlags.Pierce,
            (ulong)VulnerabilityFlags.Slash,
            (ulong)VulnerabilityFlags.Fire,
            (ulong)VulnerabilityFlags.Cold,
            (ulong)VulnerabilityFlags.Lightning,
            (ulong)VulnerabilityFlags.Acid,
            (ulong)VulnerabilityFlags.Poison,
            (ulong)VulnerabilityFlags.Negative,
            (ulong)VulnerabilityFlags.Holy,
            (ulong)VulnerabilityFlags.Energy,
            (ulong)VulnerabilityFlags.Mental,
            (ulong)VulnerabilityFlags.Disease,
            (ulong)VulnerabilityFlags.Drowning,
            (ulong)VulnerabilityFlags.Light,
            (ulong)VulnerabilityFlags.Iron,
            (ulong)VulnerabilityFlags.Wood,
            (ulong)VulnerabilityFlags.Silver);

    /// <summary>Names the <c>WEAPON_*</c> bits, the <c>weapon_bit_name</c> port.</summary>
    /// <param name="flags">Weapon flag vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Weapon(WeaponFlags flags)
    {
        StringBuilder names = new(BuilderCapacity);

        Add(names, (ulong)flags, (ulong)WeaponFlags.Flaming, "flaming");
        Add(names, (ulong)flags, (ulong)WeaponFlags.Frost, "frost");
        Add(names, (ulong)flags, (ulong)WeaponFlags.Vampiric, "vampiric");
        Add(names, (ulong)flags, (ulong)WeaponFlags.Sharp, "sharp");
        Add(names, (ulong)flags, (ulong)WeaponFlags.Vorpal, "vorpal");
        Add(names, (ulong)flags, (ulong)WeaponFlags.TwoHands, "two-handed");
        Add(names, (ulong)flags, (ulong)WeaponFlags.Shocking, "shocking");
        Add(names, (ulong)flags, (ulong)WeaponFlags.Poison, "poison");

        return Text(names);
    }

    /// <summary>Names the <c>CONT_*</c> bits, the <c>cont_bit_name</c> port.</summary>
    /// <param name="flags">Container flag vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Container(int flags)
    {
        StringBuilder names = new(BuilderCapacity);

        Add(names, (ulong)flags, ContainerFlags.Closeable, "closable");
        Add(names, (ulong)flags, ContainerFlags.Pickproof, "pickproof");
        Add(names, (ulong)flags, ContainerFlags.Closed, "closed");
        Add(names, (ulong)flags, ContainerFlags.Locked, "locked");

        return Text(names);
    }

    /// <summary>
    /// Names the shared <c>act</c> field, the <c>act_bit_name</c> port.
    /// </summary>
    /// <param name="flags">The <c>act</c> word, holding <c>ACT_*</c> for a mobile and <c>PLR_*</c> for a player.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    /// <remarks>
    /// The two halves of this field overlap on purpose and are read by the same routine, so the
    /// argument is the raw word rather than either enum. A mobile prints <c>npc</c> and its
    /// <c>ACT_*</c> bits; a player prints <c>player</c> and its <c>PLR_*</c> bits, in the source's
    /// own order, which is not the bit order.
    /// </remarks>
    public static string Act(ulong flags)
    {
        StringBuilder names = new(BuilderCapacity);

        if ((flags & (ulong)ActFlags.IsNpc) != 0)
        {
            Append(names, "npc");
            Add(names, flags, (ulong)ActFlags.Sentinel, "sentinel");
            Add(names, flags, (ulong)ActFlags.Scavenger, "scavenger");
            Add(names, flags, (ulong)ActFlags.Aggressive, "aggressive");
            Add(names, flags, (ulong)ActFlags.StayArea, "stay_area");
            Add(names, flags, (ulong)ActFlags.Wimpy, "wimpy");
            Add(names, flags, (ulong)ActFlags.Pet, "pet");
            Add(names, flags, (ulong)ActFlags.Train, "train");
            Add(names, flags, (ulong)ActFlags.Practice, "practice");
            Add(names, flags, (ulong)ActFlags.Undead, "undead");
            Add(names, flags, (ulong)ActFlags.Cleric, "cleric");
            Add(names, flags, (ulong)ActFlags.Mage, "mage");
            Add(names, flags, (ulong)ActFlags.Thief, "thief");
            Add(names, flags, (ulong)ActFlags.Warrior, "warrior");
            Add(names, flags, (ulong)ActFlags.Ranger, "ranger");
            Add(names, flags, (ulong)ActFlags.Druid, "druid");
            Add(names, flags, (ulong)ActFlags.Vampire, "vampire");
            Add(names, flags, (ulong)ActFlags.NoAlign, "no_align");
            Add(names, flags, (ulong)ActFlags.NoPurge, "no_purge");
            Add(names, flags, (ulong)ActFlags.IsHealer, "healer");
            Add(names, flags, (ulong)ActFlags.IsSatan, "evil_priest");
            Add(names, flags, (ulong)ActFlags.IsPriest, "priest");
            Add(names, flags, (ulong)ActFlags.IsChanger, "changer");
            Add(names, flags, (ulong)ActFlags.NoBody, "no_body");
            Add(names, flags, (ulong)ActFlags.NoBodyDrop, "nobd_drop");
            Add(names, flags, (ulong)ActFlags.Gain, "skill_train");
            Add(names, flags, (ulong)ActFlags.UpdateAlways, "update_always");

            return Text(names);
        }

        Append(names, "player");
        Add(names, flags, (ulong)PlayerFlags.Colour, "colour");
        Add(names, flags, (ulong)PlayerFlags.AutoAssist, "autoassist");
        Add(names, flags, (ulong)PlayerFlags.AutoExit, "autoexit");
        Add(names, flags, (ulong)PlayerFlags.AutoLoot, "autoloot");
        Add(names, flags, (ulong)PlayerFlags.AutoSac, "autosac");
        Add(names, flags, (ulong)PlayerFlags.AutoGold, "autogold");
        Add(names, flags, (ulong)PlayerFlags.AutoSplit, "autosplit");
        Add(names, flags, (ulong)PlayerFlags.HolyLight, "holy_light");
        Add(names, flags, (ulong)PlayerFlags.CanLoot, "loot_corpse");
        Add(names, flags, (ulong)PlayerFlags.NoSummon, "no_summon");
        Add(names, flags, (ulong)PlayerFlags.NoFollow, "no_follow");
        Add(names, flags, (ulong)PlayerFlags.NoTran, "no_transport");
        Add(names, flags, (ulong)PlayerFlags.Freeze, "frozen");
        Add(names, flags, (ulong)PlayerFlags.Twit, "twit");

        return Text(names);
    }

    /// <summary>Names the <c>COMM_*</c> bits, the <c>comm_bit_name</c> port.</summary>
    /// <param name="flags">Communication flag vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Comm(CommFlags flags)
    {
        StringBuilder names = new(BuilderCapacity);
        ulong bits = (ulong)flags;

        Add(names, bits, (ulong)CommFlags.Quiet, "quiet");
        Add(names, bits, (ulong)CommFlags.Deaf, "deaf");
        Add(names, bits, (ulong)CommFlags.NoWiz, "no_wiz");
        Add(names, bits, (ulong)CommFlags.NoOoc, "no_ooc");
        Add(names, bits, (ulong)CommFlags.NoAnnounce, "no_announce");
        Add(names, bits, (ulong)CommFlags.NoGossip, "no_gossip");
        Add(names, bits, (ulong)CommFlags.NoCGossip, "no_cgossip");
        Add(names, bits, (ulong)CommFlags.NoQGossip, "no_qgossip");
        Add(names, bits, (ulong)CommFlags.NoAsk, "no_ask");
        Add(names, bits, (ulong)CommFlags.NoMusic, "no_music");
        Add(names, bits, (ulong)CommFlags.NoQuote, "no_quote");
        Add(names, bits, (ulong)CommFlags.Compact, "compact");
        Add(names, bits, (ulong)CommFlags.Brief, "brief");
        Add(names, bits, (ulong)CommFlags.Long, "long");
        Add(names, bits, (ulong)CommFlags.Store, "autostore");
        Add(names, bits, (ulong)CommFlags.Prompt, "prompt");
        Add(names, bits, (ulong)CommFlags.Combine, "combine");
        Add(names, bits, (ulong)CommFlags.NoEmote, "no_emote");
        Add(names, bits, (ulong)CommFlags.NoShout, "no_shout");
        Add(names, bits, (ulong)CommFlags.NoTell, "no_tell");
        Add(names, bits, (ulong)CommFlags.NoChannels, "no_channels");
        Add(names, bits, (ulong)CommFlags.NoSocial, "nosocial");

        return Text(names);
    }

    /// <summary>Names the <c>OFF_*</c> and <c>ASSIST_*</c> bits, the <c>off_bit_name</c> port.</summary>
    /// <param name="flags">Offense flag vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Offense(OffenseFlags flags)
    {
        StringBuilder names = new(BuilderCapacity);
        ulong bits = (ulong)flags;

        Add(names, bits, (ulong)OffenseFlags.AreaAttack, "area attack");
        Add(names, bits, (ulong)OffenseFlags.Backstab, "backstab");
        Add(names, bits, (ulong)OffenseFlags.Bash, "bash");
        Add(names, bits, (ulong)OffenseFlags.Berserk, "berserk");
        Add(names, bits, (ulong)OffenseFlags.Disarm, "disarm");
        Add(names, bits, (ulong)OffenseFlags.Dodge, "dodge");
        Add(names, bits, (ulong)OffenseFlags.Fade, "fade");
        Add(names, bits, (ulong)OffenseFlags.Fast, "fast");
        Add(names, bits, (ulong)OffenseFlags.Kick, "kick");
        Add(names, bits, (ulong)OffenseFlags.KickDirt, "kick_dirt");
        Add(names, bits, (ulong)OffenseFlags.Parry, "parry");
        Add(names, bits, (ulong)OffenseFlags.Rescue, "rescue");
        Add(names, bits, (ulong)OffenseFlags.Tail, "tail");
        Add(names, bits, (ulong)OffenseFlags.Trip, "trip");
        Add(names, bits, (ulong)OffenseFlags.Crush, "crush");
        Add(names, bits, (ulong)OffenseFlags.AssistAll, "assist_all");
        Add(names, bits, (ulong)OffenseFlags.AssistAlign, "assist_align");
        Add(names, bits, (ulong)OffenseFlags.AssistRace, "assist_race");
        Add(names, bits, (ulong)OffenseFlags.AssistPlayers, "assist_players");
        Add(names, bits, (ulong)OffenseFlags.AssistGuard, "assist_guard");
        Add(names, bits, (ulong)OffenseFlags.AssistVnum, "assist_vnum");

        return Text(names);
    }

    /// <summary>Names the <c>FORM_*</c> bits, the <c>form_bit_name</c> port.</summary>
    /// <param name="flags">Form flag vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    /// <remarks>
    /// Poison and edible are the two bits the source treats as exclusive: it prints whichever of
    /// the pair is set, and edible only when poison is not, which is kept here.
    /// </remarks>
    public static string Form(FormFlags flags)
    {
        StringBuilder names = new(BuilderCapacity);
        ulong bits = (ulong)flags;

        if ((bits & (ulong)FormFlags.Poison) != 0)
        {
            Append(names, "poison");
        }
        else if ((bits & (ulong)FormFlags.Edible) != 0)
        {
            Append(names, "edible");
        }

        Add(names, bits, (ulong)FormFlags.Magical, "magical");
        Add(names, bits, (ulong)FormFlags.InstantDecay, "instant_rot");
        Add(names, bits, (ulong)FormFlags.Other, "other");
        Add(names, bits, (ulong)FormFlags.Animal, "animal");
        Add(names, bits, (ulong)FormFlags.Sentient, "sentient");
        Add(names, bits, (ulong)FormFlags.Undead, "undead");
        Add(names, bits, (ulong)FormFlags.Construct, "construct");
        Add(names, bits, (ulong)FormFlags.Mist, "mist");
        Add(names, bits, (ulong)FormFlags.Intangible, "intangible");
        Add(names, bits, (ulong)FormFlags.Biped, "biped");
        Add(names, bits, (ulong)FormFlags.Centaur, "centaur");
        Add(names, bits, (ulong)FormFlags.Insect, "insect");
        Add(names, bits, (ulong)FormFlags.Spider, "spider");
        Add(names, bits, (ulong)FormFlags.Crustacean, "crustacean");
        Add(names, bits, (ulong)FormFlags.Worm, "worm");
        Add(names, bits, (ulong)FormFlags.Blob, "blob");
        Add(names, bits, (ulong)FormFlags.Mammal, "mammal");
        Add(names, bits, (ulong)FormFlags.Bird, "bird");
        Add(names, bits, (ulong)FormFlags.Reptile, "reptile");
        Add(names, bits, (ulong)FormFlags.Snake, "snake");
        Add(names, bits, (ulong)FormFlags.Dragon, "dragon");
        Add(names, bits, (ulong)FormFlags.Amphibian, "amphibian");
        Add(names, bits, (ulong)FormFlags.Fish, "fish");
        Add(names, bits, (ulong)FormFlags.ColdBlood, "cold_blooded");

        return Text(names);
    }

    /// <summary>Names the <c>PART_*</c> bits, the <c>part_bit_name</c> port.</summary>
    /// <param name="flags">Body-part flag vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Parts(PartFlags flags)
    {
        StringBuilder names = new(BuilderCapacity);
        ulong bits = (ulong)flags;

        Add(names, bits, (ulong)PartFlags.Head, "head");
        Add(names, bits, (ulong)PartFlags.Arms, "arms");
        Add(names, bits, (ulong)PartFlags.Legs, "legs");
        Add(names, bits, (ulong)PartFlags.Heart, "heart");
        Add(names, bits, (ulong)PartFlags.Brains, "brains");
        Add(names, bits, (ulong)PartFlags.Guts, "guts");
        Add(names, bits, (ulong)PartFlags.Hands, "hands");
        Add(names, bits, (ulong)PartFlags.Feet, "feet");
        Add(names, bits, (ulong)PartFlags.Fingers, "fingers");
        Add(names, bits, (ulong)PartFlags.Ear, "ears");
        Add(names, bits, (ulong)PartFlags.Eye, "eyes");
        Add(names, bits, (ulong)PartFlags.LongTongue, "long_tongue");
        Add(names, bits, (ulong)PartFlags.EyeStalks, "eyestalks");
        Add(names, bits, (ulong)PartFlags.Tentacles, "tentacles");
        Add(names, bits, (ulong)PartFlags.Fins, "fins");
        Add(names, bits, (ulong)PartFlags.Wings, "wings");
        Add(names, bits, (ulong)PartFlags.Tail, "tail");
        Add(names, bits, (ulong)PartFlags.Claws, "claws");
        Add(names, bits, (ulong)PartFlags.Fangs, "fangs");
        Add(names, bits, (ulong)PartFlags.Horns, "horns");
        Add(names, bits, (ulong)PartFlags.Scales, "scales");

        return Text(names);
    }

    /// <summary>Names the <c>ITEM_*</c> wear bits, the <c>wear_bit_name</c> port.</summary>
    /// <param name="flags">Wear flag vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Wear(WearFlags flags)
    {
        StringBuilder names = new(BuilderCapacity);
        ulong bits = (ulong)flags;

        Add(names, bits, (ulong)WearFlags.Take, "take");
        Add(names, bits, (ulong)WearFlags.WearFinger, "finger");
        Add(names, bits, (ulong)WearFlags.WearNeck, "neck");
        Add(names, bits, (ulong)WearFlags.WearBody, "torso");
        Add(names, bits, (ulong)WearFlags.WearHead, "head");
        Add(names, bits, (ulong)WearFlags.WearLegs, "legs");
        Add(names, bits, (ulong)WearFlags.WearFeet, "feet");
        Add(names, bits, (ulong)WearFlags.WearHands, "hands");
        Add(names, bits, (ulong)WearFlags.WearArms, "arms");
        Add(names, bits, (ulong)WearFlags.WearShield, "shield");
        Add(names, bits, (ulong)WearFlags.WearAbout, "body");
        Add(names, bits, (ulong)WearFlags.WearWaist, "waist");
        Add(names, bits, (ulong)WearFlags.WearWrist, "wrist");
        Add(names, bits, (ulong)WearFlags.Wield, "wield");
        Add(names, bits, (ulong)WearFlags.Hold, "hold");
        Add(names, bits, (ulong)WearFlags.WearFloat, "float");
        Add(names, bits, (ulong)WearFlags.WearFace, "face");
        Add(names, bits, (ulong)WearFlags.NoSac, "no_sac");

        return Text(names);
    }

    /// <summary>Names the <c>ROOM_*</c> bits, the <c>room_bit_name</c> port.</summary>
    /// <param name="flags">Room flag vector.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    public static string Room(RoomFlags flags)
    {
        StringBuilder names = new(BuilderCapacity);
        ulong bits = (ulong)flags;

        Add(names, bits, (ulong)RoomFlags.Dark, "dark");
        Add(names, bits, (ulong)RoomFlags.NoMob, "no_mob");
        Add(names, bits, (ulong)RoomFlags.Indoors, "indoors");
        Add(names, bits, (ulong)RoomFlags.Private, "private");
        Add(names, bits, (ulong)RoomFlags.Safe, "safe");
        Add(names, bits, (ulong)RoomFlags.Solitary, "solitary");
        Add(names, bits, (ulong)RoomFlags.PetShop, "pet_shop");
        Add(names, bits, (ulong)RoomFlags.NoRecall, "no_recall");
        Add(names, bits, (ulong)RoomFlags.ImpOnly, "imp");
        Add(names, bits, (ulong)RoomFlags.GodsOnly, "gods");
        Add(names, bits, (ulong)RoomFlags.HeroesOnly, "heroes");
        Add(names, bits, (ulong)RoomFlags.NewbiesOnly, "newbies");
        Add(names, bits, (ulong)RoomFlags.Law, "law");
        Add(names, bits, (ulong)RoomFlags.Nowhere, "nowhere");
        Add(names, bits, (ulong)RoomFlags.Locked, "locked");

        return Text(names);
    }

    /// <summary>
    /// The shared body of the three damage vectors, which hold the same bits in the same places.
    /// </summary>
    /// <param name="flags">Vector being named.</param>
    /// <param name="summon">Bit 0, summon.</param>
    /// <param name="charm">Bit 1, charm.</param>
    /// <param name="magic">Bit 2, magic.</param>
    /// <param name="weapon">Bit 3, weapon.</param>
    /// <param name="bash">Bit 4, blunt.</param>
    /// <param name="pierce">Bit 5, piercing.</param>
    /// <param name="slash">Bit 6, slashing.</param>
    /// <param name="fire">Bit 7, fire.</param>
    /// <param name="cold">Bit 8, cold.</param>
    /// <param name="lightning">Bit 9, lightning.</param>
    /// <param name="acid">Bit 10, acid.</param>
    /// <param name="poison">Bit 11, poison.</param>
    /// <param name="negative">Bit 12, negative.</param>
    /// <param name="holy">Bit 13, holy.</param>
    /// <param name="energy">Bit 14, energy.</param>
    /// <param name="mental">Bit 15, mental.</param>
    /// <param name="disease">Bit 16, disease.</param>
    /// <param name="drowning">Bit 17, drowning.</param>
    /// <param name="light">Bit 18, light.</param>
    /// <param name="iron">Bit 25, iron.</param>
    /// <param name="wood">Bit 23, wood.</param>
    /// <param name="silver">Bit 24, silver.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    private static string DamageNames(
        ulong flags,
        ulong summon,
        ulong charm,
        ulong magic,
        ulong weapon,
        ulong bash,
        ulong pierce,
        ulong slash,
        ulong fire,
        ulong cold,
        ulong lightning,
        ulong acid,
        ulong poison,
        ulong negative,
        ulong holy,
        ulong energy,
        ulong mental,
        ulong disease,
        ulong drowning,
        ulong light,
        ulong iron,
        ulong wood,
        ulong silver)
    {
        StringBuilder names = new(BuilderCapacity);

        Add(names, flags, summon, "summon");
        Add(names, flags, charm, "charm");
        Add(names, flags, magic, "magic");
        Add(names, flags, weapon, "weapon");
        Add(names, flags, bash, "blunt");
        Add(names, flags, pierce, "piercing");
        Add(names, flags, slash, "slashing");
        Add(names, flags, fire, "fire");
        Add(names, flags, cold, "cold");
        Add(names, flags, lightning, "lightning");
        Add(names, flags, acid, "acid");
        Add(names, flags, poison, "poison");
        Add(names, flags, negative, "negative");
        Add(names, flags, holy, "holy");
        Add(names, flags, energy, "energy");
        Add(names, flags, mental, "mental");
        Add(names, flags, disease, "disease");
        Add(names, flags, drowning, "drowning");
        Add(names, flags, light, "light");
        Add(names, flags, iron, "iron");
        Add(names, flags, wood, "wood");
        Add(names, flags, silver, "silver");

        return Text(names);
    }

    private static void Add(StringBuilder names, ulong flags, ulong bit, string name)
    {
        if ((flags & bit) != 0)
        {
            Append(names, name);
        }
    }

    private static void Append(StringBuilder names, string name)
    {
        if (names.Length > 0)
        {
            names.Append(Separator);
        }

        names.Append(name);
    }

    private static string Text(StringBuilder names) => names.Length == 0 ? None : names.ToString();
}
