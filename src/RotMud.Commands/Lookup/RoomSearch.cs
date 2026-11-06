using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Lookup;

/// <summary>
/// Room occupant lookup shared by <c>look &lt;target&gt;</c> and the social
/// fallback.
/// </summary>
/// <remarks>
/// Mirrors the <c>get_char_room</c> loop the C verbs use: the <c>self</c>
/// keyword resolves to the actor, everyone else is matched by keyword prefix and
/// only if the actor can see them. The ghost level is tested before visibility,
/// as <c>handler.c:2169</c> does, because a ghost is invisible to name lookup
/// rather than to the eye.
/// </remarks>
public static class RoomSearch
{
    /// <summary>Finds a visible occupant of the room by keyword.</summary>
    /// <param name="context">Command context, supplying the acting character and world.</param>
    /// <param name="room">Room to search.</param>
    /// <param name="argument">Keyword list, optionally prefixed by <c>count.</c>.</param>
    /// <param name="includeSelf">
    /// Whether a keyword matching the actor resolves to the actor. The C <c>get_char_room</c>
    /// includes the speaker, so verbs that rely on that answer opt in; the default refuses it,
    /// which keeps a misaimed <c>kill</c> from landing on the speaker.
    /// </param>
    /// <returns>The matching character, or <see langword="null"/> when absent.</returns>
    public static Character? FindCharacter(
        in CommandContext context,
        Room? room,
        ReadOnlySpan<char> argument,
        bool includeSelf = false)
    {
        if (room is null || argument.IsEmpty)
        {
            return null;
        }

        int number = ArgumentReader.NumberArgument(argument, out ReadOnlySpan<char> name);

        if (name.IsEmpty)
        {
            return null;
        }

        Character character = context.Character;
        int trust = TrustResolver.Resolve(character);

        if (name.Equals("self", StringComparison.OrdinalIgnoreCase))
        {
            return character;
        }

        int count = 0;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (!includeSelf && ReferenceEquals(other, character))
            {
                continue;
            }

            if (trust < other.GhostLevel)
            {
                continue;
            }

            if (Visibility.CanSee(character, other, context.World)
                && KeywordResolver.IsName(name, other.Name))
            {
                if (++count == number)
                {
                    return other;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Whether a room holds a mobile carrying a given <c>ACT_*</c> bit, which is how the
    /// guild, practice, and training checks find their trainer.
    /// </summary>
    /// <param name="room">Room to scan, or null when the character is nowhere.</param>
    /// <param name="flag">Act bit the mobile must have.</param>
    /// <returns>Whether such a mobile is present.</returns>
    public static bool HasMobileWithAct(Room? room, ActFlags flag) =>
        FindMobileWithAct(room, flag) is not null;

    /// <summary>
    /// The first mobile in a room carrying a given <c>ACT_*</c> bit, which the
    /// commands that name their trainer need rather than merely test for one.
    /// </summary>
    /// <param name="room">Room to scan, or null when the character is nowhere.</param>
    /// <param name="flag">Act bit the mobile must have.</param>
    /// <returns>The mobile, or <see langword="null"/> when none matches.</returns>
    public static Character? FindMobileWithAct(Room? room, ActFlags flag)
    {
        if (room is null)
        {
            return null;
        }

        for (Character? occupant = room.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            if (occupant.IsNpc && (occupant.Act & flag) == flag)
            {
                return occupant;
            }
        }

        return null;
    }
}
