namespace RotMud.Core.Domain;

/// <summary>
/// The pulse schedule of the original engine. Values come from
/// <c>PULSE_PER_SECOND</c> and its multiples in <c>rot14-src/src/merc.h</c>.
/// </summary>
/// <remarks>
/// One pulse is 250 ms, so <see cref="PulseViolence"/> is 3 s,
/// <see cref="PulseMobile"/> is 4 s, <see cref="PulseMusic"/> is 6 s,
/// <see cref="PulseTick"/> is 60 s, and <see cref="PulseArea"/> is 120 s.
/// </remarks>
public static class PulseConstants
{
    /// <summary>Pulses per real second, from <c>PULSE_PER_SECOND</c>.</summary>
    public const int PulsesPerSecond = 4;

    /// <summary>Wall-clock length of one pulse in milliseconds.</summary>
    public const int PulseMilliseconds = 1000 / PulsesPerSecond;

    /// <summary>Combat round length, from <c>PULSE_VIOLENCE</c>.</summary>
    public const int PulseViolence = 3 * PulsesPerSecond;

    /// <summary>Mobile wander and trigger interval, from <c>PULSE_MOBILE</c>.</summary>
    public const int PulseMobile = 4 * PulsesPerSecond;

    /// <summary>Song interval, from <c>PULSE_MUSIC</c>.</summary>
    public const int PulseMusic = 6 * PulsesPerSecond;

    /// <summary>Regeneration, weather, and object decay interval, from <c>PULSE_TICK</c>.</summary>
    public const int PulseTick = 60 * PulsesPerSecond;

    /// <summary>Area repop interval, from <c>PULSE_AREA</c>.</summary>
    public const int PulseArea = 120 * PulsesPerSecond;
}

/// <summary>The timed phases <c>update_handler</c> can run on a single pulse.</summary>
[Flags]
public enum PulseDue : byte
{
    /// <summary>No timed phase is due; only the per-pulse work runs.</summary>
    None = 0,

    /// <summary><c>area_update</c> is due.</summary>
    Area = 1 << 0,

    /// <summary><c>song_update</c> is due.</summary>
    Music = 1 << 1,

    /// <summary><c>mobile_update</c> is due.</summary>
    Mobile = 1 << 2,

    /// <summary><c>violence_update</c> is due.</summary>
    Violence = 1 << 3,

    /// <summary><c>char_update</c>, <c>obj_update</c>, and friends are due.</summary>
    Tick = 1 << 4,

    /// <summary>Every timed phase is due.</summary>
    All = Area | Music | Mobile | Violence | Tick,
}

/// <summary>The timed phases in <c>update_handler</c> order.</summary>
public enum PulsePhase
{
    /// <summary>Area repop, the first phase in <c>update_handler</c>.</summary>
    Area = 0,

    /// <summary>Songs, second in <c>update_handler</c>.</summary>
    Music = 1,

    /// <summary>Mobile wandering, third in <c>update_handler</c>.</summary>
    Mobile = 2,

    /// <summary>Combat rounds, fourth in <c>update_handler</c>.</summary>
    Violence = 3,

    /// <summary>Regeneration and decay, fifth in <c>update_handler</c>.</summary>
    Tick = 4,

    /// <summary>
    /// Work that runs on every pulse after the timed phases, matching
    /// <c>aggr_update</c> and <c>tail_chain</c>.
    /// </summary>
    Every = 5,
}
