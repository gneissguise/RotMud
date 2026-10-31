// Ported from RoT 1.4 (ROT1_4Src/src/music.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Server.Loop;

/// <summary>
/// Runs <c>song_update</c> once per <c>PULSE_MUSIC</c>: one line of the loud channel's song, and
/// one line from every jukebox that is playing.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>PULSE_MUSIC</c> is six seconds, so one lyric line leaves the channel or the box every six
/// seconds and a song of forty lines takes four minutes. The first pulse of a song announces
/// the artist and title instead of a lyric, which is why the line cursor starts at minus one
/// rather than zero.
/// </para>
/// <para>
/// Two port choices. The loud channel writes to every non-mobile character in the world, since
/// the port keeps no descriptor list; the source walks connections instead, so a switched
/// immortal reads the channel on the body they are wearing. And a jukebox that has been picked
/// up is skipped rather than dereferenced: the source reads <c>obj-&gt;in_room-&gt;people</c>
/// without a null test, which only holds because every jukebox in the shipped areas is
/// furniture.
/// </para>
/// </remarks>
public sealed class MusicHandler : IPulseHandler
{
    /// <summary>Slot holding the song a jukebox is playing.</summary>
    private const int SongSlot = 1;

    /// <summary>Slot holding how far into the current song a jukebox has got.</summary>
    private const int LineSlot = 0;

    /// <summary>First of the four slots a jukebox queues songs in.</summary>
    private const int FirstQueueSlot = 1;

    /// <summary>Last of the four slots a jukebox queues songs in.</summary>
    private const int LastQueueSlot = 4;

    private readonly MudWorld _world;
    private readonly ICommandSink _sink;

    /// <summary>Creates the handler.</summary>
    /// <param name="world">World whose songs are played.</param>
    /// <param name="sink">Output path used for the channel and the room echoes.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public MusicHandler(MudWorld world, ICommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);

        _world = world;
        _sink = sink;
    }

    /// <inheritdoc />
    public PulsePhase Phase => PulsePhase.Music;

    /// <inheritdoc />
    public void Execute()
    {
        UpdateChannel();
        UpdateJukeboxes();
    }

    /// <summary>Advances the loud channel by one line, the first half of <c>song_update</c>.</summary>
    private void UpdateChannel()
    {
        SongChannel channel = _world.Channel;

        // A stale song index is the source's way of coping with a shorter song table than the
        // queue expects, and it clears the head rather than the whole queue.
        if (channel.Current >= SongLimits.MaxSongs)
        {
            channel.Current = -1;
        }

        if (channel.Current < 0)
        {
            return;
        }

        Song? song = _world.Songs[channel.Current];

        if (song is null)
        {
            channel.Current = -1;
            return;
        }

        if (channel.CurrentLine >= SongLimits.MaxLines || channel.CurrentLine >= song.Lines)
        {
            channel.Advance();
            return;
        }

        string message;

        if (channel.CurrentLine < 0)
        {
            message = $"Music: {{N{song.Group}, {song.Name}{{x";
            channel.CurrentLine = 0;
        }
        else
        {
            message = $"Music: '{{N{song.Lyrics[channel.CurrentLine]}{{x'";
            channel.CurrentLine++;
        }

        Broadcast(message);
    }

    /// <summary>Sends one channel line to every listening player.</summary>
    /// <param name="message">Line with ROT brace colour tokens.</param>
    private void Broadcast(ReadOnlySpan<char> message)
    {
        foreach (Character player in _world.Characters)
        {
            if (player.IsNpc
                || (player.Comm & CommFlags.NoMusic) != 0
                || (player.Comm & CommFlags.Quiet) != 0)
            {
                continue;
            }

            SendToCharacter.WriteLine(new CommandContext(player, _world, _sink), message);
        }
    }

    /// <summary>Advances every playing jukebox by one line, the second half of <c>song_update</c>.</summary>
    private void UpdateJukeboxes()
    {
        foreach (GameObject item in _world.GameObjects)
        {
            if (item.Prototype.ItemType != ItemTypes.Jukebox || item.Value[SongSlot] < 0)
            {
                continue;
            }

            if (item.Value[SongSlot] >= SongLimits.MaxSongs)
            {
                item.Value[SongSlot] = -1;
                continue;
            }

            Song? song = _world.Songs[item.Value[SongSlot]];

            if (song is null)
            {
                item.Value[SongSlot] = -1;
                continue;
            }

            Room? room = item.InRoom;

            if (room is null)
            {
                continue;
            }

            if (item.Value[LineSlot] < 0)
            {
                Speak(room, $"$p starts playing {{N{song.Group}, {song.Name}{{x.", item);
                item.Value[LineSlot] = 0;
                continue;
            }

            if (item.Value[LineSlot] >= SongLimits.MaxLines || item.Value[LineSlot] >= song.Lines)
            {
                item.Value[LineSlot] = -1;

                // The queue scrolls forward one place, which is how the box starts the next
                // song without anything needing to copy the queue down a slot by hand.
                for (int slot = FirstQueueSlot; slot < LastQueueSlot; slot++)
                {
                    item.Value[slot] = item.Value[slot + 1];
                }

                item.Value[LastQueueSlot] = -1;
                continue;
            }

            string lyric = song.Lyrics[item.Value[LineSlot]];
            item.Value[LineSlot]++;

            Speak(room, $"$p bops: '{{N{lyric}{{x'", item);
        }
    }

    /// <summary>
    /// Says a line about a jukebox to everyone in its room, the source's
    /// <c>act(buf, obj-&gt;in_room-&gt;people, obj, NULL, TO_ALL)</c>.
    /// </summary>
    /// <param name="room">Room holding the jukebox.</param>
    /// <param name="format">Format with <c>$p</c> for the jukebox.</param>
    /// <param name="jukebox">Jukebox being described.</param>
    /// <remarks>
    /// The source anchors the message on the first occupant and an empty room hears nothing,
    /// which is why the caller checks for one before building a context.
    /// </remarks>
    private void Speak(Room room, string format, GameObject jukebox)
    {
        if (room.People is not Character speaker)
        {
            return;
        }

        Act.Write(
            new CommandContext(speaker, _world, _sink),
            format,
            ActTarget.ToAll,
            null,
            jukebox);
    }
}
