using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Mobiles;

namespace RotMud.Server.Loop;

/// <summary>
/// Runs <c>mobile_update</c> once per <c>PULSE_MOBILE</c>: scavenging and wandering.
/// </summary>
/// <remarks>
/// <para>
/// The decisions come from <see cref="MobileUpdate"/> in the domain, but the movement goes
/// through <see cref="MovementCommands.Move"/>, the same <c>move_char</c> port a player uses,
/// so a wandering mobile produces the same departure and arrival lines a player does.
/// </para>
/// <para>
/// Iteration copies the character list first: a mobile that moves changes rooms but never
/// joins or leaves the world list, and the copy keeps that assumption explicit.
/// </para>
/// </remarks>
public sealed class MobileUpdateHandler : IPulseHandler
{
    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly Random _random;

    /// <summary>Creates the handler.</summary>
    /// <param name="world">World whose mobiles are updated.</param>
    /// <param name="sink">Output path used for the room echoes.</param>
    /// <param name="random">Gameplay generator; production passes <see cref="Random.Shared"/>.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public MobileUpdateHandler(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);

        _world = world;
        _sink = sink;
        _random = random;
    }

    /// <inheritdoc />
    public PulsePhase Phase => PulsePhase.Mobile;

    /// <inheritdoc />
    public void Execute()
    {
        // Snapshot the list: moving a mobile rewrites room member lists, not this one, but a
        // copy keeps a future reset or extraction from invalidating the walk.
        Character[] characters = [.. _world.Characters];

        foreach (Character mobile in characters)
        {
            if (!MobileUpdate.IsActive(mobile))
            {
                continue;
            }

            CommandContext context = new(mobile, _world, _sink);

            if (MobileUpdate.ChooseScavengeTarget(mobile, _random) is GameObject loot)
            {
                mobile.AddCarried(loot);
                Act.Write(context, "$n gets $p.", ActTarget.ToRoom, null, loot);
            }

            int door = MobileUpdate.ChooseWanderDoor(mobile, _random);

            if (door >= 0)
            {
                MovementCommands.Move(context, door, quiet: true);
            }
        }
    }
}
