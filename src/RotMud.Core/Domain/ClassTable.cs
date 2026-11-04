namespace RotMud.Core.Domain;

/// <summary>
/// <c>const.c</c>'s <c>class_table</c>: names, guild rooms, attribute primes, and
/// the hit-dice and mana columns that <c>advance_level</c> reads.
/// </summary>
/// <remarks>
/// <para>
/// Ported so far: each class name, the three guild room vnums used by the
/// <c>move_char</c> guild check, the prime attribute <c>get_curr_stat</c> needs for
/// its ceiling, the <c>hp_min</c>, <c>hp_max</c>, and <c>fMana</c> columns that
/// decide the per-level gain, and the <c>base_group</c> name that creation hands to
/// <c>group_add</c>. Weapon vnums and thac0 land with the object and combat systems.
/// <c>skill_adept</c> is a single 75 for all fourteen classes in ROT 1.4, so it lives
/// on <c>SkillGrants.SkillAdept</c> rather than as a column here.
/// </para>
/// <para>
/// A vnum can belong to more than one class. The source table gives mage and
/// wizard the same three rooms, and cleric and priest, thief and mercenary,
/// warrior and gladiator, ranger and strider, druid and sage, vampire and lich
/// each share a set as well, so membership has to be tested per class rather
/// than resolved to a single owner.
/// </para>
/// </remarks>
public static class ClassTable
{
    /// <summary><c>MAX_CLASS</c>: number of playable classes.</summary>
    public const int Count = 14;

    /// <summary><c>MAX_GUILD</c>: guild rooms per class.</summary>
    public const int GuildsPerClass = 3;

    private static readonly string[] Names =
    [
        "mage", "cleric", "thief", "warrior", "ranger", "druid", "vampire",
        "wizard", "priest", "mercenary", "gladiator", "strider", "sage", "lich",
    ];

    // who_name column: the three-letter code the who list shows.
    private static readonly string[] ShortNames =
    [
        "Mag", "Cle", "Thi", "War", "Ran", "Dru", "Vam",
        "Wiz", "Prs", "Mer", "Gla", "Str", "Sag", "Lic",
    ];

    private static readonly int[] GuildVnums =
    [
        3018, 9618, 18113, // mage
        3003, 9619, 5699,  // cleric
        3028, 9639, 5633,  // thief
        3022, 9633, 5613,  // warrior
        3372, 9752, 18111, // ranger
        3369, 9755, 18111, // druid
        3375, 9758, 18113, // vampire
        3018, 9618, 18113, // wizard
        3003, 9619, 5699,  // priest
        3028, 9639, 5633,  // mercenary
        3022, 9633, 5613,  // gladiator
        3372, 9752, 18111, // strider
        3369, 9755, 18111, // sage
        3375, 9758, 18113, // lich
    ];

    // attr_prime column, in the same order.
    private static readonly int[] Primes =
    [
        Stats.Intelligence, // mage
        Stats.Wisdom,       // cleric
        Stats.Dexterity,    // thief
        Stats.Strength,     // warrior
        Stats.Strength,     // ranger
        Stats.Wisdom,       // druid
        Stats.Constitution, // vampire
        Stats.Intelligence, // wizard
        Stats.Wisdom,       // priest
        Stats.Dexterity,    // mercenary
        Stats.Strength,     // gladiator
        Stats.Intelligence, // strider
        Stats.Wisdom,       // sage
        Stats.Constitution, // lich
    ];

    // hp_min column, in the same order.
    private static readonly int[] HitPointMinimums =
    [
        6, 7, 8, 13, 9, 7, 6, 6, -3, 8, 14, 10, 7, 6,
    ];

    // hp_max column, in the same order.
    private static readonly int[] HitPointMaximums =
    [
        8, 10, 13, 18, 13, 10, 8, 18, 20, 23, 25, 25, 20, 18,
    ];

