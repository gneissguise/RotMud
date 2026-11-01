using RotMud.Commands.Interp;
using RotMud.Commands.World;
using RotMud.Core.Domain;

namespace RotMud.Server.Loop;

/// <summary>
/// Runs the tick once per <c>PULSE_TICK</c>: <c>weather_update</c>, then <c>char_update</c> for
/// every character, then <c>obj_update</c> for every object, then the chain.
/// </summary>
/// <remarks>
/// One tick is sixty seconds, which is the game's hour and therefore the unit an affect's
/// duration, a torch's life, an appetite, and an object's decay timer are all written in. The
/// three halves stay in one handler so the source's ordering holds: the clock moves first, so a
/// sunrise is announced before the characters it wakes are updated.
/// </remarks>
public sealed class TickHandler : IPulseHandler
{
    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly Random _random;

    /// <summary>Creates the handler.</summary>
    /// <param name="world">World whose characters and objects are updated.</param>
    /// <param name="sink">Output path used for regeneration, wear-off, and decay lines.</param>
    /// <param name="random">Gameplay generator; production passes <see cref="Random.Shared"/>.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public TickHandler(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);

        _world = world;
        _sink = sink;
        _random = random;
    }

    /// <inheritdoc />
    public PulsePhase Phase => PulsePhase.Tick;

    /// <inheritdoc />
    public void Execute()
    {
        WeatherUpdate.Tick(_world, _sink, _random);
        CharUpdate.Tick(_world, _sink, _random);
        ObjUpdate.Tick(_world, _sink, _random);

        // The chain drifts once an hour and gives up half the time, so a player standing in it
        // feels a move roughly every other tick.
        Entrances.Randomize(_world, Entrances.ChainRoomVnum, _random, _sink);
    }
}
