using RotMud.Core.Domain;

namespace RotMud.Server.Net;

/// <summary>
/// Takes a character out of the world and drops what it carried from the object index.
/// </summary>
/// <remarks>
/// <para>
/// Two paths need this: a socket that is closing, and a takeover that displaces the session
/// already holding the body. Both used to do the removal by hand, and only one of them released
/// the objects, so a takeover left every carried instance in <see cref="MudWorld.GameObjects"/>
/// for the next reconnect to duplicate.
/// </para>
/// <para>
/// The snapshot is deliberately not part of this helper. The closing socket still has a line to
/// write while the body is in the room, so the caller decides when to save; this method only owns
/// the removal order.
/// </para>
/// </remarks>
internal static class CharacterDeparture
{
    /// <summary>
    /// Removes the character from its room and from the world, then releases the carried objects.
    /// </summary>
    /// <param name="world">World the character belongs to.</param>
    /// <param name="character">Character leaving.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    internal static void LeaveWorld(MudWorld world, Character character)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(character);

        character.LeaveRoom();
        world.RemoveCharacter(character);
        ReleaseCarried(world, character.Carrying);
    }

    /// <summary>
    /// Drops the objects a departing character carried from the world's object list.
    /// </summary>
    /// <param name="world">World the objects belong to.</param>
    /// <param name="item">Head of a carried list.</param>
    /// <remarks>
    /// The next login rebuilds them from the saved document, so keeping these instances around
    /// would only grow the list on every reconnect.
    /// </remarks>
    private static void ReleaseCarried(MudWorld world, GameObject? item)
    {
        while (item is not null)
        {
            GameObject? next = item.NextContent;
            ReleaseCarried(world, item.Contains);
            item.Detach();
            world.RemoveGameObject(item);
            item = next;
        }
    }
}
