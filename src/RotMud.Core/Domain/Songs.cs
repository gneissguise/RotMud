// Ported from RoT 1.4 (ROT1_4Src/src/music.c, ROT1_4Src/src/music.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The limits and the file name the jukebox subsystem carries over from <c>music.h</c>.
/// </summary>
/// <remarks>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </remarks>
public static class SongLimits
{
    /// <summary><c>MAX_SONGS</c>: how many songs the song file may define.</summary>
    /// <remarks>
    /// The source stops reading at this count and leaves the rest of the file unread, which is
    /// why a file with a twenty-first song loads only the first twenty.
    /// </remarks>
    public const int MaxSongs = 20;

    /// <summary><c>MAX_LINES</c>: how many lyric lines one song may hold.</summary>
    public const int MaxLines = 100;

    /// <summary>
    /// <c>MAX_GLOBAL</c>: how many songs the loud channel can queue behind the one playing.
    /// </summary>
    public const int MaxGlobal = 10;

    /// <summary><c>MUSIC_FILE</c>: the song file, which lives beside the area files.</summary>
    public const string FileName = "music.txt";
}

/// <summary>One song: an artist, a title, and its lyric lines.</summary>
/// <remarks>
/// The source calls the artist the group, after the <c>group</c> field of <c>song_data</c>, and
/// the <c>list artist</c> form of <c>play</c> lists exactly that field.
/// </remarks>
public sealed class Song
{
    private readonly string[] _lyrics;

    /// <summary>Creates a song.</summary>
    /// <param name="group">Artist name, the source's <c>group</c>.</param>
    /// <param name="name">Title, the field <c>play</c> matches a typed prefix against.</param>
    /// <param name="lyrics">Lyric lines in order, one out per pulse.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public Song(string group, string name, IReadOnlyList<string> lyrics)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(lyrics);

        Group = group;
        Name = name;
        _lyrics = [.. lyrics];
    }

    /// <summary>Artist name, the source's <c>song_data.group</c>.</summary>
    public string Group { get; }

    /// <summary>Title, the source's <c>song_data.name</c>.</summary>
    public string Name { get; }

    /// <summary>Lyric lines in order, the source's <c>song_data.lyrics</c>.</summary>
    public IReadOnlyList<string> Lyrics => _lyrics;

    /// <summary>How many lyric lines the song has, the source's <c>song_data.lines</c>.</summary>
    public int Lines => _lyrics.Length;
}

/// <summary>
/// The loaded song list, the <c>song_table</c> global of <c>music.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The C table is a fixed array terminated by a null <c>name</c>, and every walk of it stops at
/// that null. The port keeps a list where the null cannot happen, so a walk simply ends and a
/// stale index answers null instead of reading past the end.
/// </para>
/// </remarks>
public sealed class SongBook
{
    private readonly Song[] _songs;

    /// <summary>The empty book a world starts with, the source's table before <c>load_songs</c>.</summary>
    public static SongBook Empty { get; } = new([]);

    /// <summary>Creates a book from songs in file order.</summary>
    /// <param name="songs">Songs in the order the file lists them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="songs"/> is null.</exception>
    public SongBook(IReadOnlyList<Song> songs)
    {
        ArgumentNullException.ThrowIfNull(songs);

        _songs = [.. songs];
    }

    /// <summary>Songs in file order, which is the order the listing prints them in.</summary>
    public IReadOnlyList<Song> Songs => _songs;

    /// <summary>How many songs are loaded, the walked length of the <c>song_table</c>.</summary>
    public int Count => _songs.Length;

    /// <summary>Looks a song up by table position.</summary>
    /// <param name="index">Table position, which a jukebox object stores in its values.</param>
    /// <returns>The song, or null when the index falls outside the table.</returns>
    public Song? this[int index] =>
        (uint)index < (uint)_songs.Length ? _songs[index] : null;

