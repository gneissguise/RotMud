using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.World;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Resets;

namespace RotMud.Server.Loop;

/// <summary>
/// Ages every area once per <c>PULSE_AREA</c> and repopulates the ones that are due, the
/// <c>area_update</c> port.
/// </summary>
/// <remarks>
/// <para>
/// This is what puts mobiles and objects into the world for the first time: the world loads
/// prototypes, and a reset turns them into instances. Everything runs on the pulse thread,
/// so a reset never races a command.
/// </para>
/// <para>
/// The scheduler fires every phase on the first pulse and a loaded area starts at age 15, so
/// the first execution after boot is the one that populates the world. Its size is logged
/// once, because that number is the quickest way to see whether the corpus resets loaded.
/// </para>
/// <para>
/// Gameplay randomness is injected, like dice and level gains, so a test can drive the age
/// ladder without hunting for a seed. Production registers <see cref="GameplayRandom.Shared"/>.
/// </para>
/// <para>
/// The first execution also runs the boot half of <c>randomize_entrances</c>, because
/// <c>boot_db</c> calls it straight after its own <c>area_update</c>: the chain is seeded and the
/// clan gate pairs are hung once the rooms exist. It passes no sink, since nobody is connected
/// yet.
/// </para>
/// </remarks>
public sealed class AreaResetHandler : IPulseHandler
{
    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly ILogger<AreaResetHandler> _logger;
    private readonly Random _random;
    private bool _reported;

    /// <summary>Creates the handler.</summary>
    /// <param name="world">World whose areas are updated.</param>
    /// <param name="sink">Text sink the reset announcements go through.</param>
    /// <param name="logger">Logger for the one-off population line.</param>
    /// <param name="random">Gameplay generator; production passes <see cref="GameplayRandom.Shared"/>.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public AreaResetHandler(MudWorld world, ICommandSink sink, ILogger<AreaResetHandler> logger, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(random);

        _world = world;
        _sink = sink;
        _logger = logger;
        _random = random;
    }

    /// <inheritdoc />
    public PulsePhase Phase => PulsePhase.Area;

    /// <inheritdoc />
    public void Execute()
    {
        int resets = AreaUpdate.Tick(_world, _random, Announce);

        if (_reported || resets == 0)
        {
            return;
        }

        _reported = true;

        Entrances.Randomize(_world, 0, _random);

        _logger.LogInformation(
            "Reset {Areas} areas: {Mobiles} mobiles and {Objects} objects are alive.",
            resets,
            _world.Characters.Count,
            _world.GameObjects.Count);
    }

    /// <summary>
    /// Sends the source's <c>&lt;name&gt; has just been reset.</c> line on the resets channel.
    /// </summary>
    /// <param name="area">Area that was just repopulated.</param>
    private void Announce(Area area) =>
        WiznetBroadcast.Send(
            _world,
            _sink,
            area.Name + " has just been reset.",
            source: null,
            WiznetFlags.Resets,
            WiznetFlags.None,
            0);
}
