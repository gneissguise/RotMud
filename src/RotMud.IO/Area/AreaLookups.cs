using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.IO.Area;

/// <summary>
/// Word-to-number tables used by the area loader. Names, order, and values
/// match the C tables in <c>ROT1_4Src/src/const.c</c>, <c>tables.c</c>,
/// <c>clans.c</c>, and <c>handler.c</c>. Word lookups use <c>str_prefix</c>
/// semantics: the input must be a case-insensitive prefix of a table name.
/// </summary>
internal static class AreaLookups
{
    internal readonly record struct NamedValue(string Name, int Value);
    internal readonly record struct SkillEntry(string Name, int Slot);
    internal readonly record struct TriggerEntry(string Name, MobProgTrigger Trigger);
    internal readonly record struct RaceEntry(
        string Name,
        ActFlags Act,
        AffectedBy Affected,
        OffenseFlags Offense,
        ImmunityFlags Immunity,
        ResistanceFlags Resistance,
        VulnerabilityFlags Vulnerability,
        ShieldFlags Shielded,
        FormFlags Form,
        PartFlags Parts);

    /// <summary>Race index of <c>human</c> in the C race table.</summary>
    internal const int HumanRace = 1;

    /// <summary>Returned by <c>weapon_type</c> for an unknown weapon class.</summary>
    internal const int WeaponExotic = 0;

    /// <summary><c>WEAPON_TWO_HANDS</c> bit in a legacy weapon value slot.</summary>
    internal const int TwoHandsWeaponFlag = 1 << 5;

    /// <summary><c>ITEM_SCROLL</c>.</summary>
    internal const int ItemScroll = 2;

    /// <summary><c>ITEM_WAND</c>.</summary>
    internal const int ItemWand = 3;

    /// <summary><c>ITEM_STAFF</c>.</summary>
    internal const int ItemStaff = 4;

    /// <summary><c>ITEM_WEAPON</c>.</summary>
    internal const int ItemWeapon = 5;

    /// <summary><c>ITEM_TREASURE</c>.</summary>
    internal const int ItemTreasure = 8;

    /// <summary><c>ITEM_ARMOR</c>.</summary>
    internal const int ItemArmor = 9;

    /// <summary><c>ITEM_POTION</c>.</summary>
    internal const int ItemPotion = 10;

    /// <summary><c>ITEM_MONEY</c>.</summary>
    internal const int ItemMoney = 20;

    /// <summary><c>ITEM_PILL</c>.</summary>
    internal const int ItemPill = 26;

    private static readonly NamedValue[] Items =
    [
        new("light", 1),
        new("scroll", 2),
        new("wand", 3),
        new("staff", 4),
        new("weapon", 5),
        new("treasure", 8),
        new("armor", 9),
        new("potion", 10),
        new("clothing", 11),
        new("furniture", 12),
        new("trash", 13),
        new("container", 15),
        new("drink", 17),
        new("key", 18),
        new("food", 19),
        new("money", 20),
        new("boat", 22),
        new("npc_corpse", 23),
        new("pc_corpse", 24),
        new("fountain", 25),
        new("pill", 26),
        new("protect", 27),
        new("map", 28),
        new("portal", 29),
        new("warp_stone", 30),
        new("room_key", 31),
        new("gem", 32),
        new("jewelry", 33),
        new("jukebox", 34),
        new("demon_stone", 35),
        new("exit", 36),
        new("pit", 37),
    ];

    private static readonly NamedValue[] Weapons =
    [
        new("sword", 1),
        new("mace", 4),
        new("dagger", 2),
        new("axe", 5),
        new("staff", 3),
        new("flail", 6),
        new("whip", 7),
        new("polearm", 8),
    ];

    private static readonly string[] Attacks =
    [
        "none", "slice", "stab", "slash", "whip", "claw", "blast", "pound", "crush", "grep", "bite", "pierce", "suction", "beating", "digestion", "charge", "slap", "punch", "wrath", "magic", "divine", "cleave", "scratch", "peck", "peckb", "chop", "sting", "smash", "shbite", "flbite", "frbite", "acbite", "chomp", "drain", "thrust", "slime", "shock", "thwack", "flame", "chill", "typo",
    ];

