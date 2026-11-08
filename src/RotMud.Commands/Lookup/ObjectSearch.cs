using RotMud.Core.Domain;

namespace RotMud.Commands.Lookup;

/// <summary>
/// Object lookup shared by <c>get</c>, <c>drop</c>, <c>wear</c>, and <c>remove</c>: the
/// <c>get_obj_list</c>, <c>get_obj_carry</c>, <c>get_obj_wear</c>, and <c>get_obj_here</c>
/// family from <c>handler.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The <c>self</c> keyword is not handled here: it is a character word, and ROT's object
/// lookups never accept it. Every lookup filters through <see cref="Visibility.CanSeeObject"/>,
/// which is the <c>can_see_obj</c> gate the C loops apply.
/// </para>
/// </remarks>
public static class ObjectSearch
{
    /// <summary>Finds a visible object in a linked list by keyword.</summary>
    /// <param name="viewer">Character doing the looking.</param>
    /// <param name="list">Head of the list: a room's contents, a character's carrying, or a container's contents.</param>
    /// <param name="argument">Keyword list typed by the player, optionally prefixed by <c>count.</c>.</param>
    /// <returns>The matching object, or null when nothing matches.</returns>
    /// <remarks>
    /// An <c>ITEM_EXIT</c> is matched before the visibility gate, which is the branch
    /// <c>get_obj_list</c> (<c>handler.c:2264</c>) keeps for it. That gate can never pass an exit
    /// object, so without the branch a gate could not be walked or entered by name. The
    /// <c>number_argument</c> prefix is parsed here, so <c>2.sword</c> asks for the second match.
    /// </remarks>
    public static GameObject? FindInList(Character viewer, GameObject? list, ReadOnlySpan<char> argument)
    {
        int number = ArgumentReader.NumberArgument(argument, out ReadOnlySpan<char> name);

        if (name.IsEmpty)
        {
            return null;
        }

        int count = 0;

        for (GameObject? item = list; item is not null; item = item.NextContent)
        {
            if (item.ItemType == ItemTypes.Exit && KeywordResolver.IsName(name, item.Keywords))
            {
                if (++count == number)
                {
                    return item;
                }
            }

            if (Visibility.CanSeeObject(viewer, item) && KeywordResolver.IsName(name, item.Keywords))
            {
                if (++count == number)
                {
                    return item;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Finds a visible object in the character's inventory, worn or not, the
    /// <c>get_obj_list</c> scan over <c>ch-&gt;carrying</c>.
    /// </summary>
    /// <param name="character">Character to search.</param>
    /// <param name="argument">Keyword list, optionally prefixed by <c>count.</c>.</param>
    /// <returns>The matching object, or null.</returns>
    /// <remarks>
    /// Most object verbs call <c>get_obj_carry</c>, which skips equipped objects, so they want
    /// <see cref="FindCarriedUnworn"/>. This form is for the few that read the whole inventory,
    /// such as <c>do_envenom</c> (<c>act_obj.c:1451</c>).
    /// </remarks>
    public static GameObject? FindCarried(Character character, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(character);

        return FindInList(character, character.Carrying, argument);
    }

    /// <summary>
    /// Finds a carried object that is not currently worn, the <c>get_obj_carry</c> scan
    /// (<c>handler.c:2332</c>).
    /// </summary>
    /// <param name="character">Character to search.</param>
    /// <param name="argument">Keyword list, optionally prefixed by <c>count.</c>.</param>
    /// <returns>The matching unworn object, or null.</returns>
    /// <remarks>
    /// The worn filter is what lets <c>second</c> pick the spare blade when both weapons share
    /// the same keywords. <c>get_obj_carry</c> skips every equipped item, and it also parses the
    /// <c>number_argument</c> form, so <c>2.sword</c> asks for the second unworn match.
    /// </remarks>
    public static GameObject? FindCarriedUnworn(Character character, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(character);

        int number = ArgumentReader.NumberArgument(argument, out ReadOnlySpan<char> name);

        if (name.IsEmpty)
        {
            return null;
        }

        int count = 0;

        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            if (item.WearLoc != WearSlots.None
                || !KeywordResolver.IsName(name, item.Keywords)
                || !Visibility.CanSeeObject(character, item))
            {
                continue;
            }

            if (++count == number)
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>Finds a visible object the character wears, the <c>get_obj_wear</c> scan.</summary>
    /// <param name="character">Character to search.</param>
    /// <param name="argument">Keyword list, optionally prefixed by <c>count.</c>.</param>
    /// <returns>The matching worn object, or null.</returns>
    public static GameObject? FindWorn(Character character, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(character);

        int number = ArgumentReader.NumberArgument(argument, out ReadOnlySpan<char> name);

        if (name.IsEmpty)
        {
            return null;
        }

        int count = 0;

        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            if (item.WearLoc != WearSlots.None
                && KeywordResolver.IsName(name, item.Keywords)
                && Visibility.CanSeeObject(character, item))
            {
                if (++count == number)
                {
                    return item;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Finds an object in the room, then anywhere in the character's inventory, the
    /// <c>get_obj_here</c> order (<c>handler.c:2388</c>) with one deliberate change.
    /// </summary>
    /// <param name="character">Character to search around.</param>
    /// <param name="argument">Keyword list, optionally prefixed by <c>count.</c>.</param>
    /// <returns>The matching object, or null.</returns>
    /// <remarks>
    /// <para>
    /// <c>get_obj_here</c> counts the unworn inventory (<c>get_obj_carry</c>, filter at
    /// <c>handler.c:2343</c>) and then the worn inventory (<c>get_obj_wear</c>, filter at
    /// <c>handler.c:2371</c>) as two separate sequences, so <c>2.pack</c> with one pack worn
    /// matches neither half even though the player can see both. <c>do_look</c> counts
    /// <c>ch-&gt;carrying</c> as one list whichever way <c>wear_loc</c> points
    /// (<c>act_info.c:1369</c>), and a numbered reference is read against that list, so this
    /// scan counts the inventory as one list too. Milestone 11.15 in <c>ROADMAP.md</c>.
    /// </para>
    /// <para>
    /// The effect is that a worn backpack answers <c>look in</c>, <c>put</c>, <c>get</c>,
    /// <c>drink</c>, <c>fill</c>, <c>open</c>, and <c>examine</c>, which is what a player
    /// expects of a container they can see. The verbs that must skip equipped objects, such as
    /// <c>drop</c>, <c>wear</c>, <c>sell</c>, and <c>restring</c>, call
    /// <see cref="FindCarriedUnworn"/> directly and are unaffected.
    /// </para>
    /// </remarks>
    public static GameObject? FindHere(Character character, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(character);

        return FindInList(character, character.InRoom?.Contents, argument)
            ?? FindCarried(character, argument);
    }

    /// <summary>
    /// Whether a typed word selects everything: <c>all</c>, or <c>all.&lt;keyword&gt;</c>
    /// with the keyword returned separately.
    /// </summary>
    /// <param name="word">Word the player typed.</param>
    /// <param name="keyword">Keyword after the dot, or empty for plain <c>all</c>.</param>
    /// <returns>Whether the word is an <c>all</c> form, matching <c>!str_cmp(arg,"all") || !str_prefix("all.",arg)</c>.</returns>
    public static bool IsAll(ReadOnlySpan<char> word, out ReadOnlySpan<char> keyword)
    {
        keyword = default;

        if (word.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!word.StartsWith("all.", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        keyword = word[4..];
        return true;
    }

    /// <summary>Whether an object matches an <c>all</c> keyword: a plain <c>all</c> matches everything.</summary>
    /// <param name="item">Object to test.</param>
    /// <param name="keyword">Keyword from <see cref="IsAll"/>.</param>
    /// <returns>Whether the object is selected.</returns>
    public static bool MatchesAll(GameObject item, ReadOnlySpan<char> keyword)
    {
        ArgumentNullException.ThrowIfNull(item);

        return keyword.IsEmpty || KeywordResolver.IsName(keyword, item.Keywords);
    }

    /// <summary>
    /// Whether a container is shut, the <c>CONT_CLOSED</c> test in the object verbs.
    /// </summary>
    /// <param name="container">Object to test.</param>
    /// <returns>Whether the lid is closed.</returns>
    public static bool IsClosed(GameObject container)
    {
        ArgumentNullException.ThrowIfNull(container);

        return container.Value.Length > 1 && (container.Value[1] & ContainerFlags.Closed) != 0;
    }

    /// <summary>
    /// Whether the object may be dropped, the <c>can_drop_obj</c> test: only <c>ITEM_NODROP</c>
    /// stops it, and immortals ignore that.
    /// </summary>
    /// <param name="character">Character letting go.</param>
    /// <param name="item">Object being dropped.</param>
    /// <returns>Whether the object can be released.</returns>
    public static bool CanDrop(Character character, GameObject item)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(item);

        if ((item.ExtraFlags & Core.Flags.ExtraFlags.NoDrop) == 0)
        {
            return true;
        }

        return character.IsImmortal;
    }
}
