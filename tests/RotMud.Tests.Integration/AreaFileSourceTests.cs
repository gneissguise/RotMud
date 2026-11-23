using Microsoft.Extensions.Logging.Abstractions;
using RotMud.IO.Area;
using RotMud.Server.Boot;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The area file source seam: the same parser over text a test holds, with no temporary files.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class AreaFileSourceTests
{
    private const string RoomArea =
        "#AREADATA\n" +
        "Name In Memory~\n" +
        "VNUMs 3000 3999\n" +
        "End\n" +
        "#ROOMS\n" +
        "#3000\n" +
        "In Memory Room~\n" +
        "A plain room.~\n" +
        "0 0 1\n" +
        "S\n" +
        "#0\n" +
        "#$\n";

    [Fact]
    public void InMemorySourceAnswersByNormalisedPath()
    {
        InMemoryAreaFileSource source = new(new Dictionary<string, string>
        {
            ["/corpus/test.are"] = RoomArea,
        });

        Assert.True(source.Exists("/corpus/test.are"));
        Assert.True(source.Exists(@"\corpus\test.are"));
        Assert.False(source.Exists("/corpus/missing.are"));
        Assert.Equal(RoomArea, source.ReadText("/corpus/test.are"));
    }

    [Fact]
    public void ReadAreaList_ReadsThroughTheSource()
    {
        InMemoryAreaFileSource source = new(new Dictionary<string, string>
        {
            ["/corpus/area.lst"] = "* a comment\nfirst.are\nsecond.are\nfirst.are\n$\n",
        });

        IReadOnlyList<string> files = AreaCorpusLoader.ReadAreaList(source, "/corpus/area.lst");

        Assert.Equal(["first.are", "second.are"], files);
    }

    [Fact]
    public void LoadDirectory_ReadsEveryListedFileThroughTheSource()
    {
        InMemoryAreaFileSource source = new(new Dictionary<string, string>
        {
            ["/corpus/area.lst"] = "test.are\n$\n",
            ["/corpus/test.are"] = RoomArea,
        });

        IReadOnlyList<AreaFile> areas = AreaCorpusLoader.LoadDirectory(source, "/corpus");

        AreaFile area = Assert.Single(areas);
        Assert.Equal("In Memory", area.Header.Name);
        Assert.Single(area.Rooms);
    }

    [Fact]
    public void ReadAreaList_ThrowsWhenTheListIsMissing()
    {
        InMemoryAreaFileSource source = new([]);

        Assert.Throws<FileNotFoundException>(() => AreaCorpusLoader.ReadAreaList(source, "/corpus/area.lst"));
    }

    [Fact]
    public void WorldBoot_BootsTheCorpusFromMemoryAndStampsTheInjectedClock()
    {
        using TempDatabase database = new();
        using TempDirectory boards = new();
        DateTimeOffset instant = new(2001, 2, 3, 4, 5, 6, TimeSpan.Zero);
        FakeTimeProvider clock = new(instant);

        InMemoryAreaFileSource source = new(new Dictionary<string, string>
        {
            ["/corpus/area.lst"] = "test.are\n$\n",
            ["/corpus/test.are"] = RoomArea,
        });

        WorldBootOptions options = new()
        {
            AreasEnabled = true,
            AreasDirectory = "/corpus",
            AreasListPath = "/corpus/area.lst",
            LicensingHelpPath = "/corpus/licensing.are",
            BoardsDirectory = boards.Path,
            AreaFiles = source,
            Clock = clock,
        };

        WorldBootResult result = WorldBoot.Run(
            options,
            new AreaStore(database.Database),
            database.Database,
            NullLoggerFactory.Instance);

        Assert.Equal(1, result.CorpusAreas);
        Assert.Single(result.World.Areas);
        Assert.Equal(instant, result.World.BootTime.ToUniversalTime());
    }
}
