using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>One playable race from <c>race_table</c> and <c>pc_race_table</c>.</summary>
/// <remarks>
/// The race flag contributions, the starting attributes, and the bonus skill groups are
/// what <c>nanny</c> copies onto a new character at <c>CON_GET_NEW_RACE</c>.
/// </remarks>
public sealed record PlayerRace
{
    /// <summary>Index into <c>race_table</c>, which is what <c>char_data.race</c> stores.</summary>
    public required int Index { get; init; }

    /// <summary>Name as <c>race_lookup</c> matches it.</summary>
    public required string Name { get; init; }

    /// <summary>Three-to-six character name shown by <c>who</c>.</summary>
    public required string WhoName { get; init; }

    /// <summary>Creation cost in points, from <c>pc_race_table</c>.</summary>
    public required int Points { get; init; }

    /// <summary>Size index the race imposes.</summary>
    public required int Size { get; init; }

    /// <summary>
    /// The <c>perm_stat</c> values a character of this race starts with, in
    /// <see cref="Stats"/> order.
    /// </summary>
    public required int[] StartingStats { get; init; }

    /// <summary>
    /// The per-attribute ceiling this race imposes, in <see cref="Stats"/> order.
    /// <c>get_curr_stat</c> adds four to it before clamping.
    /// </summary>
    public required int[] MaxStats { get; init; }

    /// <summary>
    /// Experience multiplier per class, from <c>pc_race_table.class_mult</c>, stored
    /// as a percentage.
    /// </summary>
    public required int[] ClassExperienceMultiplier { get; init; }

    /// <summary>
    /// The bonus skill groups from <c>pc_race_table.skills</c>, in source order.
    /// </summary>
    /// <remarks>
    /// The source stores a fixed five-slot array terminated by a null, so a race grants
    /// between none and two entries and the rest of the slots are unused. Every name here
    /// is also a row of <c>skill_table</c>, which is why <c>group_add</c> resolves them
    /// through the skill half of its lookup and hands the new character one percent.
    /// </remarks>
    public string[] Skills { get; init; } = [];

    /// <summary>The <c>affected_by</c> bits the race adds.</summary>
    public AffectedBy AffectedBy { get; init; }

    /// <summary>The <c>shielded_by</c> bits the race adds.</summary>
    public ShieldFlags ShieldedBy { get; init; }

    /// <summary>The <c>imm_flags</c> bits the race adds.</summary>
    public ImmunityFlags Immunity { get; init; }

    /// <summary>The <c>res_flags</c> bits the race adds.</summary>
    public ResistanceFlags Resistance { get; init; }

    /// <summary>The <c>vuln_flags</c> bits the race adds.</summary>
    public VulnerabilityFlags Vulnerability { get; init; }

    /// <summary>The body form the race imposes.</summary>
    public FormFlags Form { get; init; }

    /// <summary>The body parts the race has.</summary>
    public PartFlags Parts { get; init; }
}

/// <summary>
/// The playable half of <c>race_table</c> from <c>rot14-src/src/const.c:227</c>,
/// in source order so the index is the value <c>race_lookup</c> returns.
/// </summary>
/// <remarks>
/// <para>
/// Index 0 is the <c>"unique"</c> placeholder that no player may pick, so the
/// playable races run from 1 to 19. Saving the index rather than the name keeps
/// the document identical to a ROT player file.
/// </para>
/// <para>
/// Matching is the <c>race_lookup</c> rule: an exact name wins, otherwise a
/// unique prefix does. The C function compares against index 0 as well, which is
/// why <c>uni</c> resolves to the placeholder there; this port starts at index 1
/// and treats the placeholder as unplayable instead.
/// </para>
/// </remarks>
public static class RaceTable
{
    /// <summary><c>MAX_PC_RACE</c>: the table size, including the placeholder.</summary>
    public const int Count = 20;

    // SIZE_* from merc.h.
    private const int SizeTiny = 0;
    private const int SizeSmall = 1;
    private const int SizeMedium = 2;
    private const int SizeLarge = 3;
    private const int SizeHuge = 4;
    private const int SizeGiant = 5;

    // PART_* letters from race_table, decoded the same way flag_convert decodes
    // them: 'A' is bit 0. The strays such as minotaur's trailing 'W' are kept so
    // the bit vector matches the source exactly.
    private const string HumanoidParts = "A|B|C|D|E|F|G|H|I|J|K";

