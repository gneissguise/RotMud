// Ported from RoT 1.4 (rot14-src/src/const.c and rot14-src/src/handler.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>One row of <c>wiznet_table</c>: a preference word, its bit, and who may set it.</summary>
/// <param name="Name">Word a staff member types after <c>wiznet</c>.</param>
/// <param name="Flag">Bit the word toggles.</param>
/// <param name="MinimumTrust">Lowest trust that may toggle it.</param>
public readonly record struct WiznetOption(string Name, WiznetFlags Flag, int MinimumTrust);

/// <summary>
/// The <c>wiznet_table</c> from <c>const.c:118</c> and its lookup from
/// <c>handler.c:236</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The table is short and ordered, and <c>show</c> prints it in this order, so it stays an
/// array rather than a dictionary. The lookup matches the first letter and then a prefix of
/// the rest, which is what <c>wiznet_lookup</c> does; the first match wins, as in the source.
/// </para>
/// </remarks>
public static class WiznetTable
{
    /// <summary>The table, in the source's order.</summary>
    /// <remarks>
    /// The trust floors are the C level aliases: <c>IM</c> is <see cref="Levels.Immortal"/>,
    /// <c>L7</c> is <see cref="Levels.MaxLevel"/> minus seven, and so on down to <c>L1</c>.
    /// </remarks>
    public static ReadOnlySpan<WiznetOption> Options => Table;

    private static readonly WiznetOption[] Table =
    [
        new("on", WiznetFlags.On, 0),
        new("prefix", WiznetFlags.Prefix, 0),
        new("ticks", WiznetFlags.Ticks, Levels.Immortal),
        new("logins", WiznetFlags.Logins, Levels.Immortal),
        new("sites", WiznetFlags.Sites, Levels.Immortal),
        new("links", WiznetFlags.Links, Levels.MaxLevel - 7),
        new("newbies", WiznetFlags.Newbie, 0),
        new("spam", WiznetFlags.Spam, Levels.MaxLevel - 5),
        new("deaths", WiznetFlags.Deaths, Levels.Immortal),
        new("resets", WiznetFlags.Resets, Levels.MaxLevel - 4),
        new("mobdeaths", WiznetFlags.MobDeaths, Levels.MaxLevel - 4),
        new("flags", WiznetFlags.Flags, Levels.MaxLevel - 5),
        new("penalties", WiznetFlags.Penalties, Levels.MaxLevel - 5),
        new("saccing", WiznetFlags.Saccing, Levels.MaxLevel - 5),
        new("levels", WiznetFlags.Levels, 0),
        new("load", WiznetFlags.Load, Levels.MaxLevel - 2),
        new("restore", WiznetFlags.Restore, Levels.MaxLevel - 2),
        new("snoops", WiznetFlags.Snoops, Levels.MaxLevel - 2),
        new("switches", WiznetFlags.Switches, Levels.MaxLevel - 2),
        new("secure", WiznetFlags.Secure, Levels.MaxLevel - 1),
    ];

    /// <summary>Number of options in the table.</summary>
    public static int Count => Options.Length;

    /// <summary>
    /// Finds an option by the first letter plus a prefix of the rest, the
    /// <c>wiznet_lookup</c> match.
    /// </summary>
    /// <param name="word">Word typed after <c>wiznet</c>.</param>
    /// <returns>Index into <see cref="Options"/>, or -1 when nothing matches.</returns>
    public static int Lookup(ReadOnlySpan<char> word)
    {
        if (word.IsEmpty)
        {
            return -1;
        }

        char first = char.ToLowerInvariant(word[0]);
        ReadOnlySpan<WiznetOption> options = Options;

        for (int index = 0; index < options.Length; index++)
        {
            ReadOnlySpan<char> name = options[index].Name;

            if (char.ToLowerInvariant(name[0]) == first
                && name.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }
}