    /// <summary>
    /// Finds the first song whose title starts with a typed prefix, the scan <c>do_play</c> runs.
    /// </summary>
    /// <param name="prefix">Text the player typed, matched the way <c>str_prefix</c> does.</param>
    /// <returns>The song's table position, or -1 when no title matches.</returns>
    /// <remarks>
    /// <c>str_prefix</c> compares every character of the typed prefix and stops, so a player may
    /// type a whole phrase as long as it matches the start of a title. An empty prefix matches
    /// the first song, exactly as the C loop does, and the caller rejects an empty argument
    /// before it gets here.
    /// </remarks>
    public int Find(ReadOnlySpan<char> prefix)
    {
        for (int index = 0; index < _songs.Length; index++)
        {
            if (_songs[index].Name.AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }
}

/// <summary>
/// Reads the song file, the <c>load_songs</c> port of <c>music.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The layout is one record after another: the artist to a tilde, the title to a tilde, one
/// lyric line per line of the file, then a line holding a single tilde. A record whose first
/// non-blank character is a hash ends the file. Loading happens once at boot, so the reader
/// works over the whole text at once rather than trying to avoid an allocation the way the
/// command paths do.
/// </para>
/// <para>
/// Leading whitespace is skipped before every token, which is what <c>fread_letter</c> and
/// <c>fread_string_eol</c> both do, so a blank line can never become a lyric. Trailing spaces
/// are kept, again matching the source, which stops a lyric at the newline rather than trimming
/// it. One difference: the C converts each newline inside a tilde string to a carriage return
/// pair, and the port keeps the line break it read, because every text path downstream already
/// treats a bare newline as the break.
/// </para>
/// </remarks>
public static class SongFile
{
    /// <summary>The character a record's first position must not hold, the source's end marker.</summary>
    private const char EndMarker = '#';

    /// <summary>The character that ends the artist and title tokens.</summary>
    private const char TokenTerminator = '~';

    /// <summary>Loads a song file from disk, the boot-time path.</summary>
    /// <param name="path">Path to the song file.</param>
    /// <returns>The parsed book.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is blank.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    public static SongBook Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"The song file {path} does not exist.", path);
        }

        return Parse(File.ReadAllText(path));
    }

    /// <summary>Parses song file text.</summary>
    /// <param name="text">Whole contents of a song file.</param>
    /// <returns>The parsed book, which is empty when the text holds no records.</returns>
    public static SongBook Parse(ReadOnlySpan<char> text)
    {
        List<Song> songs = [];
        int position = 0;

        while (songs.Count < SongLimits.MaxSongs)
        {
            SkipWhitespace(text, ref position);

            if (position >= text.Length)
            {
                break;
            }

            if (text[position] == EndMarker)
            {
                break;
            }

            if (ReadToken(text, ref position) is not { } group
                || ReadToken(text, ref position) is not { } name)
            {
                break;
            }

            songs.Add(new Song(group, name, ReadLyrics(text, ref position)));
        }

        return new SongBook(songs);
    }

    /// <summary>Reads lyric lines up to the record's lone tilde.</summary>
    /// <param name="text">Whole song file text.</param>
    /// <param name="position">Read cursor, advanced past the tilde.</param>
    /// <returns>The lyric lines in order.</returns>
    private static string[] ReadLyrics(ReadOnlySpan<char> text, ref int position)
    {
        List<string> lyrics = [];

        while (true)
        {
            SkipWhitespace(text, ref position);

            if (position >= text.Length)
            {
                break;
            }

            if (text[position] == TokenTerminator)
            {
                position++;
                break;
            }

            string line = ReadLine(text, ref position);

            // The source overruns its own array past MAX_LINES and abandons the song mid-way.
            // The port keeps reading so the record still ends where the file says it ends, and
            // drops the overflow.
            if (lyrics.Count < SongLimits.MaxLines)
            {
                lyrics.Add(line);
            }
        }

        return [.. lyrics];
    }