    private static readonly string[] Positions =
    [
        "dead", "mortally wounded", "incapacitated", "stunned", "sleeping", "resting", "sitting", "fighting", "standing",
    ];

    private static readonly string[] Sexes =
    [
        "none", "male", "female", "either",
    ];

    private static readonly string[] Sizes =
    [
        "tiny", "small", "medium", "large", "huge", "giant",
    ];

    private static readonly string[] Liquids =
    [
        "water", "beer", "red wine", "ale", "dark ale", "whisky", "lemonade", "firebreather", "local specialty", "slime mold juice", "milk", "tea", "coffee", "blood", "salt water", "coke", "root beer", "elvish wine", "white wine", "champagne", "mead", "rose wine", "benedictine wine", "vodka", "cranberry juice", "orange juice", "absinthe", "brandy", "aquavit", "schnapps", "icewine", "amontillado", "sherry", "framboise", "rum", "cordial", "dr pepper",
    ];

    private static readonly RaceEntry[] Races =
    [
        R("unique", "", "", "", "", "", "", "", "", ""),
        R("human", "", "", "", "", "", "", "", "AHMV", "ABCDEFGHIJK"),
        R("elf", "", "J", "", "", "B", "Z", "", "AHMV", "ABCDEFGHIJK"),
        R("dwarf", "", "J", "", "", "LQ", "R", "", "AHMV", "ABCDEFGHIJK"),
        R("giant", "", "", "", "", "HI", "PJ", "", "AHMV", "ABCDEFGHIJK"),
        R("pixie", "", "TEJ", "", "", "BP", "Z", "", "AHMV", "ABCDEFGHIJKP"),
        R("halfling", "", "U", "", "", "LQ", "S", "", "AHMV", "ABCDEFGHIJK"),
        R("halforc", "", "a", "", "", "CD", "P", "", "AHMV", "ABCDEFGHIJK"),
        R("goblin", "", "J", "", "", "P", "YSXN", "", "AHMV", "ABCDEFGHIJK"),
        R("halfelf", "", "L", "", "", "", "", "", "AHMV", "ABCDEFGHIJK"),
        R("avian", "", "TDFLJ", "", "", "J", "QL", "", "AHMV", "ABCDEFGHIJKP"),
        R("gnome", "", "J", "", "", "P", "R", "", "AHMV", "ABCDEFGHIJK"),
        R("draconian", "", "T", "", "LQ", "HI", "GFJ", "", "AHMV", "ABCDEFGHIJKPQ"),
        R("centaur", "", "", "", "", "", "", "", "AHMV", "ABCDEFGHIJK"),
        R("gnoll", "", "FZ", "", "", "", "Y", "", "AHMV", "ABCDEFGHIJKUV"),
        R("heucuva", "", "Z", "", "MLQ", "D", "NSY", "", "AHMV", "ABCGHIJK"),
        R("kenku", "", "LFJT", "", "", "I", "", "", "AHMV", "ABCDEFGHIJKP"),
        R("minotaur", "", "L", "", "L", "", "E", "", "AHMV", "ABCDEFGHIJKW"),
        R("satyr", "", "FCG", "", "H", "M", "NS", "", "AHMV", "ABCDEFGHIJK"),
        R("titan", "", "Da", "", "B", "D", "", "", "AHMV", "ABCDEFGHIJK"),
        R("bat", "", "TZ", "FH", "", "", "S", "", "AGV", "ACDEFHJKP"),
        R("bear", "", "", "OED", "", "EI", "", "", "AGV", "ABCDEFHJKUV"),
        R("cat", "", "Z", "HF", "", "", "", "", "AGV", "ACDEFHJKQUV"),
        R("centipede", "", "Z", "", "", "FI", "E", "", "ABGO", "ACK"),
        R("dog", "", "", "H", "", "", "", "", "AGV", "ACDEFHJKUV"),
        R("doll", "", "", "", "ILNMPQR", "ES", "GHKJO", "", "EJMc", "ABCGHK"),
        R("dragon", "", "JT", "", "", "HEB", "FI", "", "AHZ", "ACDEFGHIJKPQUVX"),
        R("fido", "", "", "FR", "", "", "C", "", "ABGV", "ACDEFHJKQV"),
        R("fox", "", "Z", "HF", "", "", "", "", "AGV", "ACDEFHJKQV"),
        R("hobgoblin", "", "J", "", "", "QL", "", "", "AHMV", "ABCDEFGHIJKY"),
        R("kobold", "", "J", "", "", "L", "C", "", "ABHMV", "ABCDEFGHIJKQ"),
        R("lizard", "", "", "", "", "L", "I", "", "AGXc", "ACDEFHKQV"),
        R("modron", "", "J", "RQ", "BQPNM", "HIK", "", "", "H", "ABCGHJK"),
        R("orc", "", "J", "", "", "Q", "S", "", "AHMV", "ABCDEFGHIJK"),
        R("pig", "", "", "", "", "", "", "", "AGV", "ACDEFHJK"),
        R("rabbit", "", "", "FH", "", "", "", "", "AGV", "ACDEFHJK"),
        R("school monster", "U", "", "", "BA", "", "C", "", "AMV", "ABCDEFHJKQU"),
        R("snake", "", "", "", "", "L", "I", "", "AGXYc", "ADEFKLQVX"),
        R("song bird", "", "T", "HF", "", "", "", "", "AGW", "ACDEFHKP"),
        R("troll", "", "cJF", "D", "", "BE", "HK", "", "ABHMV", "ABCDEFGHIJKUV"),
        R("water fowl", "", "bT", "", "", "R", "", "", "AGW", "ACDEFHKP"),
        R("wolf", "", "Z", "HF", "", "", "", "", "AGV", "ACDEFJKQV"),
        R("wyvern", "", "TDF", "CHF", "L", "", "S", "", "ABGZ", "ACDEFHJKQVX"),
        R("unique", "", "", "", "", "", "", "", "", ""),
    ];

