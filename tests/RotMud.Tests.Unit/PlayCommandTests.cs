using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers the jukebox: the <c>play</c> verb, the song file parser, and the <c>PULSE_MUSIC</c>
/// handler that walks a song one line at a time.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PlayCommandTests
{
    [Fact]
    public void Play_WithNoArgument_SaysPlayWhat()
    {
        Fixture fixture = new();

        Assert.Contains("Play what?", fixture.Run("play"), StringComparison.Ordinal);
    }

    [Fact]
    public void Play_WithNoJukeboxInTheRoom_SaysItSeesNothingToPlay()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character player = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);

        Assert.Contains(
            "You see nothing to play.",
            CommandFixtures.Run(world, player, "play bullet"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Play_WithAnUnknownSong_SaysItIsNotAvailable()
    {
        Fixture fixture = new();

        Assert.Contains(
            "That song isn't available.",
            fixture.Run("play zzz"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Play_QueuesTheSongAndResetsTheLineCursor()
    {
        Fixture fixture = new();
        string output = fixture.Run("play bullet");

        Assert.Contains("Coming right up.", output, StringComparison.Ordinal);

        // Slot one holds the song and slot zero says it has not started, so the next pulse
        // announces the title.
        Assert.Equal(0, fixture.Jukebox.Value[1]);
        Assert.Equal(-1, fixture.Jukebox.Value[0]);
    }

    [Fact]
    public void Play_WithAFullBox_SaysItIsFullUp()
    {
        Fixture fixture = new();
        fixture.Jukebox.Value[4] = 1;

        Assert.Contains(
            "The jukebox is full up right now.",
            fixture.Run("play bullet"),
            StringComparison.Ordinal);

        Assert.Equal(1, fixture.Jukebox.Value[4]);
    }

    [Fact]
    public void Play_MatchesAWholeTypedPhraseAgainstTheTitle()
    {
        Fixture fixture = new();

        Assert.Contains(
            "Coming right up.",
            fixture.Run("play bullet the blue"),
            StringComparison.Ordinal);

        Assert.Equal(0, fixture.Jukebox.Value[1]);
    }

    [Fact]
    public void Play_WhenFourSongsAreQueued_TakesTheFourthSlot()
    {
        Fixture fixture = new();

        // Three songs are already queued, so the fourth lands in the last free slot.
        fixture.Jukebox.Value[1] = 0;
        fixture.Jukebox.Value[2] = 1;
        fixture.Jukebox.Value[3] = 2;

        fixture.Run("play comf");

        Assert.Equal(1, fixture.Jukebox.Value[4]);
    }

    [Fact]
    public void PlayList_PrintsTheBoxNameAndTwoTitlesPerRow()
    {
        Fixture fixture = new();
        string output = fixture.Run("play list");

        Assert.Contains("A jukebox has the following songs available:", output, StringComparison.Ordinal);

        string firstRow = string.Concat(
            "Bullet the Blue Sky".PadRight(35),
            " ",
            "Comfortably Numb".PadRight(35),
            " ");

        Assert.Contains(firstRow, output, StringComparison.Ordinal);
        Assert.Contains("One".PadRight(35), output, StringComparison.Ordinal);
    }

    [Fact]
    public void PlayListArtist_PrintsTheArtistAndTheTitle()
    {
        Fixture fixture = new();
        string output = fixture.Run("play list artist");

        string row = string.Concat("U2".PadRight(39), " ", "Bullet the Blue Sky".PadRight(39));

        Assert.Contains(row, output, StringComparison.Ordinal);
        Assert.Contains("Pink Floyd".PadRight(39), output, StringComparison.Ordinal);
    }

    [Fact]
    public void PlayListArtist_WithAPrefix_KeepsTheMatchingRows()
    {
        Fixture fixture = new();
        string output = fixture.Run("play list artist u2");

        Assert.Contains("Bullet the Blue Sky", output, StringComparison.Ordinal);
        Assert.Contains("One", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Comfortably Numb", output, StringComparison.Ordinal);
    }

    [Fact]
    public void PlayList_WithABareWord_StillListsEverything()
    {
        Fixture fixture = new();

        // The word after list is consumed by one_argument and no prefix is left, so the source
        // filters on nothing. Keeping the quirk is the point.
        string output = fixture.Run("play list pink");

        Assert.Contains("Bullet the Blue Sky", output, StringComparison.Ordinal);
        Assert.Contains("Comfortably Numb", output, StringComparison.Ordinal);
    }

    [Fact]
    public void PlayLoud_QueuesOnTheChannelInsteadOfTheBox()
    {
        Fixture fixture = new();

        Assert.Contains("Coming right up.", fixture.Run("play loud one"), StringComparison.Ordinal);

        Assert.Equal(2, fixture.World.Channel.Current);
        Assert.Equal(-1, fixture.World.Channel.CurrentLine);
        Assert.Equal(-1, fixture.Jukebox.Value[1]);
    }

    [Fact]
    public void PlayLoud_WithAFullChannel_SaysItIsFullUp()
    {
        Fixture fixture = new();

        for (int index = 0; index < SongLimits.MaxGlobal; index++)
        {
            Assert.True(fixture.World.Channel.TryEnqueue(0));
        }

        Assert.Contains(
            "The jukebox is full up right now.",
            fixture.Run("play loud one"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Music_AnnouncesTheTitleAndThenOneLyricPerPulse()
    {
        Fixture fixture = new();
        MusicHandler handler = new(fixture.World, fixture.Sink);

        fixture.World.Channel.TryEnqueue(0);

        handler.Execute();
        Assert.Contains("Music: {NU2, Bullet the Blue Sky{x", fixture.Sink.Text, StringComparison.Ordinal);

        handler.Execute();
        Assert.Contains("Music: '{NIn the howling wind{x'", fixture.Sink.Text, StringComparison.Ordinal);

        handler.Execute();
        Assert.Contains("Music: '{NSee it driving nails{x'", fixture.Sink.Text, StringComparison.Ordinal);

        // The song is spent, so the channel clears itself and stops talking.
        handler.Execute();
        Assert.Equal(-1, fixture.World.Channel.Current);
    }

    [Fact]
    public void Music_SkipsQuietAndMusiclessPlayers()
    {
        Fixture fixture = new();
        Character quiet = CommandFixtures.CreatePlayer(fixture.World, "Quiet", fixture.Room);
        Character silent = CommandFixtures.CreatePlayer(fixture.World, "Silent", fixture.Room);

        quiet.Comm = CommFlags.Quiet;
        silent.Comm = CommFlags.NoMusic;

        MusicHandler handler = new(fixture.World, fixture.Sink);
        fixture.World.Channel.TryEnqueue(0);

        handler.Execute();

        Assert.Contains("Music: {NU2", fixture.Sink.TextFor(fixture.Player), StringComparison.Ordinal);
        Assert.Empty(fixture.Sink.TextFor(quiet));
        Assert.Empty(fixture.Sink.TextFor(silent));
    }

    [Fact]
    public void Music_StartsTheBoxWithTheTitleThenBopsThroughTheLyrics()
    {
        Fixture fixture = new();
        fixture.Jukebox.Value[1] = 0;

        MusicHandler handler = new(fixture.World, fixture.Sink);

        handler.Execute();

        Assert.Contains(
            "a jukebox starts playing {NU2, Bullet the Blue Sky{x.",
            fixture.Sink.TextFor(fixture.Player),
            StringComparison.Ordinal);

        Assert.Equal(0, fixture.Jukebox.Value[0]);

        handler.Execute();

        Assert.Contains(
            "a jukebox bops: '{NIn the howling wind{x'",
            fixture.Sink.TextFor(fixture.Player),
            StringComparison.Ordinal);

        Assert.Equal(1, fixture.Jukebox.Value[0]);
    }

    [Fact]
    public void Music_WhenASongEnds_ScrollsTheQueueForward()
    {
        Fixture fixture = new();

        fixture.Jukebox.Value[0] = 2;
        fixture.Jukebox.Value[1] = 0;
        fixture.Jukebox.Value[2] = 1;
        fixture.Jukebox.Value[3] = 2;
        fixture.Jukebox.Value[4] = -1;

        MusicHandler handler = new(fixture.World, fixture.Sink);
        handler.Execute();

        Assert.Equal(-1, fixture.Jukebox.Value[0]);
        Assert.Equal(1, fixture.Jukebox.Value[1]);
        Assert.Equal(2, fixture.Jukebox.Value[2]);
        Assert.Equal(-1, fixture.Jukebox.Value[3]);
        Assert.Equal(-1, fixture.Jukebox.Value[4]);
    }

    [Fact]
    public void Music_IgnoresABoxThatIsNotPlaying()
    {
        Fixture fixture = new();
        MusicHandler handler = new(fixture.World, fixture.Sink);

        handler.Execute();

        Assert.Empty(fixture.Sink.Text);
    }

    [Fact]
    public void Music_InAnEmptyRoom_AdvancesTheSongInSilence()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        world.Songs = Book();

        GameObject jukebox = Place(world, world.GetRoom(3001)!);
        jukebox.Value[0] = 0;
        jukebox.Value[1] = 0;

        RecordingSink sink = new();
        new MusicHandler(world, sink).Execute();

        // The source increments the line counter before it checks for a listener.
        Assert.Equal(1, jukebox.Value[0]);
        Assert.Empty(sink.Text);
    }

    [Fact]
    public void Examine_OnAJukebox_ListsItsSongs()
    {
        Fixture fixture = new();

        Assert.Contains(
            "A jukebox has the following songs available:",
            fixture.Run("examine jukebox"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void NewJukebox_HasAnEmptyQueue()
    {
        Fixture fixture = new();

        foreach (int value in fixture.Jukebox.Value)
        {
            Assert.Equal(-1, value);
        }
    }

    [Fact]
    public void SongFile_ParsesTheShippedSongFile()
    {
        SongBook book = SongFile.Load(ShippedSongFile());

        Assert.Equal(16, book.Count);

        Song first = book[0]!;
        Assert.Equal("U2", first.Group);
        Assert.Equal("Bullet the Blue Sky", first.Name);
        Assert.Equal(28, first.Lines);
        Assert.Equal("In the howling wind comes a stinging rain", first.Lyrics[0]);

        Assert.Equal("With or Without You", book[15]!.Name);

        foreach (Song song in book.Songs)
        {
            Assert.NotEmpty(song.Group);
            Assert.NotEmpty(song.Name);
            Assert.InRange(song.Lines, 1, SongLimits.MaxLines);

            foreach (string line in song.Lyrics)
            {
                Assert.DoesNotContain('\r', line);
                Assert.NotEmpty(line);
            }
        }
    }

    [Fact]
    public void SongFile_StopsAtTheEndMarker()
    {
        const string text = """
            U2~
            One~
            Is it getting better
            ~
            #
            Pink Floyd~
            Comfortably Numb~
            Hello
            ~
            """;

        SongBook book = SongFile.Parse(text);

        Assert.Equal(1, book.Count);
        Assert.Equal("One", book[0]!.Name);
    }

    [Fact]
    public void SongFile_StopsAtTheSongLimit()
    {
        System.Text.StringBuilder text = new();

        for (int index = 0; index < SongLimits.MaxSongs + 5; index++)
        {
            text.Append("Artist~").Append('\n')
                .Append("Song ").Append(index).Append("~").Append('\n')
                .Append("A line").Append('\n')
                .Append('~').Append('\n');
        }

        Assert.Equal(SongLimits.MaxSongs, SongFile.Parse(text.ToString()).Count);
    }

    [Fact]
    public void SongFile_DropsLinesPastTheLineLimit()
    {
        System.Text.StringBuilder text = new();
        text.Append("Artist~").Append('\n').Append("Song~").Append('\n');

        for (int index = 0; index < SongLimits.MaxLines + 5; index++)
        {
            text.Append("Line ").Append(index).Append('\n');
        }

        text.Append('~').Append('\n');

        Song song = SongFile.Parse(text.ToString())[0]!;

        Assert.Equal(SongLimits.MaxLines, song.Lines);
        Assert.Equal("Line 0", song.Lyrics[0]);
    }

    [Fact]
    public void SongBook_Find_MatchesAPrefixAndRejectsAnUnknownTitle()
    {
        SongBook book = Book();

        Assert.Equal(2, book.Find("o"));
        Assert.Equal(1, book.Find("comf"));
        Assert.Equal(-1, book.Find("zzz"));
    }

    [Fact]
    public void SongBook_Index_AnswersNullOutsideTheTable()
    {
        SongBook book = Book();

        Assert.Null(book[-1]);
        Assert.Null(book[book.Count]);
        Assert.NotNull(book[0]);
    }

    /// <summary>A world with one test room, one player, and one jukebox.</summary>
    private sealed class Fixture
    {
        public Fixture()
        {
            World = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
            World.Songs = Book();
            Room = World.GetRoom(3001)!;
            Player = CommandFixtures.CreatePlayer(World, "Tester", Room);
            Jukebox = Place(World, Room);
        }

        public MudWorld World { get; }

        public Room Room { get; }

        public Character Player { get; }

        public GameObject Jukebox { get; }

        public RecordingSink Sink { get; } = new();

        public string Run(string line) => CommandFixtures.Run(World, Player, line);
    }

    /// <summary>Three songs, two of them by the same artist.</summary>
    private static SongBook Book() =>
        new(
        [
            new Song("U2", "Bullet the Blue Sky", ["In the howling wind", "See it driving nails"]),
            new Song("Pink Floyd", "Comfortably Numb", ["Hello", "Is there anybody in there"]),
            new Song("U2", "One", ["Is it getting better"]),
        ]);

    private static GameObject Place(MudWorld world, Room room)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = 3801,
            Name = "jukebox",
            ShortDescription = "a jukebox",
            Description = "A jukebox stands against the wall.\n\r",
            ItemType = ItemTypes.Jukebox,
        });

        world.AddGameObject(item);
        room.AddObject(item);

        return item;
    }

    /// <summary>Finds the song file the areas ship with, or fails the test.</summary>
    private static string ShippedSongFile()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "rot14-src", "area", SongLimits.FileName);

            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not find rot14-src/area/{SongLimits.FileName}.");
    }
}
