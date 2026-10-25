using RotMud.Core.Domain;
using RotMud.IO.Area;
using Xunit;
using Xunit.Abstractions;

namespace RotMud.Tests;

/// <summary>
/// Loads every file listed in <c>ROT1_4Src/area/area.lst</c> in order. The
/// shipped list has 62 files plus the <c>$</c> terminator; the helper files
/// contain only <c>#HELPS</c> or <c>#SOCIALS</c> and have no area records.
/// </summary>
public sealed class AreaLoaderFullCorpusTests(ITestOutputHelper output)
{
    private static bool IsHelperFile(string file)
        => file is "help.are" or "social.are" or "rot.are" or "group.are" or "olc.hlp";

    [Fact]
    public void Load_EveryAreaListedFile_InOrder()
    {
        string areaDirectory = CorpusAreaDirectory();
        List<string> files = ReadAreaList(areaDirectory);

        Assert.Equal(62, files.Count);
        Assert.Equal("help.are", files[0]);
        Assert.Equal("fanatics.are", files[^1]);

        int mobiles = 0;
        int objects = 0;
        int rooms = 0;
        int resets = 0;
        int shops = 0;
        int specials = 0;

        foreach (string file in files)
        {
            AreaFile area = AreaLoader.Load(Path.Combine(areaDirectory, file));

            Assert.Equal(AreaFlavor.Rot14, area.Flavor);
            Assert.False(string.IsNullOrWhiteSpace(area.Header.FileName), $"{file} has no file name.");
            Assert.False(string.IsNullOrWhiteSpace(area.Header.Name), $"{file} has no header name.");

            if (IsHelperFile(file))
            {
                AssertHelperFileHasNoRecords(area);
            }
            else
            {
                Assert.True(area.Rooms.Count > 0, $"{file} has no rooms.");
            }

            mobiles += area.Mobiles.Count;
            objects += area.Objects.Count;
            rooms += area.Rooms.Count;
            shops += area.Shops.Count;
            specials += area.Specials.Count;

            int roomResets = CountResets(area);
            resets += roomResets;

            output.WriteLine(
                $"{file}: mobiles={area.Mobiles.Count}, objects={area.Objects.Count}, " +
                $"rooms={area.Rooms.Count}, resets={roomResets}, shops={area.Shops.Count}, " +
                $"mobprogs={area.MobProgs.Count}, specials={area.Specials.Count}");
        }

        Assert.True(mobiles > 0, "The corpus contained no mobiles.");
        Assert.True(objects > 0, "The corpus contained no objects.");
        Assert.True(rooms > 0, "The corpus contained no rooms.");
        Assert.True(resets > 0, "The corpus contained no resets.");
        Assert.True(shops > 0, "The corpus contained no shops.");
        Assert.True(specials > 0, "The corpus contained no special procedures.");
    }

    private static List<string> ReadAreaList(string areaDirectory)
    {
        List<string> files = [];
        foreach (string raw in File.ReadLines(Path.Combine(areaDirectory, "area.lst")))
        {
            string name = raw.Trim();
            if (name.Length == 0)
            {
                continue;
            }

            if (name[0] == '$')
            {
                break;
            }

            files.Add(name);
        }

        return files;
    }

    private static int CountResets(AreaFile area)
    {
        int count = 0;
        foreach (RoomData room in area.Rooms)
        {
            count += room.Resets.Count;
        }

        return count;
    }

    private static void AssertHelperFileHasNoRecords(AreaFile area)
    {
        Assert.Empty(area.Mobiles);
        Assert.Empty(area.Objects);
        Assert.Empty(area.Rooms);
        Assert.Empty(area.Shops);
        Assert.Empty(area.MobProgs);
        Assert.Empty(area.Specials);
    }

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