    private static readonly string[] Classes =
    [
        "mage", "cleric", "thief", "warrior", "ranger", "druid", "vampire", "wizard", "priest", "mercenary", "gladiator", "strider", "sage", "lich",
    ];

    private static readonly string[] Clans =
    [
        "", "loner", "example", "empty_1", "empty_2", "empty_3", "empty_4", "empty_5", "empty_6", "empty_7", "empty_8", "empty_9", "empty_10", "empty_11", "rot",
    ];

    private static readonly SkillEntry[] Skills =
    [
        new("reserved", 0),
        new("acid blast", 70),
        new("animate", 239),
        new("armor", 1),
        new("bless", 3),
        new("blindness", 4),
        new("burning hands", 5),
        new("call lightning", 6),
        new("calm", 509),
        new("cancellation", 507),
        new("cause critical", 63),
        new("cause light", 62),
        new("cause serious", 64),
        new("chain lightning", 500),
        new("change sex", 82),
        new("charm person", 7),
        new("chill touch", 8),
        new("colour spray", 10),
        new("conjure", 280),
        new("continual light", 57),
        new("control weather", 11),
        new("create food", 12),
        new("create rose", 511),
        new("create spring", 80),
        new("create water", 13),
        new("cure blindness", 14),
        new("cure critical", 15),
        new("cure disease", 501),
        new("cure light", 16),
        new("cure poison", 43),
        new("cure serious", 61),
        new("curse", 17),
        new("demonfire", 505),
        new("detect evil", 18),
        new("detect good", 513),
        new("detect hidden", 44),
        new("detect invis", 19),
        new("detect magic", 20),
        new("detect poison", 21),
        new("dispel evil", 22),
        new("dispel good", 512),
        new("dispel magic", 59),
        new("earthquake", 23),
        new("empower", 234),
        new("enchant armor", 510),
        new("enchant weapon", 24),
        new("energy drain", 25),
        new("faerie fire", 72),
        new("faerie fog", 73),
        new("farsight", 521),
        new("fireball", 26),
        new("fireproof", 523),
        new("fireshield", 411),
        new("flamestrike", 65),
        new("floating disc", 522),
        new("fly", 56),
        new("frenzy", 504),
        new("gate", 83),
        new("giant strength", 39),
        new("harm", 27),
        new("haste", 502),
        new("heal", 28),
        new("heat metal", 516),
        new("holy word", 506),
        new("iceshield", 410),
        new("identify", 53),
        new("infravision", 77),
        new("invisibility", 29),
        new("know alignment", 58),
        new("lightning bolt", 30),
        new("locate object", 31),
        new("magic missile", 32),
        new("mass healing", 508),
        new("mass invis", 69),
        new("nexus", 520),
        new("pass door", 74),
        new("plague", 503),
        new("poison", 33),
        new("portal", 519),
        new("protection evil", 34),
        new("protection good", 514),
        new("protection voodoo", 345),
        new("quest pill", 530),
        new("ray of truth", 518),
        new("recharge", 517),
        new("refresh", 81),
        new("remove curse", 35),
        new("restore mana", 251),
        new("resurrect", 235),
        new("sanctuary", 36),
        new("shield", 67),
        new("shocking grasp", 53),
        new("shockshield", 412),
        new("sleep", 38),
        new("slow", 515),
        new("stone skin", 66),
        new("summon", 40),
        new("teleport", 2),
        new("transport", 524),
        new("ventriloquate", 41),
        new("voodoo", 286),
        new("weaken", 68),
        new("word of recall", 42),
        new("acid breath", 200),
        new("fire breath", 201),
        new("frost breath", 202),
        new("gas breath", 203),
        new("lightning breath", 204),
        new("general purpose", 401),
        new("high explosive", 402),
        new("axe", 0),
        new("dagger", 0),
        new("flail", 0),
        new("mace", 0),
        new("polearm", 0),
        new("shield block", 0),
        new("spear", 0),
        new("sword", 0),
        new("whip", 0),
        new("backstab", 0),
        new("bash", 0),
        new("berserk", 0),
        new("circle", 0),
        new("dirt kicking", 0),
        new("disarm", 0),
        new("dodge", 0),
        new("dual wield", 0),
        new("enhanced damage", 0),
        new("envenom", 0),
        new("feed", 0),
        new("gouge", 0),
        new("grip", 0),
        new("hand to hand", 0),
        new("kick", 0),
        new("parry", 0),
        new("rescue", 0),
        new("trip", 0),
        new("stun", 0),
        new("second attack", 0),
        new("third attack", 0),
        new("fourth attack", 0),
        new("fifth attack", 0),
        new("fast healing", 0),
        new("haggle", 0),
        new("hide", 0),
        new("lore", 0),
        new("meditation", 0),
        new("peek", 0),
        new("pick lock", 0),
        new("sneak", 0),
        new("steal", 0),
        new("scrolls", 0),
        new("staves", 0),
        new("track", 0),
        new("wands", 0),
        new("recall", 0),
    ];

