namespace RotMud.Server.Net;

/// <summary>
/// Routes one dispatched command to either the login flow or the command
/// executor, based on the descriptor's state.
/// </summary>
/// <remarks>
/// This is the delegate passed to <see cref="Loop.GameLoop"/> as its dispatcher.
/// It runs on the pulse thread, so it may touch characters and staging buffers.
/// </remarks>
public sealed class DescriptorRouter
{
    private readonly SessionRegistry _sessions;
    private readonly LoginFlow _login;
    private readonly ICommandExecutor _executor;

    /// <summary>Creates the router.</summary>
    /// <param name="sessions">Session lookup keyed by connection.</param>
    /// <param name="login">Login state machine.</param>
    /// <param name="executor">Command executor used once a character is in play.</param>
    public DescriptorRouter(SessionRegistry sessions, LoginFlow login, ICommandExecutor executor)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(login);
        ArgumentNullException.ThrowIfNull(executor);

        _sessions = sessions;
        _login = login;
        _executor = executor;
    }

    /// <summary>Dispatches one command line.</summary>
    /// <param name="channel">Connection the line arrived on.</param>
    /// <param name="command">Canonical command text.</param>
    public void Dispatch(ConnectionChannel channel, string command)
    {
        ArgumentNullException.ThrowIfNull(channel);

        if (!_sessions.TryGet(channel, out DescriptorData session))
        {
            return;
        }

        session.CommandSinceLastOutput = true;
        ReadOnlySpan<char> line = command.AsSpan();

        if (session.State == ConnectionState.Playing)
        {
            _executor.Execute(session, line);
            session.PromptPending = true;
            return;
        }

        _login.Handle(session, line);
    }
}
