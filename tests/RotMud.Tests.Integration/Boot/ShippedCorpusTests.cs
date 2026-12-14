using RotMud.Core.Domain;
using RotMud.IO.Area;

namespace RotMud.Tests.Integration;

/// <summary>
/// Loads every file listed in <c>content/area/area.lst</c> in order. The
/// shipped list has 63 files plus the <c>$</c> terminator; the helper files
/// contain only <c>#HELPS</c> or <c>#SOCIALS</c> and have no area records.
/// </summary>
/// <remarks>
/// The tree read here is the one the server loads: the editable copy under
/// <c>content/</c> that <c>tools/export-content.sh</c> produces. Editing it is how an operator adds
/// an area, so this asserts what ships is complete rather than that it still matches the source.
/// </remarks>
[Trait("Suite", "Integration")]
[Trait("Speed", "Slow")]
public sealed class ShippedCorpusTests(ITestOutputHelper output)
{
    private static bool IsHelperFile(string file)
        => file is "help.are" or "social.are" or "rot.are" or "group.are" or "olc.hlp";

    [Fact]
    public void Load_EveryAreaListedFile_InOrder()
    {
        string areaDirectory = CorpusAreaDirectory();
        IReadOnlyList<AreaFile> areas = AreaCorpusLoader.LoadDirectory(areaDirectory);
        List<string> files = [.. areas.Select(area => area.Header.FileName)];

        Assert.Equal(63, areas.Count);
        Assert.Equal("help.are", Path.GetFileName(files[0]));
        Assert.Equal("sesamest.are", Path.GetFileName(files[^1]));

        int mobiles = 0;
        int objects = 0;
        int rooms = 0;
        int resets = 0;
        int shops = 0;
        int specials = 0;

        foreach (AreaFile area in areas)
        {
            string file = Path.GetFileName(area.Header.FileName);

            Assert.Equal(file == "sesamest.are" ? AreaFlavor.Rom24 : AreaFlavor.Rot14, area.Flavor);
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

    [Fact]
    public void EveryShippedFile_ExistsAndIsNotEmpty()
    {
        IReadOnlyList<string> listed = AreaCorpusLoader.ReadAreaList(CorpusPaths.AreaList);

        Assert.NotEmpty(listed);

        foreach (string name in listed)
        {
            string path = CorpusPaths.AreaFile(name);

            Assert.True(File.Exists(path), $"content/area/{name} is listed but missing.");
            Assert.True(new FileInfo(path).Length > 0, $"content/area/{name} is empty.");
        }

        // The song file is read from beside the corpus rather than named by the list.
        Assert.True(File.Exists(CorpusPaths.AreaFile("music.txt")), "content/area/music.txt is missing.");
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

    private static string CorpusAreaDirectory() => CorpusPaths.AreaDirectory;
}