    // base_group column, in the same order.
    private static readonly string[] BaseGroups =
    [
        "mage basics", "cleric basics", "thief basics", "warrior basics",
        "ranger basics", "druid basics", "vampire basics", "wizard basics",
        "priest basics", "mercenary basics", "gladiator basics", "strider basics",
        "sage basics", "lich basics",
    ];

    // default_group column, in the same order.
    private static readonly string[] DefaultGroups =
    [
        "mage default", "cleric default", "thief default", "warrior default",
        "ranger default", "druid default", "vampire default", "wizard default",
        "priest default", "mercenary default", "gladiator default", "strider default",
        "sage default", "lich default",
    ];

    // weapon column, as the skill the school weapon practises. class_table stores a vnum;
    // the vnum and the skill have a one-to-one mapping in weapon_table (const.c:102).
    private static readonly string[] WeaponSkills =
    [
        "dagger",  // mage
        "mace",    // cleric
        "dagger",  // thief
        "sword",   // warrior
        "spear",   // ranger
        "polearm", // druid
        "dagger",  // vampire
        "dagger",  // wizard
        "mace",    // priest
        "dagger",  // mercenary
        "sword",   // gladiator
        "dagger",  // strider
        "polearm", // sage
        "dagger",  // lich
    ];

    // fMana column, in the same order.
    private static readonly bool[] ManaClasses =
    [
        true,  // mage
        true,  // cleric
        false, // thief
        false, // warrior
        true,  // ranger
        true,  // druid
        true,  // vampire
        true,  // wizard
        true,  // priest
        false, // mercenary
        false, // gladiator
        true,  // strider
        true,  // sage
        true,  // lich
    ];

    // thac0_00 column, the attack roll a first level character starts from.
    private static readonly int[] AttackAtZeroColumn =
    [
        20, // mage
        20, // cleric
        20, // thief
        20, // warrior
        20, // ranger
        20, // druid
        20, // vampire
        10, // wizard
        10, // priest
        10, // mercenary
        10, // gladiator
        10, // strider
        10, // sage
        10, // lich
    ];

    // thac0_32 column, the attack roll a level 32 character reaches.
    private static readonly int[] AttackAtThirtyTwoColumn =
    [
        6,   // mage
        2,   // cleric
        -4,  // thief
        -10, // warrior
        -4,  // ranger
        0,   // druid
        -30, // vampire
        -4,  // wizard
        2,   // priest
        -14, // mercenary
        -20, // gladiator
        -14, // strider
        -10, // sage
        -40, // lich
    ];

    /// <summary>Class name, or an empty span when the index is out of range.</summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The class name as it appears in <c>class_table</c>.</returns>
    public static ReadOnlySpan<char> NameOf(int classIndex) =>
        (uint)classIndex < Count ? Names[classIndex] : default;

    /// <summary>Three-letter who-list code, the <c>who_name</c> column.</summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The code, or an empty span when the class is unknown.</returns>
    public static ReadOnlySpan<char> ShortNameOf(int classIndex) =>
        (uint)classIndex < Count ? ShortNames[classIndex] : default;

    /// <summary>Finds a class by name, the <c>class_lookup</c> of <c>act_wiz.c</c>.</summary>
    /// <param name="name">Name or prefix typed by the builder.</param>
    /// <returns>
    /// The class index, or -1 when nothing matches. <c>paladin</c> resolves to <c>strider</c>,
    /// which is the alias the source keeps.
    /// </returns>
    public static int Lookup(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return -1;
        }

        if (name.StartsWith("paladin", StringComparison.OrdinalIgnoreCase))
        {
            return Lookup("strider");
        }

