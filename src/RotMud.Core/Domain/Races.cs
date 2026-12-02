// Ported from RoT 1.4 (rot14-src/src/const.c, race_table).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>One row of <c>race_table</c>: a name and the flag vectors it grants.</summary>
/// <param name="Name">Name <c>race_lookup</c> matches.</param>
/// <param name="Act">The race's <c>act</c> bits.</param>
/// <param name="Affected">The race's <c>affected_by</c> bits.</param>
/// <param name="Offense">The race's <c>off_flags</c> bits.</param>
/// <param name="Immunity">The race's <c>imm_flags</c> bits.</param>
/// <param name="Resistance">The race's <c>res_flags</c> bits.</param>
/// <param name="Vulnerability">The race's <c>vuln_flags</c> bits.</param>
/// <param name="Shielded">The race's <c>shielded_by</c> bits, which is ROT's own column.</param>
/// <param name="Form">The race's <c>form</c> bits.</param>
/// <param name="Parts">The race's <c>parts</c> bits.</param>
public readonly record struct RaceEntry(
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

/// <summary>
/// The whole of <c>const.c</c>'s <c>race_table</c>, the twenty-one playable races followed by
/// the creature races.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The table lives in Core rather than beside the area lexer because three layers read it: the
/// loader resolves a mobile's race column, <c>medit show</c> prints it back, and
/// <c>medit race</c> rejects a name that is not in it. <see cref="RaceTable"/> covers the
/// playable nineteen with their creation costs and statistics; this one covers every row a
/// mobile may name, which is why a dragon has a row here and none there.
/// </para>
/// <para>
/// Index zero is <c>unique</c> and doubles as the "no race" answer of <c>race_lookup</c>, so an
/// unknown name resolves to index zero rather than failing.
/// </para>
/// </remarks>
public static class Races
{
    private static readonly RaceEntry[] Rows =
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

    /// <summary>Every race row, in table order.</summary>
    public static ReadOnlySpan<RaceEntry> All => Rows;

    /// <summary>Number of rows, the source's <c>race_table</c> length.</summary>
    public static int Count => Rows.Length;

    /// <summary>Index of <c>unique</c>, which is both the first row and the not-found answer.</summary>
    public const int Unique = 0;

    /// <summary>
    /// Resolves a race name the way <c>race_lookup</c> does: a case-insensitive prefix match
    /// with the first character required, in table order.
    /// </summary>
    /// <param name="name">Name typed by a builder or read from an area file.</param>
    /// <returns>The race index, or zero when nothing matched.</returns>
    public static int Lookup(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return Unique;
        }

        for (int index = 0; index < Rows.Length; index++)
        {
            string candidate = Rows[index].Name;

            if (candidate.Length != 0
                && char.ToLowerInvariant(candidate[0]) == char.ToLowerInvariant(name[0])
                && candidate.AsSpan().StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return Unique;
    }

    /// <summary>Returns the row at an index, or the first row when it is out of range.</summary>
    /// <param name="index">Race index.</param>
    /// <returns>The race row.</returns>
    public static RaceEntry At(int index) =>
        index >= 0 && index < Rows.Length ? Rows[index] : Rows[Unique];

    /// <summary>Returns the name at an index, or <c>unique</c> when it is out of range.</summary>
    /// <param name="index">Race index.</param>
    /// <returns>The race name.</returns>
    public static string NameOf(int index) => At(index).Name;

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

    private static ulong Flags(string letters) =>
        letters.Length == 0 ? 0UL : FlagParser.Parse(letters);
}
