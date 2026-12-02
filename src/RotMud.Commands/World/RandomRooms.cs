// Ported from RoT 1.4 (rot14-src/src/act_enter.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.World;

/// <summary>
/// The <c>get_random_room</c> port from <c>act_enter.c:51</c>: a room drawn from the whole
/// world, filtered to the ones a character may arrive in.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source draws vnums until it finds one that exists and qualifies, and loops forever if
/// none ever does. The port draws the same way but stops after a fixed number of attempts and
/// reports that nothing was found, which is the one place it deliberately differs: a hang in the
/// pulse loop is worse than a failed teleport.
/// </para>
/// </remarks>
public static class RandomRooms
{
    /// <summary>Highest vnum the draw can reach, the source's <c>number_range(0, 65535)</c>.</summary>
    public const int MaximumVnum = 65535;

    /// <summary>How many draws are made before the search gives up.</summary>
    public const int Attempts = 2000;

    /// <summary>Draws a room a character may be sent to.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="character">Character who has to be able to arrive there.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <returns>A room, or null when nothing qualifies.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static Room? Draw(MudWorld world, Character character, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);

        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            Room? room = world.GetRoom(Roll.Range(random, 0, MaximumVnum));

            if (room is null
                || !Visibility.CanSeeRoom(character, room)
                || Visibility.RoomIsPrivate(character, room)
                || (room.Flags & (RoomFlags.Private | RoomFlags.Solitary | RoomFlags.Locked | RoomFlags.Safe)) != 0)
            {
                continue;
            }

            // A player who is not an aggressive mobile is kept out of lawful rooms, which is the
            // source's way of not teleporting anybody into a city guard's lap.
            if (!character.IsNpc
                && (character.Act & ActFlags.Aggressive) == 0
                && (room.Flags & RoomFlags.Law) != 0)
            {
                continue;
            }

            return room;
        }

        return null;
    }
}
