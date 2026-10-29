using RotMud.Core.Domain;
using RotMud.Server.Net;
using RotMud.Server.Persistence;

namespace RotMud.Server.Loop;

/// <summary>
/// Snapshots every live player once per <c>PULSE_TICK</c>, the automatic save that
/// <c>do_save</c> tells players about.
/// </summary>
/// <remarks>
/// <para>
/// ROT saves any character whose played time has moved on since the last save,
/// checked on the tick. The port snapshots every player on the tick instead: the
/// snapshot is cheap, the write happens on the save worker, and a player who is
/// standing still is exactly the one most likely to be lost to a crash.
/// </para>
/// <para>
/// Only players are queued. A mobile has no stored row, so
/// <see cref="CharacterSaver.Save"/> refuses it before anything is allocated.
/// </para>
/// </remarks>
public sealed class AutosaveHandler : IPulseHandler
{
    private readonly MudWorld _world;
    private readonly CharacterSaver _saver;

    /// <summary>Creates the handler.</summary>
    /// <param name="world">World whose characters are snapshotted.</param>
    /// <param name="saver">Queue that receives the snapshots.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public AutosaveHandler(MudWorld world, CharacterSaver saver)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(saver);

        _world = world;
        _saver = saver;
    }

    /// <inheritdoc />
    public PulsePhase Phase => PulsePhase.Tick;

    /// <inheritdoc />
    public void Execute()
    {
        foreach (Character character in _world.Characters)
        {
            if (!character.IsNpc)
            {
                _saver.Save(character);
            }
        }
    }
}
