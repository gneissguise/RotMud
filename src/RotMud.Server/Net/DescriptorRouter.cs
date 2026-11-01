namespace RotMud.Server.Net;

/// <summary>
/// Routes one dispatched command to the login flow, the pager, the credential exchange, or
/// the command executor, based on the descriptor's state.
/// </summary>
/// <remarks>
/// <para>
/// This is the delegate passed to <see cref="Loop.GameLoop"/> as its dispatcher. It runs on
/// the pulse thread, so it may touch characters and staging buffers.
/// </para>
/// <para>
/// The three interceptors run in the order <c>read_from_buffer</c> applies them: a waiting
/// page, then the masked password prompts, then the command table. The first two consume the
/// line, which is why nothing typed reaches the interpreter while a page or a password prompt
/// is outstanding.
/// </para>
/// </remarks>
public sealed class DescriptorRouter
{
    private readonly SessionRegistry _sessions;
    private readonly LoginFlow _login;
    private readonly Pager _pager;
    private readonly PasswordFlow _passwords;
    private readonly ICommandExecutor _executor;

    /// <summary>Creates the router.</summary>
    /// <param name="sessions">Session lookup keyed by connection.</param>
    /// <param name="login">Login state machine.</param>
    /// <param name="pager">Listing pager.</param>
    /// <param name="passwords">Masked credential exchange.</param>
    /// <param name="executor">Command executor used once a character is in play.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public DescriptorRouter(
        SessionRegistry sessions,
        LoginFlow login,
        Pager pager,
        PasswordFlow passwords,
        ICommandExecutor executor)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(login);
        ArgumentNullException.ThrowIfNull(pager);
        ArgumentNullException.ThrowIfNull(passwords);
        ArgumentNullException.ThrowIfNull(executor);

        _sessions = sessions;
        _login = login;
        _pager = pager;
        _passwords = passwords;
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
            if (_pager.Step(session, line) || _passwords.Handle(session, line))
            {
                session.PromptPending = true;
                return;
            }

            _executor.Execute(session, line);
            session.PromptPending = true;
            return;
        }

        _login.Handle(session, line);
    }
}
