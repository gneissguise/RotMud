using RotMud.Commands.World;

namespace RotMud.Server.Net.Routing;

/// <summary>
/// Wakes an idle character before any other play stage sees the line.
/// </summary>
/// <remarks>
/// <c>read_from_buffer</c> calls <c>stop_idling</c> on every input line, page and password
/// prompts included, which is what makes one keystroke enough to be brought back out of the void.
/// The stage never consumes: it only changes the character's position and room.
/// </remarks>
public sealed class IdleWakeStage : ICommandRouterStage
{
    /// <inheritdoc/>
    public RouterStep Step(in CommandRoute route)
    {
        if (route.IsPlayingWithCharacter)
        {
            CharUpdate.StopIdling(route.Context, route.Context.Character);
        }

        return RouterStep.Continue;
    }
}
