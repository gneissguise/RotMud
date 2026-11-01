using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Commands.Lookup;

/// <summary>
/// The <c>get_char_world</c> and <c>get_obj_world</c> searches from <c>handler.c:2186</c>
/// and <c>handler.c:2410</c>.
/// </summary>
/// <remarks>
/// <para>
/// Both routines look where the character is standing first and then sweep the whole
/// world, so a keyword that matches something in the room always finds it before a
/// namesake elsewhere. The <c>2.keyword</c> form picks the second match, which is why the
/// count is threaded through rather than returning the first hit.
/// </para>
/// <para>
/// Visibility applies: a staff command that reaches across the world still cannot name a
/// character it could not see, which keeps <c>pecho</c> from becoming a way to probe for
/// invisible players.
/// </para>
/// </remarks>
public static class WorldSearch
{
    /// <summary>Finds a character in the room first, then anywhere in the world.</summary>
    /// <param name="context">Command context, supplying the searcher and the world.</param>
    /// <param name="argument">Keyword list, optionally prefixed with <c>count.</c>.</param>
    /// <returns>The matching character, or <see langword="null"/> when absent.</returns>
    public static Character? FindCharacter(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (RoomSearch.FindCharacter(context, ch.InRoom, argument) is Character here)
        {
            return here;
        }

        int number = ArgumentReader.NumberArgument(argument, out ReadOnlySpan<char> name);

        if (name.IsEmpty)
        {
            return null;
        }

        // get_char_room walks the room's own list, which holds the searcher too, so a staff
        // member can name themselves.
        if (KeywordResolver.IsName(name, ch.Name) && Visibility.CanSee(ch, ch, context.World))
        {
            return ch;
        }

        int count = 0;

        foreach (Character candidate in context.World.Characters)
        {
            if (ReferenceEquals(candidate, ch)
                || candidate.InRoom is null
                || !Visibility.CanSee(ch, candidate, context.World)
                || !KeywordResolver.IsName(name, candidate.Name))
            {
                continue;
            }

            if (++count == number)
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds a mortal player anywhere in the world by exact name, the
    /// <c>get_char_mortal</c> port from <c>handler.c:2214</c>.
    /// </summary>
    /// <param name="context">Command context, supplying the world.</param>
    /// <param name="name">Character name, matched with <c>str_cmp</c> semantics.</param>
    /// <returns>The matching character, or <see langword="null"/> when absent.</returns>
    /// <remarks>
    /// Unlike <see cref="FindCharacter"/> this ignores the room, the count prefix, and
    /// visibility: it exists for the duplicate-account sweep, which has to reach a player it
    /// cannot see. Mobiles and immortals are refused, which is what keeps a staff name in
    /// somebody's list from being used to log the staff member out.
    /// </remarks>
    public static Character? FindMortal(in CommandContext context, ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return null;
        }

        foreach (Character candidate in context.World.Characters)
        {
            if (!candidate.IsNpc
                && candidate.Level < Levels.Immortal
                && candidate.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Finds an object in hand or in the room first, then anywhere in the world.</summary>
    /// <param name="context">Command context, supplying the searcher and the world.</param>    /// <param name="argument">Keyword list, optionally prefixed with <c>count.</c>.</param>
    /// <returns>The matching object, or <see langword="null"/> when absent.</returns>
    public static GameObject? FindObject(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (ObjectSearch.FindHere(ch, argument) is GameObject here)
        {
            return here;
        }

        int number = ArgumentReader.NumberArgument(argument, out ReadOnlySpan<char> name);

        if (name.IsEmpty)
        {
            return null;
        }

        int count = 0;

        foreach (GameObject item in context.World.GameObjects)
        {
            if (!Visibility.CanSeeObject(ch, item) || !KeywordResolver.IsName(name, item.Keywords))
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
}
