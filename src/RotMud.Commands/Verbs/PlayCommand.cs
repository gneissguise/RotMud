// Ported from RoT 1.4 (ROT1_4Src/src/music.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_play</c> port from <c>music.c</c>: asking a jukebox, or the loud channel, for a
/// song.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A jukebox carries its whole state in its five values: <c>value[0]</c> is how far into the
/// current song it has got, with minus one meaning the song has not started, and
/// <c>value[1]</c> through <c>value[4]</c> are the song table positions of the current song and
/// the three queued behind it. <c>play loud</c> skips the object altogether and queues on the
/// world channel instead, which any staff member can start for every listening player.
/// </para>
/// <para>
/// Three port choices. The listing is written straight out instead of through
/// <c>page_to_char</c>, because the port has no pager and streaming is what every other long
/// listing does. The room scan picks the first jukebox the character can see, exactly as the C
/// loop does, so a second jukebox in the room is unreachable. And the source's comment-worthy
/// quirk is kept: a bare <c>play list word</c> does not filter anything, because the word is
/// consumed by <c>one_argument</c> and only <c>list artist word</c> leaves a prefix behind.
/// </para>
/// </remarks>
public static class PlayCommand
{
    /// <summary>Column width of the artist in an <c>artist</c> listing, the source's <c>%-39s</c>.</summary>
    private const int ArtistColumn = 39;

    /// <summary>Separator between the two columns of an <c>artist</c> listing.</summary>
    private const char ColumnGap = ' ';

    /// <summary>Column width of a title, the source's <c>%-35s</c>.</summary>
    private const int TitleColumn = 35;

    /// <summary>How many titles print across one line.</summary>
    private const int TitlesPerRow = 2;

    /// <summary>Last of the four value slots a jukebox queues songs in.</summary>
    private const int LastQueueSlot = 4;

    /// <summary>First of the four value slots a jukebox queues songs in.</summary>
    private const int FirstQueueSlot = 1;

    /// <summary>Slot holding how far into the current song the jukebox has got.</summary>
    private const int LineSlot = 0;

    /// <summary>Runs <c>play</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Song to play, or <c>list</c> and <c>loud</c> forms.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> remainder);
        GameObject? jukebox = FindJukebox(ch);

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Play what?");
            return;
        }

        if (jukebox is null)
        {
            SendToCharacter.WriteLine(context, "You see nothing to play.");
            return;
        }

        if (word.Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            List(context, jukebox, remainder);
            return;
        }

        bool global = word.Equals("loud", StringComparison.OrdinalIgnoreCase);

        // The source keeps the original argument for the plain form and only rebinds it for
        // "loud", so a player may type a whole phrase and it is matched against the title.
        ReadOnlySpan<char> wanted = global ? remainder : argument;

        if (wanted.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Play what?");
            return;
        }

        SongChannel channel = context.World.Channel;
        bool full = global ? channel.IsFull : jukebox.Value[LastQueueSlot] > -1;

        if (full)
        {
            SendToCharacter.WriteLine(context, "The jukebox is full up right now.");
            return;
        }

        int song = context.World.Songs.Find(wanted);

        if (song < 0)
        {
            SendToCharacter.WriteLine(context, "That song isn't available.");
            return;
        }

        SendToCharacter.WriteLine(context, "Coming right up.");

        if (global)
        {
            channel.TryEnqueue(song);
            return;
        }

        QueueOnJukebox(jukebox, song);
    }

    /// <summary>Finds the first jukebox in the character's room that they can see.</summary>
    /// <param name="viewer">Character looking.</param>
    /// <returns>The jukebox, or null when the room holds none they can see.</returns>
    private static GameObject? FindJukebox(Character viewer)
    {
        if (viewer.InRoom is not Room room)
        {
            return null;
        }

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            if (item.Prototype.ItemType == ItemTypes.Jukebox && Visibility.CanSeeObject(viewer, item))
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>Queues a song behind whatever the jukebox is already playing.</summary>
    /// <param name="jukebox">Jukebox to queue on.</param>
    /// <param name="song">Song table position.</param>
    private static void QueueOnJukebox(GameObject jukebox, int song)
    {
        for (int slot = FirstQueueSlot; slot <= LastQueueSlot; slot++)
        {
            if (jukebox.Value[slot] >= 0)
            {
                continue;
            }

            // A song that lands in the first queue slot becomes the current song, so the line
            // cursor restarts and the next pulse announces its title instead of a lyric.
            if (slot == FirstQueueSlot)
            {
                jukebox.Value[LineSlot] = -1;
            }

            jukebox.Value[slot] = song;
            return;
        }
    }

    /// <summary>Prints the songs the box carries, the <c>list</c> branch of <c>do_play</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="jukebox">Jukebox being asked.</param>
    /// <param name="argument">Text after <c>list</c>, which may name <c>artist</c> and a prefix.</param>
    private static void List(in CommandContext context, GameObject jukebox, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> filter);
        bool artist = word.Equals("artist", StringComparison.OrdinalIgnoreCase);
        bool match = !filter.IsEmpty;

        string header = $"{jukebox.ShortDescription} has the following songs available:";
        SendToCharacter.WriteLine(context, VerbText.Capitalise(header));

        SongBook book = context.World.Songs;
        StringBuilder row = new();
        int column = 0;

        foreach (Song song in book.Songs)
        {
            if (artist)
            {
                if (match && !Starts(filter, song.Group))
                {
                    continue;
                }

                row.Clear();
                row.Append(VerbText.Pad(song.Group, ArtistColumn))
                    .Append(ColumnGap)
                    .Append(VerbText.Pad(song.Name, ArtistColumn));
                SendToCharacter.WriteLine(context, row.ToString());
                continue;
            }

            if (match && !Starts(filter, song.Name))
            {
                continue;
            }

            row.Append(VerbText.Pad(song.Name, TitleColumn)).Append(ColumnGap);

            if (++column % TitlesPerRow == 0)
            {
                SendToCharacter.WriteLine(context, row.ToString());
                row.Clear();
            }
        }

        if (row.Length > 0)
        {
            SendToCharacter.WriteLine(context, row.ToString());
        }
    }

    /// <summary>Case-insensitive prefix test, the <c>str_prefix</c> comparison.</summary>
    /// <param name="prefix">What the player typed.</param>
    /// <param name="text">Text to test against it.</param>
    /// <returns>Whether <paramref name="text"/> starts with <paramref name="prefix"/>.</returns>
    private static bool Starts(ReadOnlySpan<char> prefix, ReadOnlySpan<char> text) =>
        text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
}
