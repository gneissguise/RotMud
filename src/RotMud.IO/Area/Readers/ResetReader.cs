using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The reset section reader.</summary>
internal sealed class ResetReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        ParseResets(ref lexer, context);
    }

    private void ParseResets(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireHeader(ref lexer);

        int lastRoom = 0;
        int lastObj = 0;

        while (true)
        {
            char command = lexer.ReadLetter();
            if (command == 'S')
            {
                break;
            }

            if (command == '*')
            {
                lexer.ReadToEol();
                continue;
            }

            _ = lexer.ReadNumber(); // if_flag, ignored.
            int arg1 = lexer.ReadNumber();
            int arg2 = lexer.ReadNumber();
            int arg3 = command is 'G' or 'R' ? 0 : lexer.ReadNumber();
            int arg4 = command is 'P' or 'M' ? lexer.ReadNumber() : 0;
            lexer.ReadToEol();

            var reset = new ResetData(command, arg1, arg2, arg3, arg4);
            int roomVnum;

            switch (command)
            {
                case 'M':
                    roomVnum = arg3;
                    lastRoom = arg3;
                    break;

                case 'O':
                    roomVnum = arg3;
                    lastObj = arg3;
                    break;

                case 'P':
                    roomVnum = lastObj;
                    break;

                case 'G':
                case 'E':
                    roomVnum = lastRoom;
                    lastObj = lastRoom;
                    break;

                case 'D':
                    if (arg2 < 0 || arg2 >= Context.ResetDoorCount)
                    {
                        throw context.Error(ref lexer, $"'D' reset has bad door number {arg2}.");
                    }

                    context._pendingDoorResets.Add((arg1, arg2, arg3));
                    continue; // Door resets adjust the door and are not stored in the room list.

                case 'R':
                    if (arg2 < 0 || arg2 > 6)
                    {
                        throw context.Error(ref lexer, $"'R' reset has bad exit number {arg2}.");
                    }

                    roomVnum = arg1;
                    break;

                default:
                    throw context.Error(ref lexer, $"Unknown reset command '{command}'.");
            }

            context._pendingResets.Add((roomVnum, reset));
        }
    }


    internal static void AttachResets(Context context)
    {
        foreach ((int roomVnum, ResetData reset) in context._pendingResets)
        {
            if (context._roomsByVnum.TryGetValue(roomVnum, out RoomData? room))
            {
                room.Resets.Add(reset);
            }
            else
            {
                context._orphanResets.Add(new OrphanReset(roomVnum, reset));
            }
        }
    }


    internal static void ApplyDoorResets(Context context)
    {
        foreach ((int roomVnum, int doorNumber, int lockState) in context._pendingDoorResets)
        {
            if (!context._roomsByVnum.TryGetValue(roomVnum, out RoomData? room))
            {
                context._orphanDoorResets.Add(new OrphanDoorReset(roomVnum, doorNumber, lockState));
                continue;
            }

            DoorData? door = room.Exits[doorNumber];
            if (door is null || !door.ExitInfo.HasFlag(ExitFlags.IsDoor))
            {
                throw new AreaFormatException(
                    $"Reset targets door {doorNumber} in room {roomVnum}, which is not a door.",
                    context._sourceName,
                    1,
                    1);
            }

            ExitFlags added = lockState switch
            {
                1 => ExitFlags.Closed,
                2 => ExitFlags.Closed | ExitFlags.Locked,
                _ => ExitFlags.None,
            };

            room.Exits[doorNumber] = door with { ExitInfo = door.ExitInfo | added };
        }
    }
}