    private static readonly TriggerEntry[] Triggers =
    [
        new("act", MobProgTrigger.Act),
        new("bribe", MobProgTrigger.Bribe),
        new("death", MobProgTrigger.Death),
        new("entry", MobProgTrigger.Entry),
        new("fight", MobProgTrigger.Fight),
        new("give", MobProgTrigger.Give),
        new("greet", MobProgTrigger.Greet),
        new("grall", MobProgTrigger.Grall),
        new("kill", MobProgTrigger.Kill),
        new("hpcnt", MobProgTrigger.Hpcnt),
        new("random", MobProgTrigger.Random),
        new("speech", MobProgTrigger.Speech),
        new("exit", MobProgTrigger.Exit),
        new("exall", MobProgTrigger.Exall),
        new("delay", MobProgTrigger.Delay),
        new("surr", MobProgTrigger.Surr),
    ];

    /// <summary>Looks up an item type; returns -1 when unknown.</summary>
    internal static int LookupItemType(ReadOnlySpan<char> name) => LookupValue(name, Items, -1);

    /// <summary>Looks up a weapon class; unknown names fall back to exotic.</summary>
    internal static int LookupWeaponType(ReadOnlySpan<char> name) => LookupValue(name, Weapons, WeaponExotic);

    /// <summary>Looks up an attack type; returns 0 (<c>none</c>) when unknown.</summary>
    internal static int LookupAttackType(ReadOnlySpan<char> name) => LookupIndex(name, Attacks, 0);

    /// <summary>Looks up a position; returns -1 when unknown.</summary>
    internal static int LookupPosition(ReadOnlySpan<char> name) => LookupIndex(name, Positions, -1);

