namespace RotMud.Server.Net.Routing;

/// <summary>Runs a line through the command table once a character is in play.</summary>
public sealed class PlayStage : ICommandRouterStage
{
    private readonly ICommandExecutor _executor;

    /// <summary>Creates the stage.</summary>
    /// <param name="executor">Executor that runs the command.</param>
    /// <exception cref="ArgumentNullException"><paramref name="executor"/> is null.</exception>
    public PlayStage(ICommandExecutor executor)
    {
        ArgumentNullException.ThrowIfNull(executor);

        _executor = executor;
    }

    /// <inheritdoc/>
    public RouterStep Step(in CommandRoute route)
    {
        if (!route.IsPlayingWithCharacter)
        {
            return RouterStep.Continue;
        }

        _executor.Execute(route.Context, route.Line);
        route.Session.PromptPending = true;
        return RouterStep.Consumed;
    }
}