    /// <summary>Reads a tilde-terminated token, the <c>fread_string</c> form.</summary>
    /// <param name="text">Whole song file text.</param>
    /// <param name="position">Read cursor, advanced past the tilde.</param>
    /// <returns>The token text, or null when the file ends before the tilde.</returns>
    private static string? ReadToken(ReadOnlySpan<char> text, ref int position)
    {
        SkipWhitespace(text, ref position);

        int length = text[position..].IndexOf(TokenTerminator);

        if (length < 0)
        {
            return null;
        }

        string value = text.Slice(position, length).ToString();
        position += length + 1;
        return value;
    }

    /// <summary>Reads to the end of the current line, the <c>fread_string_eol</c> form.</summary>
    /// <param name="text">Whole song file text.</param>
    /// <param name="position">Read cursor, left on the line break for the next skip.</param>
    /// <returns>The line without its break.</returns>
    private static string ReadLine(ReadOnlySpan<char> text, ref int position)
    {
        int end = position;

        while (end < text.Length && text[end] is not ('\n' or '\r'))
        {
            end++;
        }

        string value = text[position..end].ToString();
        position = end;
        return value;
    }

    /// <summary>Skips blanks, including line breaks, as every source reader does first.</summary>
    /// <param name="text">Whole song file text.</param>
    /// <param name="position">Read cursor.</param>
    private static void SkipWhitespace(ReadOnlySpan<char> text, ref int position)
    {
        while (position < text.Length && char.IsWhiteSpace(text[position]))
        {
            position++;
        }
    }
}

/// <summary>
/// The loud channel's song queue, the <c>channel_songs</c> global of <c>music.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Slot one holds the song being played and slots two through eleven hold the queue behind it,
/// which is why the source declares eleven slots for a limit of ten songs. Slot zero is not a
/// song at all: it is how far into the current song the channel has got, and a negative value
/// there means the title has not been announced yet. The world owns the only instance, which is
/// the port's stand-in for the source's process-wide array.
/// </para>
/// </remarks>
public sealed class SongChannel
{
    private readonly int[] _slots = new int[SongLimits.MaxGlobal + 1];

    /// <summary>Creates an idle channel, the source's all minus one starting array.</summary>
    public SongChannel() => Array.Fill(_slots, -1);

    /// <summary>How far into the current song the channel has got, the source's slot zero.</summary>
    public int CurrentLine
    {
        get => _slots[0];
        set => _slots[0] = value;
    }

    /// <summary>Song being played, or -1 when the channel is idle, the source's slot one.</summary>
    public int Current
    {
        get => _slots[1];
        set => _slots[1] = value;
    }

    /// <summary>Whether the queue is full, the source's test on its last slot.</summary>
    public bool IsFull => _slots[SongLimits.MaxGlobal] > -1;

    /// <summary>Queues a song behind the one playing.</summary>
    /// <param name="song">Table position of the song to queue.</param>
    /// <returns>Whether the song was queued, false when the queue is full.</returns>
    /// <remarks>
    /// A song that lands in slot one becomes the current song, so the line cursor resets to
    /// minus one and the next pulse announces its title.
    /// </remarks>
    public bool TryEnqueue(int song)
    {
        for (int slot = 1; slot <= SongLimits.MaxGlobal; slot++)
        {
            if (_slots[slot] >= 0)
            {
                continue;
            }

            if (slot == 1)
            {
                _slots[0] = -1;
            }

            _slots[slot] = song;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Drops the finished song and moves the queue up one place, the shift <c>song_update</c>
    /// performs.
    /// </summary>
    public void Advance()
    {
        _slots[0] = -1;

        for (int slot = 1; slot < SongLimits.MaxGlobal; slot++)
        {
            _slots[slot] = _slots[slot + 1];
        }

        _slots[SongLimits.MaxGlobal] = -1;
    }
}
