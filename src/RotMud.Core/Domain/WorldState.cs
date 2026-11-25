using RotMud.Core.Dice;
using RotMud.Core.Domain.Notes;

namespace RotMud.Core.Domain;

// The ambient simulation state: the game clock, weather, mayor route, songs, host clock,
// quest flags, and the note boards. One instance per world, never per process.
public sealed partial class MudWorld
{
    /// <summary>
    /// Outdoor light phase, matching <c>weather_info.sunlight</c>. The clock phase writes it,
    /// and darkness, area resets, and the login greeting read it.
    /// </summary>
    public Sunlight Sunlight
    {
        get => Weather.Sunlight;
        set => Weather.Sunlight = value;
    }

    /// <summary>The game clock, the <c>time_info</c> the tick advances one hour at a time.</summary>
    public WorldTime Time { get; } = new();

    /// <summary>Pressure, sky, and sun phase, the <c>weather_info</c> the tick walks.</summary>
    public Weather Weather { get; } = new();

    /// <summary>
    /// The mayor's walking state, the <c>spec_mayor</c> file-scope statics.
    /// </summary>
    /// <remarks>
    /// The C keeps the route, the position on it, and the moving flag in <c>static</c>
    /// variables, so every mayor in the world shares one walk. The port keeps that sharing on
    /// the world rather than in a static field, so a test gets a fresh mayor with a fresh
    /// world and two servers in one process cannot tread on each other.
    /// </remarks>
    public MayorRoute Mayor { get; } = new();

    /// <summary>
    /// The loaded song list, the <c>song_table</c> global <c>load_songs</c> fills and <c>play</c>
    /// reads.
    /// </summary>
    /// <remarks>
    /// Settable because the songs are loaded during boot, after the world exists. A world that
    /// never loads a song file keeps the empty book, and <c>play</c> then reports that nothing
    /// is available, which is what the source does with an unreadable <c>music.txt</c>.
    /// </remarks>
    public SongBook Songs { get; set; } = SongBook.Empty;

    /// <summary>
    /// The loud channel's song queue, the <c>channel_songs</c> global.
    /// </summary>
    /// <remarks>
    /// One per world rather than one per process, so a test gets a fresh channel with a fresh
    /// world and the queue cannot leak between worlds in one process.
    /// </remarks>
    public SongChannel Channel { get; } = new();

    /// <summary>
    /// Clock the display commands read for their wall-clock lines, such as the system time
    /// <c>time</c> reports, and the one the player clock takes its stamps from.
    /// </summary>
    /// <remarks>
    /// The game's own clock is <see cref="WorldTime"/> and does not read this: a real minute is a
    /// game hour whatever the host says. Nothing else in the simulation may read it.
    /// </remarks>
    public TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>
    /// The clock as Unix epoch seconds, the port's stand-in for the source's
    /// <c>current_time</c> global.
    /// </summary>
    /// <remarks>
    /// Every reader of played time and board stamps wants seconds since the epoch, and
    /// <c>GET_AGE</c>, <c>advance_level</c>, and <c>fwrite_char</c> all take them from
    /// <c>current_time</c> the same way.
    /// </remarks>
    public long NowSeconds => Clock.GetUtcNow().ToUnixTimeSeconds();

    /// <summary>
    /// When the server started, the <c>str_boot_time</c> that <c>time</c> reports. The default
    /// is the Unix epoch, which is what a test world without a server reports.
    /// </summary>
    public DateTimeOffset BootTime { get; set; } = DateTimeOffset.UnixEpoch;

    /// <summary>
    /// Whether an <c>act</c> line may start a MobProg, the <c>MOBtrigger</c> global from
    /// <c>mob_cmds.c</c>.
    /// </summary>
    /// <remarks>
    /// <c>do_mpasound</c> clears it around its six echoes so an echo cannot fire the neighbouring
    /// room's <c>act</c> trigger. It lives on the world rather than in a process static so two
    /// worlds in one process do not share it; on the pulse thread the two behave the same way.
    /// </remarks>
    public bool MobTriggerEnabled { get; set; } = true;

    /// <summary>
    /// The gameplay generator this world rolls from, which a command context without one of its own
    /// falls back to.
    /// </summary>
    /// <remarks>
    /// Gameplay dice are not a secret, so the default is the shared generator the whole simulation
    /// may use. It lives on the world for the same reason <see cref="MobTriggerEnabled"/> does: two
    /// worlds in one process must not share state, and a test that seeds this one gets determinism
    /// without threading a generator through every call it makes. Nothing here ever produces
    /// secret material; that is <c>RandomNumberGenerator</c>'s job.
    /// </remarks>
    public Random Generator { get; set; } = GameplayRandom.Shared;

    /// <summary>
    /// Whether a global quest is running, the <c>global_quest</c> flag the <c>quest</c> command
    /// sets and clears.
    /// </summary>
    public bool GlobalQuest { get; set; }

    /// <summary>
    /// Highest simultaneous player count seen since startup, the
    /// <c>max_on</c> figure the <c>who</c> list reports.
    /// </summary>
    /// <remarks>
    /// ROT resets this when the host clock passes noon, which <c>do_who</c> reads with
    /// <c>localtime</c> rather than from <c>time_info</c>. The port keeps the peak until a
    /// restart instead of reading the wall clock for it.
    /// </remarks>
    public int PeakPlayers { get; set; }

    /// <summary>
    /// Whether the host clock was last seen in the afternoon, the <c>is_pm</c> static from
    /// <c>act_info.c</c>.
    /// </summary>
    /// <remarks>
    /// <c>count</c> sets it every time it runs and reads it to find the one moment the clock
    /// crosses noon, which is when the peak counter rolls over. ROT keeps it in a file static; the
    /// port keeps it on the world so a test can put it in either state.
    /// </remarks>
    public bool IsPm { get; set; }

    /// <summary>
    /// The room the drifting chain currently hangs over, the <c>chain</c> global from <c>db.c</c>.
    /// </summary>
    /// <remarks>
    /// <c>randomize_entrances</c> moves it every tick and <c>do_look</c> reads it to describe the
    /// chain in the room the player is standing in. It starts at the chain's own vnum, which is
    /// what a world that never ran the routine reports.
    /// </remarks>
    public int ChainRoom { get; set; } = 3120;

    /// <summary>
    /// The six note boards, matching the source's six note list globals.
    /// </summary>
    public NoteBook Boards { get; } = new();

    /// <summary>
    /// The immortal roster the <c>wizlist</c> banner prints, the <c>wiz_list</c> global.
    /// </summary>
    public WizList Wizards { get; } = new();

    /// <summary>
    /// Whether every command is written to the server log, the <c>fLogAll</c> switch that
    /// <c>log all</c> toggles.
    /// </summary>
    /// <remarks>
    /// The interpreter reads it for every line, which is why it lives on the world rather than
    /// on a staff character: it is one global in the source too.
    /// </remarks>
    public bool LogAllCommands { get; set; }
}
