using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Area;
using Xunit.Abstractions;

namespace RotMud.Tests.Integration;

/// <summary>
/// Behavioral tests for <see cref="WorldAssembler"/>. The cross-file joins and the
/// <c>ROOM_NO_MOB</c> rule come from <c>fix_exits</c> in
/// <c>ROT1_4Src/src/db.c</c>; the corpus case assembles every file listed in
/// <c>area.lst</c> the way <c>boot_db</c> does.
/// </summary>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public sealed class WorldAssemblerTests(ITestOutputHelper output)
{
    [Fact]
    public void Assemble_ResolvesExitsAcrossFiles()
    {
        AreaFile first = MakeFile(1000, 1009, 1000);
        first.Rooms[0].Exits[0] = MakeDoor(0, 2000);

        AreaFile second = MakeFile(2000, 2009, 2000);
        second.Rooms[0].Exits[3] = MakeDoor(3, 1000);

        MudWorld world = WorldAssembler.Assemble([first, second]);

        Room origin = Assert.IsType<Room>(world.GetRoom(1000));
        Room destination = Assert.IsType<Room>(world.GetRoom(2000));

        Assert.Same(destination, origin.Exits[0]?.ToRoom);
        Assert.Same(origin, destination.Exits[3]?.ToRoom);
        Assert.False(origin.Flags.HasFlag(RoomFlags.NoMob));
        Assert.False(destination.Flags.HasFlag(RoomFlags.NoMob));
    }

    [Fact]
    public void Assemble_MarksRoomsWithNoResolvableExitAsNoMob()
    {
        AreaFile file = MakeFile(1000, 1009, 1000, 1001, 1002);
        file.Rooms[1].Exits[2] = MakeDoor(2, 9999);
        file.Rooms[2].Exits[0] = MakeDoor(0, 1000);

        MudWorld world = WorldAssembler.Assemble([file]);

        Assert.True(world.GetRoom(1000)!.Flags.HasFlag(RoomFlags.NoMob));
        Assert.True(world.GetRoom(1001)!.Flags.HasFlag(RoomFlags.NoMob));
        Assert.False(world.GetRoom(1002)!.Flags.HasFlag(RoomFlags.NoMob));
    }

    [Fact]
    public void Assemble_KeepsADeclaredExitThatPointsNowhere()
    {
        AreaFile file = MakeFile(1000, 1009, 1000);
        file.Rooms[0].Exits[1] = MakeDoor(1, 9999);

        MudWorld world = WorldAssembler.Assemble([file]);

        Exit exit = Assert.IsType<Exit>(world.GetRoom(1000)!.Exits[1]);
        Assert.Null(exit.ToRoom);
        Assert.Equal(1, exit.Direction);
    }

    [Fact]
    public void Assemble_AttachesResetsThatTargetRoomsInOtherFiles()
    {
        AreaFile first = MakeFile(1000, 1009, 1000);
        first.OrphanResets.Add(new OrphanReset(2000, new ResetData('M', 3000, 1, 2000, 2)));

        AreaFile second = MakeFile(2000, 2009, 2000);

        MudWorld world = WorldAssembler.Assemble([first, second]);

        Assert.Single(world.GetRoom(2000)!.Prototype.Resets);
        Assert.Empty(world.GetRoom(1000)!.Prototype.Resets);
        Assert.Empty(world.Diagnostics);
    }

    [Fact]
    public void Assemble_ReportsDoorResetsThatTargetRoomsThatDoNotExist()
    {
        AreaFile file = MakeFile(1000, 1009, 1000);
        file.OrphanDoorResets.Add(new OrphanDoorReset(9999, 0, 1));

        MudWorld world = WorldAssembler.Assemble([file]);

        Assert.Single(world.Diagnostics);
        Assert.Contains("unknown room 9999", world.Diagnostics[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Assemble_AppliesCrossFileDoorResets()
    {
        AreaFile first = MakeFile(1000, 1009, 1000);
        first.OrphanDoorResets.Add(new OrphanDoorReset(2000, 0, 2));

        AreaFile second = MakeFile(2000, 2009, 2000);
        second.Rooms[0].Exits[0] = MakeDoor(0, 1000);

        MudWorld world = WorldAssembler.Assemble([first, second]);

        Exit exit = Assert.IsType<Exit>(world.GetRoom(2000)!.Exits[0]);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked, exit.Flags);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.Locked, exit.ResetFlags);
        Assert.Empty(world.Diagnostics);
    }

    [Fact]
    public void Assemble_UsesConvertedObjectPrototypes()
    {
        AreaFile file = MakeFile(1000, 1009, 1000);
        file.Objects.Add(new ObjectData
        {
            Vnum = 1000,
            Name = "sword",
            ShortDescription = "a sword",
            Description = "",
            ItemType = 5,
            Level = 10,
            NewFormat = false,
        });

        MudWorld world = WorldAssembler.Assemble([file]);

        ObjectData prototype = Assert.IsType<ObjectData>(world.GetObjectPrototype(1000));
        Assert.True(prototype.NewFormat);
        Assert.Equal(3, prototype.Value[1]);
        Assert.Equal(100, prototype.Cost);
    }

    [Fact]
    public void Assemble_LoadsTheWholeCorpus()
    {
        string areaDirectory = CorpusAreaDirectory();
        IReadOnlyList<AreaFile> files = AreaCorpusLoader.LoadDirectory(areaDirectory);

        MudWorld world = WorldAssembler.Assemble(files);

        Assert.Equal(files.Count, world.Areas.Count);
        Assert.Equal(62, files.Count);
        Assert.True(world.Rooms.Count > 0, "The assembled world had no rooms.");
        Assert.Equal(244, world.Socials.Count);

        int exits = 0;
        int resolved = 0;
        int noMob = 0;
        int dangling = 0;

        foreach (Room room in world.Rooms)
        {
            if (room.Flags.HasFlag(RoomFlags.NoMob))
            {
                noMob++;
            }

            foreach (Exit? exit in room.Exits)
            {
                if (exit is null)
                {
                    continue;
                }

                exits++;

                if (exit.ToRoom is not null)
                {
                    resolved++;
                }
                else if (exit.Prototype.ToVnum > 0)
                {
                    dangling++;
                }
            }
        }

        output.WriteLine(
            $"areas={world.Areas.Count}, rooms={world.Rooms.Count}, exits={exits}, " +
            $"resolved={resolved}, dangling={dangling}, noMob={noMob}, " +
            $"diagnostics={world.Diagnostics.Count}");

        foreach (string diagnostic in world.Diagnostics.Take(20))
        {
            output.WriteLine(diagnostic);
        }

        Assert.True(exits > 0, "The assembled world had no exits.");
        Assert.True(resolved > 0, "No exit resolved to a room.");
        Assert.True(noMob > 0, "No room was flagged ROOM_NO_MOB.");
        Assert.Empty(world.Diagnostics);
    }

    private static AreaFile MakeFile(int minVnum, int maxVnum, params int[] roomVnums)
    {
        AreaFile file = new()
        {
            Header = new AreaHeader
            {
                FileName = $"test{minVnum}.are",
                Name = $"Test {minVnum}",
                MinVnum = minVnum,
                MaxVnum = maxVnum,
            },
        };

        foreach (int vnum in roomVnums)
        {
            file.Rooms.Add(new RoomData { Vnum = vnum, Name = "A room", Description = "" });
        }

        return file;
    }

    private static DoorData MakeDoor(int direction, int toVnum) => new()
    {
        Direction = direction,
        Keywords = "door",
        Description = "",
        ExitInfo = ExitFlags.IsDoor,
        ToVnum = toVnum,
    };

    private static string CorpusAreaDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "ROT1_4Src", "area");
            if (File.Exists(Path.Combine(candidate, "area.lst")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find ROT1_4Src/area/area.lst.");
    }
}
