namespace RotMud.Core.Domain;

/// <summary>
/// The five attribute indices, from <c>STAT_STR</c> to <c>STAT_CON</c> in
/// <c>rot14-src/src/merc.h:450</c>.
/// </summary>
/// <remarks>
/// Stored as constants rather than an enum because the value addresses
/// <c>perm_stat[]</c>, <c>mod_stat[]</c>, and the race and class tables, and the C
/// engine passes the raw index around.
/// </remarks>
public static class Stats
{
    /// <summary><c>MAX_STATS</c>.</summary>
    public const int Count = 5;

    /// <summary><c>STAT_STR</c>.</summary>
    public const int Strength = 0;

    /// <summary><c>STAT_INT</c>.</summary>
    public const int Intelligence = 1;

    /// <summary><c>STAT_WIS</c>.</summary>
    public const int Wisdom = 2;

    /// <summary><c>STAT_DEX</c>.</summary>
    public const int Dexterity = 3;

    /// <summary><c>STAT_CON</c>.</summary>
    public const int Constitution = 4;

    /// <summary>Lowest value <c>get_curr_stat</c> will return.</summary>
    public const int Minimum = 3;

    /// <summary>Highest value <c>get_curr_stat</c> will return.</summary>
    public const int Maximum = 25;

    /// <summary>Value <c>new_char</c> gives every attribute before race selection.</summary>
    public const int Default = 13;

    // Long names from do_train's pOutput, and the three-letter form the train menu shows.
    private static readonly string[] Names =
    [
        "strength", "intelligence", "wisdom", "dexterity", "constitution",
    ];

    private static readonly string[] ShortNames =
    [
        "str", "int", "wis", "dex", "con",
    ];

    /// <summary>Long attribute name, as <c>do_train</c> and <c>do_score</c> print it.</summary>
    /// <param name="stat">Attribute index.</param>
    /// <returns>The name, or an empty span when the index is out of range.</returns>
    public static ReadOnlySpan<char> NameOf(int stat) =>
        (uint)stat < Count ? Names[stat] : default;

    /// <summary>Three-letter attribute name used by the train menu.</summary>
    /// <param name="stat">Attribute index.</param>
    /// <returns>The short name, or an empty span when the index is out of range.</returns>
    public static ReadOnlySpan<char> ShortNameOf(int stat) =>
        (uint)stat < Count ? ShortNames[stat] : default;

    /// <summary>
    /// Finds an attribute by its three-letter name, the exact match <c>do_train</c>
    /// performs with <c>str_cmp</c>.
    /// </summary>
    /// <param name="word">Word the player typed.</param>
    /// <returns>The attribute index, or -1 when nothing matches.</returns>
    public static int Lookup(ReadOnlySpan<char> word)
    {
        for (int stat = 0; stat < ShortNames.Length; stat++)
        {
            if (word.Equals(ShortNames[stat], StringComparison.OrdinalIgnoreCase))
            {
                return stat;
            }
        }

        return -1;
    }
}
