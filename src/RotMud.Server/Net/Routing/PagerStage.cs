namespace RotMud.Server.Net.Routing;

/// <summary>Consumes a line while a paged listing is waiting for a key.</summary>
public sealed class PagerStage : ICommandRouterStage
{
    private readonly IPager _pager;

    /// <summary>Creates the stage.</summary>
    /// <param name="pager">Pager to step.</param>
    /// <exception cref="ArgumentNullException"><paramref name="pager"/> is null.</exception>
    public PagerStage(IPager pager)
    {
        ArgumentNullException.ThrowIfNull(pager);

        _pager = pager;
    }

    /// <inheritdoc/>
    public RouterStep Step(in CommandRoute route)
    {
        if (!route.IsPlayingWithCharacter || !_pager.Step(route.Session, route.Line))
        {
            return RouterStep.Continue;
        }

        route.Session.PromptPending = true;
        return RouterStep.Consumed;
    }
}
