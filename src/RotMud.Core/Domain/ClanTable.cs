// Ported from RoT 1.4 (rot14-src/src/clans.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>One row of <c>clan_table</c>.</summary>
/// <param name="Name">Clan name, used by the clan commands.</param>
/// <param name="WhoName">Seven character column the who list shows.</param>
/// <param name="Hall">Room a dead member respawns in.</param>
/// <param name="Entrance">Room the clan hall entrance sits in.</param>
/// <param name="Pit">Container vnum a clan keeps its stash in.</param>
/// <param name="Independent">Whether the clan is a loner or an unused slot.</param>
/// <param name="PlayerKill">Whether members may fight other players.</param>
/// <param name="ExtendedName">Longer name, unused in ROT 1.4.</param>
public readonly record struct ClanData(
    string Name,
    string WhoName,
    int Hall,
    int Entrance,
    int Pit,
    bool Independent,
    bool PlayerKill,
    string ExtendedName);

/// <summary>
/// The <c>clan_table</c> from <c>clans.c:54</c>, and the <c>is_clan</c>, <c>is_pkill</c>,
/// and <c>is_same_clan</c> helpers that read it.
/// </summary>
/// <remarks>
/// <para>
/// Row 0 is the clan every unaffiliated character carries, which is why <c>is_clan</c> is a
/// "not zero" test rather than a lookup. Row 1 is <c>loner</c>, the only independent clan a
/// player can actually be placed in; rows 3 to 13 are placeholders, and row 14 is ROT
/// itself. The point of the table here is the death room and the player kill rules, both of
/// which <c>is_safe</c> consults.
/// </para>
/// <para>
/// The hall and pit vnums are carried for the clan commands and the death transfer, so the
/// row is complete rather than trimmed to what combat needs today.
/// </para>
/// </remarks>
public static class ClanTable
{
    /// <summary><c>MAX_CLAN</c>: rows in the table.</summary>
    public const int Count = 15;

    /// <summary><c>ROOM_VNUM_ALTAR</c>: the hall of every row that has no hall of its own.</summary>
    public const int AltarVnum = 3054;

    /// <summary><c>ROOM_VNUM_ALTARB</c>: where an evil-aligned character respawns.</summary>
    public const int EvilAltarVnum = 3366;

    /// <summary><c>OBJ_VNUM_PIT</c>: the stash container the table points at.</summary>
    public const int PitVnum = 3010;

    private static readonly ClanData[] Rows =
    [
        new("", "       ", AltarVnum, AltarVnum, PitVnum, true, false, "Unused"),
        new("loner", " Loner ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("example", " Unused ", AltarVnum, AltarVnum, PitVnum, false, true, "Unused"),
        new("empty_1", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_2", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_3", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_4", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_5", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_6", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_7", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_8", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_9", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_10", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("empty_11", " Unused ", AltarVnum, AltarVnum, PitVnum, true, true, "Unused"),
        new("rot", "  ROT  ", AltarVnum, AltarVnum, PitVnum, true, false, "Unused"),
    ];

    /// <summary>One row of the table.</summary>
    /// <param name="clan">Clan index from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The row, or row 0 when the index is out of range.</returns>
    public static ClanData At(int clan) => (uint)clan < (uint)Rows.Length ? Rows[clan] : Rows[0];

    /// <summary>The clan's name.</summary>
    /// <param name="clan">Clan index.</param>
    /// <returns>The name, or an empty span when the clan is unknown.</returns>
    public static ReadOnlySpan<char> NameOf(int clan) =>
        (uint)clan < (uint)Rows.Length ? Rows[clan].Name : default;

    /// <summary>
    /// The <c>is_clan</c> port: whether a character belongs to a clan at all.
    /// </summary>
    /// <param name="character">Character to test.</param>
    /// <returns>Whether the clan field is set to a real row.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static bool IsClan(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return character.Clan > 0 && character.Clan < Count;
    }

    /// <summary>The <c>is_pkill</c> port: whether a character's clan allows player killing.</summary>
    /// <param name="character">Character to test.</param>
    /// <returns>Whether the clan allows it, and <see langword="false"/> when clanless.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static bool IsPlayerKill(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        return IsClan(character) && At(character.Clan).PlayerKill;
    }

    /// <summary>The <c>is_same_clan</c> port, which compares the clan fields directly.</summary>
    /// <param name="first">First character.</param>
    /// <param name="second">Second character.</param>
    /// <returns>Whether both carry the same clan index.</returns>
    public static bool IsSameClan(Character? first, Character? second) =>
        first is not null && second is not null && first.Clan == second.Clan;

    /// <summary>
    /// The <c>clan_lookup</c> port from <c>lookup.c:58</c>.
    /// </summary>
    /// <param name="name">Clan name, or a prefix of one.</param>
    /// <returns>The clan index, or zero when nothing matches.</returns>
    /// <remarks>
    /// Zero is both "no match" and the clanless row, which is what the source's own return
    /// value means: the first letter has to match before the prefix test runs, so the empty
    /// name of row 0 can never be reached.
    /// </remarks>
    public static int Lookup(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return 0;
        }

        for (int clan = 0; clan < Count; clan++)
        {
            ReadOnlySpan<char> candidate = Rows[clan].Name;

            if (candidate.IsEmpty
                || char.ToLowerInvariant(name[0]) != char.ToLowerInvariant(candidate[0]))
            {
                continue;
            }

            if (candidate.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return clan;
            }
        }

        return 0;
    }
}
