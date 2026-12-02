// Ported from RoT 1.4 (rot14-src/src/tables.c and rot14-src/src/bit.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;

namespace RotMud.Core.Flags;

/// <summary>
/// One row of a <c>flag_type</c> table: the word a builder types, the bit it stands
/// for, and whether the editor is allowed to set it.
/// </summary>
/// <param name="Name">Word as it appears in the C table, which is what a builder types.</param>
/// <param name="Bit">Bit mask the word maps to.</param>
/// <param name="Settable">
/// Whether <c>flag_lookup2</c> will resolve the word. A non-settable row still prints
/// its name, which is how the source shows a bit the editor refuses to change.
/// </param>
public readonly record struct FlagEntry(string Name, ulong Bit, bool Settable);

/// <summary>
/// The flag vectors the builders' editors read, one member per <c>flag_type</c> table in
/// <c>tables.c</c>.
/// </summary>
/// <remarks>
/// The members are named after what they describe rather than after the C variable,
/// because four C names are misleading: <c>extra_flags</c> and <c>wear_flags</c> are room
/// vectors, while <c>item_extra</c> and <c>item_wear</c> are the object ones.
/// </remarks>
public enum FlagTable
{
    /// <summary><c>act_flags</c>, the shared <c>ACT_*</c> and <c>PLR_*</c> field.</summary>
    Act = 0,

    /// <summary><c>plr_flags</c>, the player half of the shared <c>act</c> field.</summary>
    Player = 1,

    /// <summary><c>affect_flags</c>, the <c>AFF_*</c> bits.</summary>
    Affect = 2,

    /// <summary><c>shield_flags</c>, the <c>SHD_*</c> bits.</summary>
    Shield = 3,

    /// <summary><c>off_flags</c>, the <c>OFF_*</c> combat bits.</summary>
    Offense = 4,

    /// <summary><c>imm_flags</c>, the <c>IMM_*</c> bits.</summary>
    Immunity = 5,

    /// <summary><c>item_extra</c>, the <c>ITEM_*</c> bits on objects.</summary>
    ObjectExtra = 6,

    /// <summary><c>item_wear</c>, the wear slots an object accepts.</summary>
    ObjectWear = 7,

    /// <summary><c>item_weapon</c>, the weapon proc bits.</summary>
    ObjectWeapon = 8,

    /// <summary><c>area_room</c>, the room bits an area file may carry.</summary>
    AreaRoom = 9,

    /// <summary><c>form_flags</c>, the <c>FORM_*</c> bits.</summary>
    Form = 10,

    /// <summary><c>part_flags</c>, the <c>PART_*</c> bits.</summary>
    Part = 11,

    /// <summary><c>comm_flags</c>, the <c>COMM_*</c> bits.</summary>
    Comm = 12,

    /// <summary><c>mprog_flags</c>, the MobProg trigger bits.</summary>
    MobProg = 13,

    /// <summary><c>area_flags</c>, the area header bits.</summary>
    Area = 14,

    /// <summary><c>sex_flags</c>, the sex column. A stat table.</summary>
    Sex = 15,

    /// <summary><c>exit_flags</c>, the door bits.</summary>
    Exit = 16,

    /// <summary><c>door_resets</c>, the door reset states. A stat table.</summary>
    DoorReset = 17,

    /// <summary><c>room_flags</c>, the <c>ROOM_*</c> bits.</summary>
    Room = 18,

    /// <summary><c>sector_flags</c>, the room sector column. A stat table.</summary>
    Sector = 19,

    /// <summary><c>type_flags</c>, the item type column. A stat table.</summary>
    ItemType = 20,

    /// <summary><c>extra_flags</c>, the room extra bits.</summary>
    RoomExtra = 21,

    /// <summary><c>wear_flags</c>, the room wear bits.</summary>
    RoomWear = 22,

    /// <summary><c>apply_flags</c>, the <c>APPLY_*</c> locations. A stat table.</summary>
    Apply = 23,

    /// <summary><c>wear_loc_strings</c>, the wear slot words. A stat table.</summary>
    WearLocation = 24,

    /// <summary><c>wear_loc_flags</c>, the wear slot bits. A stat table.</summary>
    WearLocationFlag = 25,

    /// <summary><c>container_flags</c>, the <c>CONT_*</c> bits.</summary>
    Container = 26,

    /// <summary><c>ac_type</c>, the four armour classes. A stat table.</summary>
    ArmorClass = 27,

