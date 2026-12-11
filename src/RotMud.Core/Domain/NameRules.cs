// Ported from RoT 1.4 (rot14-src/src/comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// Why <see cref="NameRules.Check"/> refused a name, in the order
/// <c>check_parse_name</c> tests the rules.
/// </summary>
/// <remarks>
/// The source answers every refusal with the same five lines, so nothing here reaches a player. The
/// reason exists so a test can pin one rule at a time and so a diagnostic can name the rule that
/// fired.
/// </remarks>
public enum NameVerdict
{
    /// <summary>The name passed every rule.</summary>
    Accepted,

    /// <summary>A prefix of one of the reserved words, or an <c>Alander</c> variant.</summary>
    Reserved,

    /// <summary>A clan's name is a prefix of it.</summary>
    ClanName,

    /// <summary>It carries one of the screened substrings.</summary>
    ProfaneWord,

    /// <summary>Shorter than two characters.</summary>
    TooShort,

    /// <summary>Longer than twelve characters.</summary>
    TooLong,

    /// <summary>It holds a character that is not an ASCII letter.</summary>
    NotAlphabetic,

    /// <summary>Every letter is an <c>i</c> or an <c>l</c>.</summary>
    Unpronounceable,

    /// <summary>Two adjacent capitals, or fewer than three letters that are mostly capitals.</summary>
    Capitalisation,

    /// <summary>A loaded mobile already answers to it.</summary>
    MobileName,
}

/// <summary>
/// Whether a candidate name is a prefix of any keyword a loaded mobile answers to, which is what
/// <c>is_name</c> does over <c>mob_index_hash</c> (<c>comm.c:2740</c>).
/// </summary>
/// <param name="name">Candidate name, already upper-cased in its first position.</param>
/// <returns>Whether a mobile already owns the name.</returns>
public delegate bool MobileKeywordMatch(ReadOnlySpan<char> name);

/// <summary>
/// The <c>check_parse_name</c> port (<c>comm.c:2672</c>): the rules <c>nanny</c> applies to the name
/// a player types at the login prompt.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The rules are the source's, in the source's order, because more than one can fire on the same
/// name and the first one wins: a reserved word is refused before it can be measured, a profanity
/// before it can be lengthed, and a name that is a prefix of a clan name before it is measured for
/// capitals.
/// </para>
/// <para>
/// Two matching directions are easy to get backwards and both are the source's. The reserved list is
/// matched the way <c>is_name</c> matches, so a name that is a <em>prefix</em> of a reserved word is
/// refused as readily as the word itself, which is what keeps <c>Al</c> away from <c>all</c>. The
/// clan list is matched the other way, <c>!str_prefix(clan_table[e].name, name)</c>, so a name is
/// refused when a clan's whole name is a prefix of it: <c>lonerx</c> is refused while <c>lone</c> is
/// not.
/// </para>
/// <para>
/// The clan names come from <see cref="ClanTable"/> in this assembly rather than from a parameter.
/// The table is a compile-time constant the source also reaches as a global, and passing it would
/// make every caller build a span of fifteen strings it already has.
/// </para>
/// </remarks>
public static class NameRules
{
    /// <summary>Shortest accepted name, from the <c>strlen(name) &lt; 2</c> test.</summary>
    public const int MinimumLength = 2;

    /// <summary>Longest accepted name, from the unix <c>strlen(name) &gt; 12</c> test.</summary>
    public const int MaximumLength = 12;

    private const string Alander = "Alander";
    private const string AlanPrefix = "Alan";

    /// <summary>
    /// Words no player may be called, matched as prefixes by <c>is_name</c>.
    /// </summary>
    private static readonly string[] ReservedWords =
    [
        "all",
        "auto",
        "immortal",
        "immortals",
        "self",
        "someone",
        "something",
        "the",
        "you",
        "demise",
        "balance",
        "circle",
        "loner",
        "honor",
    ];

