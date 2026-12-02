// Ported from RoT 1.4 (rot14-src/src/wizlist.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>One row of the immortal roster, matching <c>WIZ_DATA</c>.</summary>
/// <param name="Name">Character name, already capitalised.</param>
/// <param name="Level">Level the roster records for them.</param>
public readonly record struct WizEntry(string Name, int Level);

/// <summary>
/// The immortal roster behind <c>wizlist</c>, the <c>wiz_list</c> global of <c>wizlist.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source keeps a singly linked list and prepends, so the roster is newest first and the
/// banner below prints it in that order. A name appears at most once: <c>update_wizlist</c>
/// removes every entry for the character before it decides whether to add a new one.
/// </para>
/// <para>
/// The roster only ever holds levels above <see cref="Levels.Hero"/>, and the banner only has
/// a title for the nine levels from <see cref="Levels.Hero"/> + 1 to
/// <see cref="Levels.Implementor"/>. Anything outside that window is dropped on the way in, as
/// <c>update_wizlist</c> and <c>change_wizlist</c> both do.
/// </para>
/// </remarks>
public sealed class WizList
{
    /// <summary>The lowest level the roster and the banner can show, <c>HERO + 1</c>.</summary>
    public const int LowestLevel = Levels.Hero + 1;

    // wiz_titles from wizlist.c, already padded to twelve characters because the source's
    // strings are. The index is IMPLEMENTOR - level.
    private static readonly string[] Titles =
    [
        "Implementors",
        "Creators    ",
        "Supremacies ",
        "Deities     ",
        "Gods        ",
        "Immortals   ",
        "DemiGods    ",
        "Knights     ",
        "Squires     ",
    ];

    private readonly List<WizEntry> _entries = [];

    /// <summary>Roster entries, newest first, matching a walk of <c>wiz_list</c>.</summary>
    public IReadOnlyList<WizEntry> Entries => _entries;

    /// <summary>Number of entries, which is what <c>wizlist</c> tests for an empty roster.</summary>
    public int Count => _entries.Count;

    /// <summary>The banner title for a level, from <c>wiz_titles</c>.</summary>
    /// <param name="level">Level to name.</param>
    /// <returns>The padded title, or an empty string outside the banner's range.</returns>
    public static string TitleOf(int level)
    {
        int index = Levels.Implementor - level;

        return (uint)index < (uint)Titles.Length ? Titles[index] : "";
    }

    /// <summary>How many roster entries carry one level, the <c>amt</c> the banner counts.</summary>
    /// <param name="level">Level to count.</param>
    /// <returns>Number of entries at that level.</returns>
    public int CountAt(int level)
    {
        int count = 0;

        foreach (WizEntry entry in _entries)
        {
            if (entry.Level == level)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Replaces the roster, which is how <c>load_wizlist</c> fills it at boot.</summary>
    /// <param name="entries">Entries to keep, in file order.</param>
    public void Load(IEnumerable<WizEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        _entries.Clear();
        _entries.AddRange(entries);
    }

    /// <summary>Prepends one entry, the <c>change_wizlist</c> add half.</summary>
    /// <param name="name">Character name, already capitalised by the caller.</param>
    /// <param name="level">Level to record.</param>
    /// <returns>Whether the entry was inside the banner's range and was added.</returns>
    public bool Add(ReadOnlySpan<char> name, int level)
    {
        if (level < LowestLevel || level > Levels.Implementor || name.IsEmpty)
        {
            return false;
        }

        _entries.Insert(0, new WizEntry(name.ToString(), level));
        return true;
    }

    /// <summary>Removes every entry for a name, the <c>change_wizlist</c> delete half.</summary>
    /// <param name="name">Character name to remove.</param>
    /// <returns>Whether anything was removed.</returns>
    /// <remarks>
    /// The comparison is case-insensitive and exact, which is what <c>str_cmp</c> does in both
    /// callers of the C routine.
    /// </remarks>
    public bool Remove(ReadOnlySpan<char> name)
    {
        bool removed = false;

        for (int index = _entries.Count - 1; index >= 0; index--)
        {
            if (string.Equals(_entries[index].Name, name.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                _entries.RemoveAt(index);
                removed = true;
            }
        }

        return removed;
    }

    /// <summary>The <c>update_wizlist</c> port: drop a character, then re-add them above hero.</summary>
    /// <param name="character">Character whose level changed.</param>
    /// <param name="level">Their new level.</param>
    /// <remarks>
    /// A mobile is ignored, and a level at or below <see cref="Levels.Hero"/> only removes.
    /// That is why a demotion to level one takes an immortal off the roster and a demotion to
    /// 104 re-adds them at 104.
    /// </remarks>
    public void Update(Character character, int level)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.IsNpc)
        {
            return;
        }

        Remove(character.Name);

        if (level <= Levels.Hero)
        {
            return;
        }

        Add(character.Name, level);
    }
}