    /// <summary><c>size_flags</c>, the size column. A stat table.</summary>
    Size = 28,

    /// <summary><c>weapon_class</c>, the weapon type column. A stat table.</summary>
    WeaponClass = 29,

    /// <summary><c>weapon_type2</c>, the second weapon bit vector.</summary>
    WeaponFlag = 30,

    /// <summary><c>res_flags</c>, the <c>RES_*</c> bits.</summary>
    Resistance = 31,

    /// <summary><c>vuln_flags</c>, the <c>VULN_*</c> bits.</summary>
    Vulnerability = 32,

    /// <summary><c>position_flags</c>, the position column. A stat table.</summary>
    Position = 33,

    /// <summary><c>portal_flags</c>, the <c>GATE_*</c> bits.</summary>
    Portal = 34,

    /// <summary><c>furniture_flags</c>, the furniture bits.</summary>
    Furniture = 35,
}

/// <summary>
/// The name and bit lookups the editors need: the <c>bit.c</c> equivalents
/// <c>is_stat</c>, <c>flag_lookup2</c>, <c>flag_value</c>, and <c>flag_string</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A table is either a <em>stat</em> table, whose entries are mutually exclusive
/// values, or a <em>flag</em> table, whose entries are independent bits. The split is
/// the source's <c>flag_stat_table</c> and it changes both parsing (one word against
/// many) and formatting (the matching entry against every set bit).
/// </para>
/// <para>
/// Several <c>tables.c</c> rows use the two-letter forms <c>aa</c>, <c>bb</c>, and so
/// on. The source's <c>flag_convert</c> gives each letter its own bit and sums a run,
/// so those rows deliberately alias two bits. The port keeps them exactly as the file
/// reader resolves them, because a builder's word and an area file's token must agree.
/// </para>
/// <para>
/// <see cref="Format"/> allocates, because it returns a string. Everything else runs
/// over spans and allocates nothing.
/// </para>
/// </remarks>
public static partial class FlagTables
{
    /// <summary>Word returned when no bit is set, the source's <c>none</c>.</summary>
    public const string None = "none";

    /// <summary>
    /// Whether a table holds stat values rather than independent flags, the
    /// <c>is_stat</c> port.
    /// </summary>
    /// <param name="table">Table to test.</param>
    /// <returns><see langword="true"/> for the twelve tables <c>flag_stat_table</c> marks.</returns>
    public static bool IsStat(FlagTable table) => table switch
    {
        FlagTable.Sex => true,
        FlagTable.DoorReset => true,
        FlagTable.Sector => true,
        FlagTable.ItemType => true,
        FlagTable.Apply => true,
        FlagTable.WearLocation => true,
        FlagTable.WearLocationFlag => true,
        FlagTable.ArmorClass => true,
        FlagTable.Size => true,
        FlagTable.Position => true,
        FlagTable.WeaponClass => true,
        _ => false,
    };

    /// <summary>Every entry of a table, in the source's order.</summary>
    /// <param name="table">Table to read.</param>
    /// <returns>The entries, which callers must not mutate.</returns>
    public static ReadOnlySpan<FlagEntry> EntriesOf(FlagTable table) => Entries(table);

