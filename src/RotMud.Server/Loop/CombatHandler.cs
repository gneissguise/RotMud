using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Core.Dice;
using RotMud.Core.Domain;

namespace RotMud.Server.Loop;

/// <summary>
/// Runs <c>violence_update</c> once per <c>PULSE_VIOLENCE</c>: one round of blows for every
/// character that is fighting.
/// </summary>
/// <remarks>
/// <para>
/// Three seconds per round, which is the source's cadence: <c>PULSE_VIOLENCE</c> is twelve
/// pulses of a quarter second. The engine itself lives in the command layer because a blow
/// is mostly message, and this handler only supplies the loop, the sink, and the generator.
/// </para>
/// <para>
/// Nothing is logged here. A death already announces itself to the room, and a per-round log
/// line would drown the log on a busy server.
/// </para>
/// </remarks>
public sealed class CombatHandler : IPulseHandler
{
    private readonly Fight _fight;

    /// <summary>Creates the handler.</summary>
    /// <param name="world">World whose fights are advanced.</param>
    /// <param name="sink">Output path used for every combat message.</param>
    /// <param name="random">Gameplay generator; production passes <see cref="GameplayRandom.Shared"/>.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public CombatHandler(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);

        _fight = new Fight(world, sink, random);
    }

    /// <inheritdoc />
    public PulsePhase Phase => PulsePhase.Violence;

    /// <inheritdoc />
    public void Execute() => _fight.ViolenceUpdate();
}
