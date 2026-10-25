using RotMud.Core.Domain;

namespace RotMud.Server.Net;

/// <summary>
/// Minimal room description used by the login greeting and the Phase 3 command
/// placeholder. Phase 4 replaces it with the real <c>do_look</c>.
/// </summary>
public static class RoomDescriber
{
    private static readonly string[] DirectionNames = ["north", "east", "south", "west", "up", "down"];

    /// <summary>Writes the room name, description, and exit list.</summary>
    /// <param name="session">Connection receiving the text.</param>
    /// <param name="writer">Writer to append through.</param>
    /// <param name="character">Character whose room is described.</param>
    public static void WriteLook(DescriptorData session, PromptWriter writer, Character character)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(character);

        Room? room = character.InRoom;

        if (room is null)
        {
            writer.WriteLine(session, "You are nowhere.");
            return;
        }

        writer.WriteLine(session, room.Name);

        if (room.Prototype.Description.Length > 0)
        {
            writer.WriteLine(session, room.Prototype.Description);
        }

        Span<char> exits = stackalloc char[96];
        int length = BuildExitLine(room, exits);
        writer.WriteLine(session, exits[..length]);
    }

    private static int BuildExitLine(Room room, Span<char> destination)
    {
        ReadOnlySpan<char> prefix = "[Exits: ";
        prefix.CopyTo(destination);
        int written = prefix.Length;
        bool any = false;

        for (int direction = 0; direction < room.Exits.Length && direction < DirectionNames.Length; direction++)
        {
            Exit? exit = room.Exits[direction];

            if (exit is null || exit.ToRoom is null || (exit.Flags & RotMud.Core.Flags.ExitFlags.Closed) != 0)
            {
                continue;
            }

            ReadOnlySpan<char> name = DirectionNames[direction];
            int needed = name.Length + (any ? 1 : 0);

            if (written + needed + 5 >= destination.Length)
            {
                break;
            }

            if (any)
            {
                destination[written++] = ' ';
            }

            name.CopyTo(destination[written..]);
            written += name.Length;
            any = true;
        }

        if (!any)
        {
            ReadOnlySpan<char> none = "none";
            none.CopyTo(destination[written..]);
            written += none.Length;
        }

        destination[written++] = ']';
        return written;
    }
}