    /// <summary>
    /// Resolves one settable word to its bit, the <c>flag_lookup2</c> port.
    /// </summary>
    /// <param name="table">Table to search.</param>
    /// <param name="word">Word typed by a builder.</param>
    /// <param name="bit">The bit, or zero when the word is not settable.</param>
    /// <returns><see langword="true"/> when the word names a settable entry.</returns>
    public static bool TryLookup(FlagTable table, ReadOnlySpan<char> word, out ulong bit)
    {
        foreach (FlagEntry entry in Entries(table))
        {
            if (entry.Settable && word.Equals(entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                bit = entry.Bit;
                return true;
            }
        }

        bit = 0;
        return false;
    }

    /// <summary>
    /// Resolves a builder's argument to a mask, the <c>flag_value</c> port.
    /// </summary>
    /// <param name="table">Table to read.</param>
    /// <param name="argument">One word for a stat table, any number of words for a flag table.</param>
    /// <param name="bits">The mask, or zero when nothing matched.</param>
    /// <returns><see langword="true"/> when at least one word matched.</returns>
    /// <remarks>
    /// A stat table takes only its first word and answers that value, so
    /// <c>sector forest swamp</c> is just <c>forest</c>. A flag table accumulates every
    /// word it recognises and ignores the rest, which is why a partially wrong line
    /// still sets the flags that were spelled correctly.
    /// </remarks>
    public static bool TryParse(FlagTable table, ReadOnlySpan<char> argument, out ulong bits)
    {
        bits = 0;

        if (IsStat(table))
        {
            ReadOnlySpan<char> first = FirstWord(argument, out _);

            return !first.IsEmpty && TryLookup(table, first, out bits);
        }

        bool found = false;

        while (!argument.IsEmpty)
        {
            ReadOnlySpan<char> word = FirstWord(argument, out argument);

            if (word.IsEmpty)
            {
                break;
            }

            if (TryLookup(table, word, out ulong bit))
            {
                bits |= bit;
                found = true;
            }
        }

        if (!found)
        {
            bits = 0;
        }

        return found;
    }

    /// <summary>
    /// Names the bits that are set, the <c>flag_string</c> port.
    /// </summary>
    /// <param name="table">Table to read.</param>
    /// <param name="bits">Vector to describe.</param>
    /// <returns>Space-separated names, or <c>none</c>.</returns>
    /// <remarks>
    /// A stat table prints the single entry whose value equals the vector and stops. A
    /// flag table prints every entry whose bit is set, including the ones a builder may
    /// not set, because the source's loop does not filter on settable.
    /// </remarks>
    public static string Format(FlagTable table, ulong bits)
    {
        ReadOnlySpan<FlagEntry> entries = Entries(table);
        StringBuilder text = new();

        if (IsStat(table))
        {
            foreach (FlagEntry entry in entries)
            {
                if (entry.Bit == bits)
                {
                    return entry.Name;
                }
            }

            return None;
        }

        foreach (FlagEntry entry in entries)
        {
            if ((bits & entry.Bit) == entry.Bit && entry.Bit != 0)
            {
                if (text.Length > 0)
                {
                    text.Append(' ');
                }

                text.Append(entry.Name);
            }
        }

        return text.Length > 0 ? text.ToString() : None;
    }

    /// <summary>
    /// The bit named by one entry, settable or not, matching by prefix, which is the
    /// <c>flag_lookup</c> the flag editor uses.
    /// </summary>
    /// <param name="table">Table to search.</param>
    /// <param name="word">Word typed by a builder.</param>
    /// <param name="bit">The bit, or zero when no entry starts with the word.</param>
    /// <returns><see langword="true"/> when an entry matched.</returns>
    /// <remarks>
    /// This is deliberately not <see cref="TryLookup"/>. The editors reach every entry,
    /// including the ones a builder may not set, because the source's apply loop has to see
    /// an unsettable bit in order to preserve it.
    /// </remarks>
    public static bool TryMatch(FlagTable table, ReadOnlySpan<char> word, out ulong bit)
    {
        if (word.IsEmpty)
        {
            bit = 0;
            return false;
        }

        foreach (FlagEntry entry in Entries(table))
        {
            if (char.ToLowerInvariant(entry.Name[0]) == char.ToLowerInvariant(word[0])
                && entry.Name.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                bit = entry.Bit;
                return true;
            }
        }

        bit = 0;
        return false;
    }

    /// <summary>
    /// The bit named by one exact entry, settable or not, which the editors use to
    /// compare a stored value against a word.
    /// </summary>
    /// <param name="table">Table to search.</param>
    /// <param name="word">Word to match.</param>
    /// <param name="bit">The bit, or zero when the word is unknown.</param>
    /// <returns><see langword="true"/> when the word exists in the table.</returns>
    public static bool TryGetBit(FlagTable table, ReadOnlySpan<char> word, out ulong bit)
    {
        foreach (FlagEntry entry in Entries(table))
        {
            if (word.Equals(entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                bit = entry.Bit;
                return true;
            }
        }

        bit = 0;
        return false;
    }

    private static ReadOnlySpan<char> FirstWord(ReadOnlySpan<char> text, out ReadOnlySpan<char> rest)
    {
        ReadOnlySpan<char> trimmed = text.TrimStart();

        if (trimmed.IsEmpty)
        {
            rest = default;
            return default;
        }

        int end = 0;

        while (end < trimmed.Length && !char.IsWhiteSpace(trimmed[end]))
        {
            end++;
        }

        rest = trimmed[end..];
        return trimmed[..end];
    }
}
