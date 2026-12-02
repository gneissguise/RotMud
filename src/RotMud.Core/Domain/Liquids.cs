// Ported from RoT 1.4 (rot14-src/src/const.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>One row of <c>liq_table</c>: a drinkable liquid and what it does to a character.</summary>
/// <param name="Name">Name a drink message uses, the <c>liq_name</c> column.</param>
/// <param name="Colour">Colour a look or identify message uses, the <c>liq_color</c> column.</param>
/// <param name="Proof">Drunkenness per unit, the <c>COND_DRUNK</c> column.</param>
/// <param name="Full">Fullness per unit, the <c>COND_FULL</c> column.</param>
/// <param name="Thirst">Thirst per unit, the <c>COND_THIRST</c> column.</param>
/// <param name="Food">Hunger per unit, the <c>COND_HUNGER</c> column.</param>
/// <param name="SipSize">Amount one swallow takes, the <c>ssize</c> column.</param>
public readonly record struct LiquidData(
    string Name,
    string Colour,
    int Proof,
    int Full,
    int Thirst,
    int Food,
    int SipSize);

/// <summary>
/// The <c>liq_table</c> from <c>const.c:2872</c>, the table a drink container's
/// <c>value[2]</c> indexes.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The C table's affect array is ordered by <c>COND_*</c> slot with the swallow size pushed onto
/// the end, which is why <c>liq_affect[4]</c> reads as a sip. The record spells the five numbers
/// out instead, so a caller cannot index the wrong one.
/// </para>
/// <para>
/// Two rows read strangely and are kept as written: slime mold juice has a negative thirst value,
/// so it makes a character thirstier, and blood is the only drink a vampire or lich gains from.
/// </para>
/// </remarks>
public static class Liquids
{
    /// <summary><c>LIQ_WATER</c>: the row an out-of-range index falls back to.</summary>
    public const int Water = 0;

    /// <summary><c>LIQ_BLOOD</c>: the only liquid the undead classes gain from.</summary>
    public const int Blood = 13;

    private static readonly LiquidData[] Table =
    [
        new("water", "clear", 0, 1, 10, 0, 16),
        new("beer", "amber", 12, 1, 8, 1, 12),
        new("red wine", "burgundy", 30, 1, 8, 1, 5),
        new("ale", "brown", 15, 1, 8, 1, 12),
        new("dark ale", "dark", 16, 1, 8, 1, 12),
        new("whisky", "golden", 120, 1, 5, 0, 2),
        new("lemonade", "pink", 0, 1, 9, 2, 12),
        new("firebreather", "boiling", 190, 0, 4, 0, 2),
        new("local specialty", "clear", 151, 1, 3, 0, 2),
        new("slime mold juice", "green", 0, 2, -8, 1, 2),
        new("milk", "white", 0, 2, 9, 3, 12),
        new("tea", "tan", 0, 1, 8, 0, 6),
        new("coffee", "black", 0, 1, 8, 0, 6),
        new("blood", "red", 0, 2, -1, 2, 6),
        new("salt water", "clear", 0, 1, -2, 0, 1),
        new("coke", "brown", 0, 2, 9, 2, 12),
        new("root beer", "brown", 0, 2, 9, 2, 12),
        new("elvish wine", "green", 35, 2, 8, 1, 5),
        new("white wine", "golden", 28, 1, 8, 1, 5),
        new("champagne", "golden", 32, 1, 8, 1, 5),
        new("mead", "honey-colored", 34, 2, 8, 2, 12),
        new("rose wine", "pink", 26, 1, 8, 1, 5),
        new("benedictine wine", "burgundy", 40, 1, 8, 1, 5),
        new("vodka", "clear", 130, 1, 5, 0, 2),
        new("cranberry juice", "red", 0, 1, 9, 2, 12),
        new("orange juice", "orange", 0, 2, 9, 3, 12),
        new("absinthe", "green", 200, 1, 4, 0, 2),
        new("brandy", "golden", 80, 1, 5, 0, 4),
        new("aquavit", "clear", 140, 1, 5, 0, 2),
        new("schnapps", "clear", 90, 1, 5, 0, 2),
        new("icewine", "purple", 50, 2, 6, 1, 5),
        new("amontillado", "burgundy", 35, 2, 8, 1, 5),
        new("sherry", "red", 38, 2, 7, 1, 5),
        new("framboise", "red", 50, 1, 7, 1, 5),
        new("rum", "amber", 151, 1, 4, 0, 2),
        new("cordial", "clear", 100, 1, 5, 0, 2),
        new("dr pepper", "brown", 0, 2, 9, 2, 12),
    ];

    /// <summary>How many liquids the table holds.</summary>
    public static int Count => Table.Length;

    /// <summary>The row for a liquid index, or water's when the index is out of range.</summary>
    /// <param name="liquid">Liquid index from a drink container's <c>value[2]</c>.</param>
    /// <returns>The row.</returns>
    public static LiquidData Get(int liquid) =>
        (uint)liquid < (uint)Table.Length ? Table[liquid] : Table[Water];

    /// <summary>The name column for a liquid index.</summary>
    /// <param name="liquid">Liquid index.</param>
    /// <returns>The name, or water's when the index is out of range.</returns>
    public static string NameOf(int liquid) => Get(liquid).Name;

    /// <summary>The colour column for a liquid index.</summary>
    /// <param name="liquid">Liquid index.</param>
    /// <returns>The colour, or water's when the index is out of range.</returns>
    public static string ColourOf(int liquid) => Get(liquid).Colour;

    /// <summary>
    /// Finds a liquid by name, the <c>liq_lookup</c> port from <c>handler.c:140</c>.
    /// </summary>
    /// <param name="name">Word typed by a builder.</param>
    /// <returns>The liquid index, or -1 when nothing matches.</returns>
    /// <remarks>
    /// The first letter must match and the rest is a prefix, in table order, which is why
    /// <c>red</c> finds red wine before it reaches the rows that merely contain the word.
    /// </remarks>
    public static int Lookup(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return -1;
        }

        for (int liquid = 0; liquid < Table.Length; liquid++)
        {
            string entry = Table[liquid].Name;

            if (char.ToLowerInvariant(entry[0]) == char.ToLowerInvariant(name[0])
                && entry.AsSpan().StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return liquid;
            }
        }

        return -1;
    }
}
