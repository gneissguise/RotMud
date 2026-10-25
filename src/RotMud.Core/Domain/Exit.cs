using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// A live exit. Wraps one <see cref="DoorData"/> from the area file and holds the
/// resolved target room plus the mutable door state.
/// </summary>
/// <remarks>
/// <c>load_rooms</c> sets both <c>exit_info</c> (current state) and
/// <c>rs_flags</c> (state restored by area resets) to the same value, and
/// <c>'D'</c> resets update both (<c>db.c:1111-1124</c>). The port keeps the
/// prototype's <see cref="DoorData.ExitInfo"/> as the reset baseline and lets
/// <see cref="Flags"/> drift as doors are opened, closed, and locked.
/// </remarks>
public sealed class Exit
{
    /// <summary>Creates an exit from its prototype.</summary>
    /// <param name="prototype">Door prototype to wrap.</param>
    /// <exception cref="ArgumentNullException"><paramref name="prototype"/> is null.</exception>
    public Exit(DoorData prototype)
    {
        ArgumentNullException.ThrowIfNull(prototype);

        Prototype = prototype;
        Flags = prototype.ExitInfo;
    }

    /// <summary>Door prototype data from the area file.</summary>
    public DoorData Prototype { get; }

    /// <summary>Direction index, from 0 to 11, matching the <c>exit[]</c> slot.</summary>
    public int Direction => Prototype.Direction;

    /// <summary>Current door state.</summary>
    public ExitFlags Flags { get; set; }

    /// <summary>Door state restored by an area reset, the C <c>rs_flags</c> baseline.</summary>
    public ExitFlags ResetFlags => Prototype.ExitInfo;

    /// <summary>Resolved destination, or null when the target vnum does not exist.</summary>
    public Room? ToRoom { get; set; }

    /// <summary>Vnum of the key that unlocks this door, or 0.</summary>
    public int Key => Prototype.Key;

    /// <summary>Whether the exit is a door rather than an open passage.</summary>
    public bool IsDoor => (Flags & ExitFlags.IsDoor) != 0;
}