        for (int index = 0; index < Count; index++)
        {
            ReadOnlySpan<char> candidate = Names[index];

            if (char.ToLowerInvariant(candidate[0]) == char.ToLowerInvariant(name[0])
                && candidate.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Prime attribute of a class, the <c>attr_prime</c> column.</summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>An index from <see cref="Stats"/>, or -1 when the class is unknown.</returns>
    public static int PrimeAttribute(int classIndex) =>
        (uint)classIndex < Count ? Primes[classIndex] : -1;

    /// <summary>Lowest hit points a level of this class can add.</summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The <c>hp_min</c> column, or 0 when the class is unknown.</returns>
    public static int HitPointMinimum(int classIndex) =>
        (uint)classIndex < Count ? HitPointMinimums[classIndex] : 0;

    /// <summary>Highest hit points a level of this class can add.</summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The <c>hp_max</c> column, or 0 when the class is unknown.</returns>
    public static int HitPointMaximum(int classIndex) =>
        (uint)classIndex < Count ? HitPointMaximums[classIndex] : 0;

    /// <summary>Whether the class gains full mana per level, the <c>fMana</c> column.</summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The <c>fMana</c> column, or <see langword="false"/> when the class is unknown.</returns>
    public static bool GainsMana(int classIndex) =>
        (uint)classIndex < Count && ManaClasses[classIndex];

    /// <summary>The creation group a class starts with, the <c>base_group</c> column.</summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The group name, or an empty span when the class is unknown.</returns>
    public static ReadOnlySpan<char> BaseGroupOf(int classIndex) =>
        (uint)classIndex < Count ? BaseGroups[classIndex] : default;

    /// <summary>
    /// The <c>default_group</c> column: the balanced package <c>nanny</c> buys when a new
    /// character declines to customize.
    /// </summary>
    /// <param name="classIndex">Class index.</param>
    /// <returns>The group name, or the empty span when the index is out of range.</returns>
    public static ReadOnlySpan<char> DefaultGroupOf(int classIndex) =>
        (uint)classIndex < Count ? DefaultGroups[classIndex] : default;

    /// <summary>
    /// The weapon skill a class starts with, the <c>weapon</c> column resolved through
    /// <c>weapon_table</c>.
    /// </summary>
    /// <param name="classIndex">Class index.</param>
    /// <returns>The skill name, or the empty span when the index is out of range.</returns>
    public static ReadOnlySpan<char> WeaponSkillOf(int classIndex) =>
        (uint)classIndex < Count ? WeaponSkills[classIndex] : default;

    /// <summary>
    /// The attack roll a level zero member of this class starts from, the
    /// <c>thac0_00</c> column that <c>one_hit</c> interpolates.
    /// </summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The column value, or 20 when the class is unknown.</returns>
    public static int AttackAtZero(int classIndex) =>
        (uint)classIndex < Count ? AttackAtZeroColumn[classIndex] : 20;

    /// <summary>
    /// The attack roll a level 32 member of this class reaches, the <c>thac0_32</c>
    /// column that <c>one_hit</c> interpolates.
    /// </summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The column value, or -4 when the class is unknown.</returns>
    public static int AttackAtThirtyTwo(int classIndex) =>
        (uint)classIndex < Count ? AttackAtThirtyTwoColumn[classIndex] : -4;

    /// <summary>Whether a room vnum is one of this class's guild rooms.</summary>
    /// <param name="classIndex">Class index from 0 to <see cref="Count"/> - 1.</param>
    /// <param name="vnum">Room vnum to test.</param>
    /// <returns><see langword="true"/> when the vnum is in this class's guild set.</returns>
    public static bool IsGuildRoom(int classIndex, int vnum)
    {
        if ((uint)classIndex >= Count)
        {
            return false;
        }

        int start = classIndex * GuildsPerClass;
        for (int index = 0; index < GuildsPerClass; index++)
        {
            if (GuildVnums[start + index] == vnum)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a room vnum is a guild room belonging to some other class, the
    /// <c>ts1</c> test in <c>move_char</c>.
    /// </summary>
    /// <param name="classIndex">Class index of the character that is moving.</param>
    /// <param name="vnum">Room vnum to test.</param>
    /// <returns><see langword="true"/> when another class owns the vnum.</returns>
    public static bool IsForeignGuildRoom(int classIndex, int vnum)
    {
        for (int index = 0; index < Count; index++)
        {
            if (index != classIndex && IsGuildRoom(index, vnum))
            {
                return true;
            }
        }

        return false;
    }
}