    /// <summary>Looks up a sex; returns -1 when unknown.</summary>
    internal static int LookupSex(ReadOnlySpan<char> name) => LookupIndex(name, Sexes, -1);

    /// <summary>Looks up a size; returns -1 when unknown.</summary>
    internal static int LookupSize(ReadOnlySpan<char> name) => LookupIndex(name, Sizes, -1);

    /// <summary>Looks up a liquid type; returns -1 when unknown.</summary>
    internal static int LookupLiquid(ReadOnlySpan<char> name) => LookupIndex(name, Liquids, -1);

    /// <summary>Looks up a class; <c>paladin</c> aliases <c>strider</c>.</summary>
    internal static int LookupClass(ReadOnlySpan<char> name)
        => "paladin".AsSpan().StartsWith(name, StringComparison.OrdinalIgnoreCase)
            ? LookupIndex("strider", Classes, -1)
            : LookupIndex(name, Classes, -1);

    /// <summary>Looks up a clan; unknown names fall back to 0.</summary>
    internal static int LookupClan(ReadOnlySpan<char> name) => LookupIndex(name, Clans, 0);

    /// <summary>Looks up a race; unknown names fall back to 0 (<c>unique</c>).</summary>
    internal static int LookupRace(ReadOnlySpan<char> name)
    {
        for (int i = 0; i < Races.Length; i++)
        {
            if (Matches(Races[i].Name, name))
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>Returns the race entry at <paramref name="index"/>, or the first entry when out of range.</summary>
    internal static RaceEntry GetRace(int index)
        => index >= 0 && index < Races.Length ? Races[index] : Races[0];

    /// <summary>Looks up a skill by name; returns -1 when unknown.</summary>
    internal static int LookupSkill(ReadOnlySpan<char> name)
    {
        for (int i = 0; i < Skills.Length; i++)
        {
            if (Matches(Skills[i].Name, name))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Maps a legacy spell slot to its skill index; returns -1 when absent.</summary>
    internal static int LookupSlot(int slot)
    {
        if (slot <= 0)
        {
            return -1;
        }

        for (int i = 0; i < Skills.Length; i++)
        {
            if (Skills[i].Slot == slot)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Looks up a MobProg trigger word; returns <see cref="MobProgTrigger.None"/> when unknown.</summary>
    internal static MobProgTrigger LookupTrigger(ReadOnlySpan<char> name)
    {
        for (int i = 0; i < Triggers.Length; i++)
        {
            if (Matches(Triggers[i].Name, name))
            {
                return Triggers[i].Trigger;
            }
        }

        return MobProgTrigger.None;
    }

    private static int LookupIndex(ReadOnlySpan<char> name, string[] names, int notFound)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (Matches(names[i], name))
            {
                return i;
            }
        }

        return notFound;
    }

    private static int LookupValue(ReadOnlySpan<char> name, NamedValue[] table, int notFound)
    {
        for (int i = 0; i < table.Length; i++)
        {
            if (Matches(table[i].Name, name))
            {
                return table[i].Value;
            }
        }

        return notFound;
    }

    private static bool Matches(string candidate, ReadOnlySpan<char> name)
        => !name.IsEmpty
           && candidate.Length != 0
           && char.ToLowerInvariant(candidate[0]) == char.ToLowerInvariant(name[0])
           && candidate.AsSpan().StartsWith(name, StringComparison.OrdinalIgnoreCase);

    private static ulong Flags(string letters)
        => letters.Length == 0 ? 0UL : FlagParser.Parse(letters);

    private static RaceEntry R(
        string name,
        string act,
        string affected,
        string offense,
        string immunity,
        string resistance,
        string vulnerability,
        string shielded,
        string form,
        string parts)
        => new(
            name,
            (ActFlags)Flags(act),
            (AffectedBy)Flags(affected),
            (OffenseFlags)Flags(offense),
            (ImmunityFlags)Flags(immunity),
            (ResistanceFlags)Flags(resistance),
            (VulnerabilityFlags)Flags(vulnerability),
            (ShieldFlags)Flags(shielded),
            (FormFlags)Flags(form),
            (PartFlags)Flags(parts));
}
