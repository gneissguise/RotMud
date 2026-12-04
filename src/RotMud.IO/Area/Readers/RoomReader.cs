using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The room section reader.</summary>
internal sealed class RoomReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        ParseRooms(ref lexer, context);
    }

    private void ParseRooms(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireHeader(ref lexer);

        while (true)
        {
            context.ExpectHash(ref lexer);
            int vnum = lexer.ReadNumber();
            if (vnum == 0)
            {
                break;
            }

            if (context._roomsByVnum.ContainsKey(vnum))
            {
                throw context.Error(ref lexer, $"Duplicate room vnum {vnum}.");
            }

            string name = Context.ReadString(ref lexer);
            string description = Context.ReadString(ref lexer);
            _ = lexer.ReadNumber(); // Area number, discarded.
            ulong flags = lexer.ReadFlag();

            if (vnum is >= 2900 and < 3400)
            {
                flags |= (ulong)RoomFlags.Law;
            }

            if (vnum is >= 20000 and < 21000)
            {
                flags |= (ulong)RoomFlags.Nowhere;
            }

            int sectorType = lexer.ReadNumber();
            int healRate = 100;
            int manaRate = 100;
            int clan = 0;
            bool clanSeen = false;
            string? owner = null;
            DoorData?[] exits = new DoorData?[Context.DoorCount];
            List<ExtraDescription> extras = [];

            while (true)
            {
                char letter = lexer.ReadLetter();

                if (letter == 'S')
                {
                    break;
                }

                if (letter == 'H')
                {
                    healRate = lexer.ReadNumber();
                }
                else if (letter == 'M')
                {
                    manaRate = lexer.ReadNumber();
                }
                else if (letter == 'C')
                {
                    if (clanSeen)
                    {
                        throw context.Error(ref lexer, $"Duplicate clan block on room {vnum}.");
                    }

                    clanSeen = true;
                    clan = AreaLookups.LookupClan(Context.ReadString(ref lexer));
                }
                else if (letter == 'D')
                {
                    int door = lexer.ReadNumber();
                    if (door < 0 || door >= Context.DoorCount)
                    {
                        throw context.Error(ref lexer, $"Room {vnum} has bad door number {door}.");
                    }

                    string doorDescription = Context.ReadString(ref lexer);
                    string doorKeywords = Context.ReadString(ref lexer);
                    int locks = lexer.ReadNumber();
                    int key = lexer.ReadNumber();
                    int toVnum = lexer.ReadNumber();

                    exits[door] = new DoorData
                    {
                        Direction = door,
                        Keywords = doorKeywords,
                        Description = doorDescription,
                        ExitInfo = Context.LockFlags(locks),
                        Key = key,
                        ToVnum = toVnum,
                    };
                }
                else if (letter == 'E')
                {
                    extras.Add(new ExtraDescription
                    {
                        Keywords = Context.ReadString(ref lexer),
                        Description = Context.ReadString(ref lexer),
                    });
                }
                else if (letter == 'O')
                {
                    if (owner is not null)
                    {
                        throw context.Error(ref lexer, $"Duplicate owner on room {vnum}.");
                    }

                    owner = Context.ReadString(ref lexer);
                }
                else
                {
                    throw context.Error(ref lexer, $"Room {vnum} has unknown block '{letter}'.");
                }
            }

            var room = new RoomData
            {
                Vnum = vnum,
                Name = name,
                Description = description,
                Flags = (RoomFlags)flags,
                SectorType = sectorType,
                HealRate = healRate,
                ManaRate = manaRate,
                Clan = clan,
                Owner = owner ?? "",
                Exits = exits,
                ExtraDescriptions = extras,
            };

            context._rooms.Add(room);
            context._roomsByVnum.Add(vnum, room);
        }
    }
}
