namespace RotMud.Server.Net.Routing;

/// <summary>Consumes a line while a masked password prompt is outstanding.</summary>
public sealed class PasswordStage : ICommandRouterStage
{
    private readonly IPasswordGate _passwords;

    /// <summary>Creates the stage.</summary>
    /// <param name="passwords">Credential exchange to hand the line to.</param>
    /// <exception cref="ArgumentNullException"><paramref name="passwords"/> is null.</exception>
    public PasswordStage(IPasswordGate passwords)
    {
        ArgumentNullException.ThrowIfNull(passwords);

        _passwords = passwords;
    }

    /// <inheritdoc/>
    public RouterStep Step(in CommandRoute route)
    {
        if (!route.IsPlayingWithCharacter || !_passwords.Handle(route.Session, route.Line))
        {
            return RouterStep.Continue;
        }

        route.Session.PromptPending = true;
        return RouterStep.Consumed;
    }
}
