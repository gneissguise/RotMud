using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Core.Dice;
using RotMud.Core.Domain;

namespace RotMud.Server.Loop;

/// <summary>
/// Runs <c>aggr_update</c> on every pulse, after the timed phases: an aggressive mobile
/// standing beside a player may start a fight.
/// </summary>
/// <remarks>
/// <para>
/// Not a phase. <c>update_handler</c> calls <c>aggr_update</c> after the whole phase block
/// (<c>rot14-src/src/update.c:1222</c>), so a plain <see cref="PulsePhase.Every"/> handler
/// is the exact equivalent: the loop sorts handlers by phase, and
/// <see cref="PulsePhase.Every"/> sorts last.
/// </para>
/// <para>
/// Four times a second is the source's cadence and it is deliberately quick, because the
/// one-in-two roll is what keeps the room quiet. Nothing is logged here, for the same reason
/// <see cref="CombatHandler"/> logs nothing: an aggression already announces itself.
/// </para>
/// </remarks>
public sealed class AggressionHandler : IPulseHandler
{
    private readonly Fight _fight;

    /// <summary>Creates the handler.</summary>
    /// <param name="world">World whose mobiles are scanned.</param>
    /// <param name="sink">Output path used for every combat message.</param>
    /// <param name="random">Gameplay generator; production passes <see cref="GameplayRandom.Shared"/>.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public AggressionHandler(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);

        _fight = new Fight(world, sink, random);
    }

    /// <inheritdoc />
    public PulsePhase Phase => PulsePhase.Every;

    /// <inheritdoc />
    public void Execute() => _fight.AggressionUpdate();
}
