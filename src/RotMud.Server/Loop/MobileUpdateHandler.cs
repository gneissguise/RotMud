using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Specials;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Mobiles;

namespace RotMud.Server.Loop;

/// <summary>
/// Runs <c>mobile_update</c> once per <c>PULSE_MOBILE</c>: the special procedure, the shopkeeper's
/// pocket money, then scavenging and wandering.
/// </summary>
/// <remarks>
/// <para>
/// The decisions come from <see cref="MobileUpdate"/> in the domain, but the movement goes
/// through <see cref="MovementCommands.Move"/>, the same <c>move_char</c> port a player uses,
/// so a wandering mobile produces the same departure and arrival lines a player does.
/// </para>
/// <para>
/// The order is the source's, and the special procedure sits in the middle of it: a mobile
/// that answers its procedure with true is done for the pulse, which is what keeps a dragon in
/// the fight instead of walking out of it, and a mobile that is asleep or sitting reaches its
/// procedure and its purse but never its wander roll.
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
    private readonly Fight _fight;

    /// <summary>Creates the handler.</summary>
    /// <param name="world">World whose mobiles are updated.</param>
    /// <param name="sink">Output path used for the room echoes.</param>
    /// <param name="random">Gameplay generator; production passes <see cref="GameplayRandom.Shared"/>.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public MobileUpdateHandler(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);

        _world = world;
        _sink = sink;
        _random = random;
        _fight = new Fight(world, sink, random);
    }

    /// <inheritdoc />
    public PulsePhase Phase => PulsePhase.Mobile;

    /// <inheritdoc />
    public void Execute()
    {
        // Snapshot the list: moving a mobile rewrites room member lists, not this one, but a
        // copy keeps a future reset or extraction from invalidating the walk.
        using EntitySnapshot<Character> characters = new(_world.Characters);

        foreach (Character mobile in characters.Span)
        {
            if (!MobileUpdate.IsDue(mobile))
            {
                continue;
            }

            CommandContext context = new(mobile, _world, _sink);

            if (SpecProcs.Run(new SpecContext(_world, mobile, _sink, _random, _fight)))
            {
                continue;
            }

            // The purse is topped up before the standing test, so a keeper sitting behind a
            // counter still gets his money.
            MobileUpdate.TopUpPurse(mobile, _world, _random);

            if (!MobileUpdate.IsActive(mobile))
            {
                continue;
            }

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