    private static readonly PlayerRace[] Races =
    [
        new()
        {
            Index = 1,
            Name = "human",
            WhoName = "Human",
            Points = 0,
            Size = SizeMedium,
            StartingStats = [13, 13, 13, 13, 13],
            MaxStats = [18, 18, 18, 18, 18],
            ClassExperienceMultiplier = [100, 100, 100, 100, 100, 100, 100, 90, 90, 90, 90, 90, 90, 90],
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 2,
            Name = "elf",
            WhoName = "Elf",
            Points = 5,
            Skills = ["sneak", "hide"],
            Size = SizeSmall,
            StartingStats = [12, 14, 13, 15, 11],
            MaxStats = [16, 20, 18, 21, 15],
            ClassExperienceMultiplier = [100, 125, 100, 120, 120, 105, 115, 90, 113, 90, 108, 95, 95, 104],
            AffectedBy = AffectedBy.Infrared,
            Resistance = ResistanceFlags.Charm,
            Vulnerability = VulnerabilityFlags.Iron,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 3,
            Name = "dwarf",
            WhoName = "Dwarf",
            Points = 8,
            Skills = ["berserk"],
            Size = SizeMedium,
            StartingStats = [14, 12, 13, 11, 15],
            MaxStats = [20, 16, 19, 15, 21],
            ClassExperienceMultiplier = [150, 100, 125, 100, 110, 110, 110, 135, 90, 113, 90, 113, 99, 99],
            AffectedBy = AffectedBy.Infrared,
            Resistance = ResistanceFlags.Poison | ResistanceFlags.Disease,
            Vulnerability = VulnerabilityFlags.Drowning,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 4,
            Name = "giant",
            WhoName = "Giant",
            Points = 6,
            Skills = ["bash", "fast healing"],
            Size = SizeLarge,
            StartingStats = [16, 11, 13, 11, 14],
            MaxStats = [22, 15, 18, 15, 20],
            ClassExperienceMultiplier = [200, 125, 150, 105, 125, 150, 120, 180, 113, 135, 95, 135, 135, 108],
            Resistance = ResistanceFlags.Fire | ResistanceFlags.Cold,
            Vulnerability = VulnerabilityFlags.Mental | VulnerabilityFlags.Lightning,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 5,
            Name = "pixie",
            WhoName = "Pixie",
            Points = 6,
            Size = SizeTiny,
            StartingStats = [10, 15, 15, 15, 10],
            MaxStats = [14, 21, 21, 20, 14],
            ClassExperienceMultiplier = [100, 100, 120, 200, 150, 100, 150, 90, 90, 108, 180, 95, 90, 135],
            AffectedBy = AffectedBy.Flying | AffectedBy.DetectMagic | AffectedBy.Infrared,
            Resistance = ResistanceFlags.Charm | ResistanceFlags.Mental,
            Vulnerability = VulnerabilityFlags.Iron,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts + "|P"),
        },
        new()
        {
            Index = 6,
            Name = "halfling",
            WhoName = "Hfling",
            Points = 5,
            Skills = ["sneak", "hide"],
            Size = SizeSmall,
            StartingStats = [11, 14, 12, 15, 13],
            MaxStats = [15, 20, 16, 21, 18],
            ClassExperienceMultiplier = [105, 120, 100, 150, 150, 120, 120, 95, 108, 90, 135, 108, 108, 108],
            AffectedBy = AffectedBy.PassDoor,
            Resistance = ResistanceFlags.Poison | ResistanceFlags.Disease,
            Vulnerability = VulnerabilityFlags.Light,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 7,
            Name = "halforc",
            WhoName = "Hf-Orc",
            Points = 6,
            Skills = ["fast healing"],
            Size = SizeMedium,
            StartingStats = [14, 11, 11, 14, 15],
            MaxStats = [19, 15, 15, 20, 21],
            ClassExperienceMultiplier = [200, 200, 120, 100, 125, 150, 105, 180, 180, 108, 90, 135, 135, 95],
            AffectedBy = AffectedBy.Berserk,
            Resistance = ResistanceFlags.Magic | ResistanceFlags.Weapon,
            Vulnerability = VulnerabilityFlags.Mental,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 8,
            Name = "goblin",
            WhoName = "Goblin",
            Points = 5,
            Skills = ["sneak", "hide"],
            Size = SizeSmall,
            StartingStats = [11, 14, 12, 15, 14],
            MaxStats = [16, 20, 16, 19, 20],
            ClassExperienceMultiplier = [105, 125, 110, 125, 120, 120, 110, 95, 113, 99, 113, 99, 108, 99],
            AffectedBy = AffectedBy.Infrared,
            Resistance = ResistanceFlags.Mental,
            Vulnerability = VulnerabilityFlags.Silver | VulnerabilityFlags.Light
                | VulnerabilityFlags.Wood | VulnerabilityFlags.Holy,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 9,
            Name = "halfelf",
            WhoName = "Hf-Elf",
            Points = 2,
            Size = SizeMedium,
            StartingStats = [12, 13, 14, 13, 13],
            MaxStats = [17, 18, 19, 18, 18],
            ClassExperienceMultiplier = [105, 105, 105, 105, 105, 105, 105, 95, 95, 95, 95, 95, 95, 95],
            AffectedBy = AffectedBy.FarSight,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 10,
            Name = "avian",
            WhoName = "Avian",
            Points = 5,
            Size = SizeLarge,
            StartingStats = [12, 14, 15, 11, 12],
            MaxStats = [17, 19, 20, 16, 17],
            ClassExperienceMultiplier = [110, 105, 150, 125, 120, 100, 120, 99, 95, 135, 113, 108, 90, 108],
            AffectedBy = AffectedBy.Flying | AffectedBy.DetectInvis | AffectedBy.DetectHidden
                | AffectedBy.FarSight | AffectedBy.Infrared,
            Resistance = ResistanceFlags.Lightning,
            Vulnerability = VulnerabilityFlags.Disease | VulnerabilityFlags.Poison,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts + "|P"),
        },
        new()
        {
            Index = 11,
            Name = "gnome",
            WhoName = "Gnome",
            Points = 4,
            Size = SizeSmall,
            StartingStats = [11, 15, 14, 12, 12],
            MaxStats = [16, 20, 19, 15, 15],
            ClassExperienceMultiplier = [100, 110, 150, 150, 125, 105, 150, 90, 99, 135, 135, 99, 95, 135],
            AffectedBy = AffectedBy.Infrared,
            Resistance = ResistanceFlags.Mental,
            Vulnerability = VulnerabilityFlags.Drowning,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 12,
            Name = "draconian",
            WhoName = "Dracon",
            Points = 11,
            Skills = ["fast healing"],
            Size = SizeHuge,
            StartingStats = [16, 13, 12, 11, 15],
            MaxStats = [22, 18, 16, 15, 21],
            ClassExperienceMultiplier = [125, 150, 200, 100, 110, 125, 150, 113, 135, 180, 90, 108, 113, 135],
            AffectedBy = AffectedBy.Flying,
            Immunity = ImmunityFlags.Poison | ImmunityFlags.Disease,
            Resistance = ResistanceFlags.Fire | ResistanceFlags.Cold,
            Vulnerability = VulnerabilityFlags.Slash | VulnerabilityFlags.Pierce
                | VulnerabilityFlags.Lightning,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts + "|P|Q"),
        },
        new()
        {
            Index = 13,
            Name = "centaur",
            WhoName = "Centr",
            Points = 9,
            Skills = ["enhanced damage"],
            Size = SizeLarge,
            StartingStats = [15, 12, 10, 8, 16],
            MaxStats = [20, 17, 15, 13, 21],
            ClassExperienceMultiplier = [100, 110, 100, 175, 110, 110, 95, 90, 100, 90, 165, 100, 100, 85],
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 14,
            Name = "gnoll",
            WhoName = "Gnoll",
            Points = 7,
            Size = SizeLarge,
            StartingStats = [15, 11, 10, 16, 15],
            MaxStats = [20, 16, 15, 20, 19],
            ClassExperienceMultiplier = [110, 110, 125, 110, 175, 110, 110, 100, 100, 115, 100, 165, 100, 100],
            AffectedBy = AffectedBy.DetectHidden | AffectedBy.DarkVision,
            Vulnerability = VulnerabilityFlags.Silver,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts + "|U|V"),
        },
        new()
        {
            Index = 15,
            Name = "heucuva",
            WhoName = "Heucuv",
            Points = 10,
            Skills = ["second attack"],
            Size = SizeMedium,
            StartingStats = [20, 5, 5, 20, 20],
            MaxStats = [25, 10, 10, 25, 25],
            ClassExperienceMultiplier = [110, 110, 110, 100, 110, 110, 100, 100, 100, 100, 90, 100, 100, 90],
            AffectedBy = AffectedBy.DarkVision,
            Immunity = ImmunityFlags.Negative | ImmunityFlags.Poison | ImmunityFlags.Disease,
            Resistance = ResistanceFlags.Weapon,
            Vulnerability = VulnerabilityFlags.Holy | VulnerabilityFlags.Light
                | VulnerabilityFlags.Silver,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters("A|B|C|G|H|I|J|K"),
        },
        new()
        {
            Index = 16,
            Name = "kenku",
            WhoName = "Kenku",
            Points = 5,
            Skills = ["meditation"],
            Size = SizeMedium,
            StartingStats = [14, 14, 16, 15, 14],
            MaxStats = [19, 19, 21, 20, 19],
            ClassExperienceMultiplier = [125, 110, 150, 150, 110, 125, 180, 115, 100, 140, 140, 100, 115, 170],
            AffectedBy = AffectedBy.FarSight | AffectedBy.DetectHidden | AffectedBy.Infrared
                | AffectedBy.Flying,
            Resistance = ResistanceFlags.Cold,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts + "|P"),
        },
        new()
        {
            Index = 17,
            Name = "minotaur",
            WhoName = "Minotr",
            Points = 7,
            Skills = ["enhanced damage"],
            Size = SizeLarge,
            StartingStats = [18, 11, 10, 11, 17],
            MaxStats = [23, 16, 15, 16, 22],
            ClassExperienceMultiplier = [110, 110, 110, 95, 110, 110, 110, 100, 100, 100, 85, 100, 100, 100],
            AffectedBy = AffectedBy.FarSight,
            Immunity = ImmunityFlags.Poison,
            Vulnerability = VulnerabilityFlags.Bash,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts + "|W"),
        },
        new()
        {
            Index = 18,
            Name = "satyr",
            WhoName = "Satyr",
            Points = 6,
            Size = SizeLarge,
            StartingStats = [18, 14, 5, 9, 16],
            MaxStats = [23, 19, 10, 14, 21],
            ClassExperienceMultiplier = [110, 110, 110, 175, 110, 110, 150, 100, 100, 100, 165, 100, 100, 140],
            AffectedBy = AffectedBy.DetectHidden | AffectedBy.DetectEvil | AffectedBy.DetectGood,
            Immunity = ImmunityFlags.Fire,
            Resistance = ResistanceFlags.Negative,
            Vulnerability = VulnerabilityFlags.Holy | VulnerabilityFlags.Light,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
        new()
        {
            Index = 19,
            Name = "titan",
            WhoName = "Titan",
            Points = 11,
            Skills = ["fast healing"],
            Size = SizeGiant,
            StartingStats = [20, 13, 13, 10, 20],
            MaxStats = [25, 18, 18, 15, 25],
            ClassExperienceMultiplier = [180, 105, 130, 105, 105, 130, 100, 170, 93, 115, 95, 95, 115, 98],
            AffectedBy = AffectedBy.DetectInvis | AffectedBy.Berserk,
            Immunity = ImmunityFlags.Charm,
            Resistance = ResistanceFlags.Weapon,
            Form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
            Parts = DecodeLetters(HumanoidParts),
        },
    ];

    /// <summary>Playable races in <c>race_table</c> order.</summary>
    public static IReadOnlyList<PlayerRace> Playable => Races;

    /// <summary>Finds a playable race by exact name, then by unique prefix.</summary>
    /// <param name="name">Word typed at the race prompt.</param>
    /// <returns>The race, or <see langword="null"/> when nothing matches.</returns>
    public static PlayerRace? Lookup(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return null;
        }

        PlayerRace? prefixMatch = null;
        int prefixMatches = 0;

        foreach (PlayerRace race in Races)
        {
            if (race.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return race;
            }

            if (race.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                prefixMatch = race;
                prefixMatches++;
            }
        }

        return prefixMatches == 1 ? prefixMatch : null;
    }

    /// <summary>Finds a race by stored index.</summary>
    /// <param name="index">Value from <c>char_data.race</c>.</param>
    /// <returns>The race, or <see langword="null"/> for the placeholder or an unknown index.</returns>
    public static PlayerRace? At(int index)
    {
        foreach (PlayerRace race in Races)
        {
            if (race.Index == index)
            {
                return race;
            }
        }

        return null;
    }

    private static PartFlags DecodeLetters(string letters)
    {
        ulong bits = 0;

        foreach (char letter in letters)
        {
            if (letter is >= 'A' and <= 'Z')
            {
                bits |= 1UL << (letter - 'A');
            }
            else if (letter is >= 'a' and <= 'z')
            {
                bits |= 1UL << (26 + letter - 'a');
            }
        }

        return (PartFlags)bits;
    }
}