    /// <summary>
    /// Substrings refused anywhere in a name. The single space can never reach the test, because the
    /// alphabetic rule runs first for every name that gets this far, and it is kept because the
    /// source keeps it.
    /// </summary>
    private static readonly string[] ProfaneWords =
    [
        "immortal",
        " ",
        "fuck",
        "shit",
        "asshole",
        "pussy",
    ];

    /// <summary>Applies the rules in the source's order and reports the first one that fired.</summary>
    /// <param name="name">Candidate name, with its first letter already upper-cased.</param>
    /// <param name="matchesMobileKeyword">
    /// The mobile sweep, or <see langword="null"/> when no world is loaded.
    /// </param>
    /// <returns><see cref="NameVerdict.Accepted"/>, or the rule that refused the name.</returns>
    public static NameVerdict Check(
        ReadOnlySpan<char> name,
        MobileKeywordMatch? matchesMobileKeyword = null)
    {
        foreach (string word in ReservedWords)
        {
            if (word.AsSpan().StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return NameVerdict.Reserved;
            }
        }

        // Alander's own name is allowed and every other Alan is not, which is the source's
        // str_cmp(capitalize(name), "Alander") guard around the two tests.
        if (!name.Equals(Alander, StringComparison.OrdinalIgnoreCase)
            && (name.StartsWith(AlanPrefix, StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(Alander, StringComparison.OrdinalIgnoreCase)))
        {
            return NameVerdict.Reserved;
        }

        for (int clan = 1; clan < ClanTable.Count; clan++)
        {
            if (name.StartsWith(ClanTable.NameOf(clan), StringComparison.OrdinalIgnoreCase))
            {
                return NameVerdict.ClanName;
            }
        }

        foreach (string word in ProfaneWords)
        {
            if (name.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return NameVerdict.ProfaneWord;
            }
        }

        if (name.Length < MinimumLength)
        {
            return NameVerdict.TooShort;
        }

        if (name.Length > MaximumLength)
        {
            return NameVerdict.TooLong;
        }

        bool allIll = true;
        bool adjacentCapital = false;
        bool cleanCapitals = false;
        int capitals = 0;

        foreach (char letter in name)
        {
            if (!char.IsAsciiLetter(letter))
            {
                return NameVerdict.NotAlphabetic;
            }

            if (char.IsAsciiLetterUpper(letter))
            {
                if (adjacentCapital)
                {
                    cleanCapitals = true;
                }

                capitals++;
                adjacentCapital = true;
            }
            else
            {
                adjacentCapital = false;
            }

            char lower = char.ToLowerInvariant(letter);

            if (lower is not 'i' and not 'l')
            {
                allIll = false;
            }
        }

        if (allIll)
        {
            return NameVerdict.Unpronounceable;
        }

        if (cleanCapitals || (capitals > name.Length / 2 && name.Length < 3))
        {
            return NameVerdict.Capitalisation;
        }

        if (matchesMobileKeyword is not null && matchesMobileKeyword(name))
        {
            return NameVerdict.MobileName;
        }

        return NameVerdict.Accepted;
    }

    /// <summary>
    /// Whether a candidate is a prefix of one word in a space-delimited keyword list, which is
    /// <c>is_name</c>'s test for a name that holds no spaces of its own.
    /// </summary>
    /// <param name="name">Candidate name.</param>
    /// <param name="keywordList">Space-delimited keywords, as a prototype stores them.</param>
    /// <returns>Whether one keyword starts with the candidate.</returns>
    public static bool MatchesKeywordList(ReadOnlySpan<char> name, ReadOnlySpan<char> keywordList)
    {
        ReadOnlySpan<char> remaining = keywordList;

        while (true)
        {
            ReadOnlySpan<char> keyword = NextWord(remaining, out remaining);

            if (keyword.IsEmpty)
            {
                return false;
            }

            if (keyword.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
    }

    private static ReadOnlySpan<char> NextWord(ReadOnlySpan<char> text, out ReadOnlySpan<char> rest)
    {
        int start = 0;

        while (start < text.Length && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        int end = start;

        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        rest = text[end..];

        return text[start..end];
    }
}
