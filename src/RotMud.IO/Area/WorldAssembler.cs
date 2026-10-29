using RotMud.Core.Domain;
using RotMud.Core.Flags;
using AreaNode = RotMud.Core.Domain.Area;

namespace RotMud.IO.Area;

/// <summary>
/// Builds a live <see cref="MudWorld"/> from parsed area files. This is the port's
/// equivalent of the tail of <c>boot_db</c> (<c>ROT1_4Src/src/db.c:444-450</c>):
/// convert legacy objects, register every prototype, then fix exits.
/// </summary>
/// <remarks>
/// <para>
/// Exit resolution follows <c>fix_exits</c> (<c>db.c:1488</c>): every declared
/// door is wrapped in an <see cref="Exit"/>, its target is resolved by vnum, and a
/// room with no resolvable exit gets <c>ROOM_NO_MOB</c> so mobiles never spawn
/// where they cannot leave.
/// </para>
/// <para>
/// MobProg delegate binding stays in Phase 5; <see cref="Area.MobProgs"/> carries
/// the source text unbound until then.
/// </para>
/// </remarks>
public static class WorldAssembler
{
    /// <summary>Assembles a world from parsed areas.</summary>
    /// <param name="files">Parsed area files in load order.</param>
    /// <returns>The assembled world.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="files"/> is null.</exception>
    public static MudWorld Assemble(IReadOnlyList<AreaFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        IReadOnlyDictionary<int, ObjectData> converted = LegacyObjectConverter.Convert(files);

        MudWorld world = new();

        foreach (AreaFile file in files)
        {
            AreaNode area = new(file.Header)
            {
                Mobiles = [.. file.Mobiles],
                Objects = [.. ConvertObjects(file.Objects, converted)],
                Rooms = [.. file.Rooms],
                Shops = [.. file.Shops],
                MobProgs = [.. file.MobProgs],
                Specials = new Dictionary<int, string>(file.Specials),
                Helps = [.. file.Helps],
                Socials = [.. file.Socials],
            };

            world.AddArea(area);
        }

        AttachOrphanResets(files, world);
        ResolveExits(world);

        return world;
    }

    private static IEnumerable<ObjectData> ConvertObjects(
        List<ObjectData> prototypes,
        IReadOnlyDictionary<int, ObjectData> converted)
    {
        foreach (ObjectData prototype in prototypes)
        {
            yield return converted.TryGetValue(prototype.Vnum, out ObjectData? replacement)
                ? replacement
                : prototype;
        }
    }

    private static void AttachOrphanResets(IReadOnlyList<AreaFile> files, MudWorld world)
    {
        foreach (AreaFile file in files)
        {
            foreach (OrphanReset orphan in file.OrphanResets)
            {
                if (world.TryGetRoom(orphan.RoomVnum, out Room room))
                {
                    room.Prototype.Resets.Add(orphan.Reset);
                }
                else
                {
                    world.AddDiagnostic(
                        $"{file.Header.FileName}: reset targets unknown room {orphan.RoomVnum}.");
                }
            }

            foreach (OrphanDoorReset orphan in file.OrphanDoorResets)
            {
                if (!world.TryGetRoom(orphan.RoomVnum, out Room room))
                {
                    world.AddDiagnostic(
                        $"{file.Header.FileName}: door reset targets unknown room {orphan.RoomVnum}.");
                    continue;
                }

                if (orphan.Door < 0 || orphan.Door >= DoorData.DirectionCount
                    || room.Prototype.Exits[orphan.Door] is not { } door)
                {
                    world.AddDiagnostic(
                        $"{file.Header.FileName}: door reset targets missing door {orphan.Door} " +
                        $"in room {orphan.RoomVnum}.");
                    continue;
                }

                if (!door.ExitInfo.HasFlag(ExitFlags.IsDoor))
                {
                    world.AddDiagnostic(
                        $"{file.Header.FileName}: door reset targets a passage, not a door, " +
                        $"in room {orphan.RoomVnum}.");
                    continue;
                }

                ExitFlags added = orphan.LockState switch
                {
                    1 => ExitFlags.Closed,
                    2 => ExitFlags.Closed | ExitFlags.Locked,
                    _ => ExitFlags.None,
                };

                room.Prototype.Exits[orphan.Door] = door with { ExitInfo = door.ExitInfo | added };
            }
        }
    }

    private static void ResolveExits(MudWorld world)
    {
        foreach (Room room in world.Rooms)
        {
            bool anyResolved = false;

            for (int door = 0; door < DoorData.DirectionCount; door++)
            {
                if (room.Prototype.Exits[door] is not { } prototype)
                {
                    continue;
                }

                Exit exit = new(prototype);

                if (prototype.ToVnum > 0 && world.TryGetRoom(prototype.ToVnum, out Room destination))
                {
                    exit.ToRoom = destination;
                    anyResolved = true;
                }

                room.Exits[door] = exit;
            }

            if (!anyResolved)
            {
                room.Flags |= RoomFlags.NoMob;
            }
        }
    }
}
