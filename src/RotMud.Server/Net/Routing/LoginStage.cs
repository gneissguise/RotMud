namespace RotMud.Server.Net.Routing;

/// <summary>Hands a line to the login state machine before play begins.</summary>
public sealed class LoginStage : ICommandRouterStage
{
    private readonly ILoginGate _login;

    /// <summary>Creates the stage.</summary>
    /// <param name="login">Login state machine.</param>
    /// <exception cref="ArgumentNullException"><paramref name="login"/> is null.</exception>
    public LoginStage(ILoginGate login)
    {
        ArgumentNullException.ThrowIfNull(login);

        _login = login;
    }

    /// <inheritdoc/>
    public RouterStep Step(in CommandRoute route)
    {
        if (route.IsPlaying)
        {
            return RouterStep.Continue;
        }

        _login.Handle(route.Session, route.Line);
        return RouterStep.Consumed;
    }
}
