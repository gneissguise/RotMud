using System.Buffers;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;
using RotMud.Server.Net.Routing;
using RotMud.Server.Security;

namespace RotMud.Server.Net;

/// <summary>
/// The port of <c>nanny</c> (<c>rot14-src/src/comm.c:1966</c>), limited to the
/// states Phase 3 needs: <see cref="ConnectionState.GetName"/>,
/// <see cref="ConnectionState.GetOldPassword"/>, and
/// <see cref="ConnectionState.Playing"/>.
/// </summary>
/// <remarks>
/// <para>
/// Everything here runs on the pulse thread. The greeting is queued as an action
/// when the socket is accepted, so the banner and the state message are built
/// with the same staging buffer the pulse flush uses.
/// </para>
/// <para>
/// Passwords never become strings. They are copied into a pooled character
/// buffer, handed to <see cref="ILoginAuthenticator"/> as a
/// <see cref="ReadOnlyMemory{T}"/>, cleared, and returned to the pool. Nothing
/// about a rejected attempt is logged.
/// </para>
/// <para>
/// The name probe runs before the password so a new name can ask for the source's
/// <c>Did I get that right</c> confirmation. That reveals whether a name exists, exactly as
/// <c>nanny</c> does at <c>CON_GET_NAME</c>; a rejected password still produces one message
/// for both a missing account and a wrong password.
/// </para>
/// </remarks>
public sealed partial class LoginFlow : ILoginGate
{
    /// <summary>Longest accepted player name, from <c>check_parse_name</c>.</summary>
    public const int MaxNameLength = NameRules.MaximumLength;

    /// <summary>Prompt shown while collecting a name.</summary>
    public const string NamePrompt = "What name do you wish to use? ";

    /// <summary>Prompt shown while collecting a password.</summary>
    public const string PasswordPrompt = "Password: ";

    /// <summary>Shown when a name is rejected, before the name prompt is repeated.</summary>
    public const string IllegalNameMessage = "Illegal name, try another.";

    /// <summary>
    /// The five lines <c>nanny</c> prints when <c>check_parse_name</c> refuses a name
    /// (<c>comm.c:2004-2008</c>), in the source's own wording.
    /// </summary>
    /// <remarks>
    /// One block answers every rule, because the source writes the same block for all of them, and
    /// the block explains the mobile rule to a player whose name a mobile already owns.
    /// </remarks>
    public static IReadOnlyList<string> IllegalNameLines { get; } =
    [
        IllegalNameMessage,
        "(If you've used this name here before, and are no",
        " longer able to, it may be because we've added a",
        " new mobile that uses the same name. Log in with",
        " a new name, and let an IMM know, and we will fix it.)",
    ];

    /// <summary>
    /// Shown when a name is reserved, before the name prompt is repeated.
    /// </summary>
    /// <remarks>
    /// ROT 1.4's own reserved list lives in <see cref="NameRules"/>, which is the
    /// <c>check_parse_name</c> port. This check is the port's own addition: the development account's
    /// name, which the source has no equivalent for and which no player may take.
    /// </remarks>
    public const string ReservedNameMessage = "That name is reserved.";

    /// <summary>
    /// Whether a name belongs to the development account and may not be taken by a player.
    /// </summary>
    /// <param name="name">Name as typed.</param>
    /// <returns>True for <see cref="DevelopmentAdmin.Name"/>, in any letter case.</returns>
    /// <remarks>
    /// The comparison is exact rather than a prefix, so <c>adminx</c> is still an ordinary name
    /// while <c>Admin</c> and <c>aDmIn</c> are not.
    /// </remarks>
    public static bool IsReservedName(ReadOnlySpan<char> name) =>
        name.Equals(DevelopmentAdmin.Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Shortest accepted password, matching the <c>strlen(argument) &lt; 5</c> check in <c>nanny</c>.</summary>
    public const int MinPasswordLength = 5;

    /// <summary>Prompt for the first password a new character supplies.</summary>
    public const string NewPasswordPrompt = "Password: ";

    /// <summary>Prompt asking the player to retype the new password.</summary>
    public const string ConfirmPasswordPrompt = "Please retype password: ";

    /// <summary>Shown when the name being logged in is already attached to a session.</summary>
    public const string AlreadyPlayingMessage = "That character is already playing.";

    /// <summary>The <c>CON_BREAK_CONNECT</c> question, which has no trailing space in the source.</summary>
    public const string TakeOverPrompt = "Do you wish to connect anyway (Y/N)?";

    /// <summary>
    /// Shown when the stored document is a shape this build cannot read. The row is left as it
    /// is, so the character survives a downgrade.
    /// </summary>
    public const string IncompatibleCharacterMessage =
        "That character was saved by a newer version of this server and cannot be loaded here. Nothing about it has been changed.";

    private readonly MudWorld _world;
    private readonly ILoginAuthenticator _authenticator;
    private readonly ICharacterRegistrar _registrar;
    private readonly IPasswordHasher _hasher;
    private readonly TimeProvider _clock;
    private readonly PromptWriter _writer;
    private readonly LoginOptions _options;
    private readonly SessionRegistry _sessions;
    private readonly ICommandExecutor _executor;
    private readonly ICommandSink _sink;
    private readonly BanStore _bans;
    private readonly IServerControl _control;
    private readonly ArrayPool<char> _passwordPool;

    /// <summary>Creates the flow.</summary>
    /// <param name="world">World that actions are posted to.</param>
    /// <param name="authenticator">Credential verifier.</param>
    /// <param name="registrar">Creates the row for a finished character.</param>
    /// <param name="hasher">Password hasher used during creation.</param>
    /// <param name="clock">Clock used for the creation document timestamp.</param>
    /// <param name="writer">Output writer.</param>
    /// <param name="options">Login tunables.</param>
    /// <param name="sessions">Session index, bound once the character is attached.</param>
    /// <param name="executor">Command executor used for the arrival look.</param>
    /// <param name="sink">
    /// Text sink, used for the arrival announcement that reaches every other player.
    /// </param>
    /// <param name="bans">Ban list, consulted at the door and again once a name is loaded.</param>
    /// <param name="control">Host switches, for the <c>wizlock</c> and <c>newlock</c> checks.</param>
    /// <param name="passwordPool">
    /// Pool the password lines are rented from, or null for <see cref="ArrayPool{T}.Shared"/>. The
    /// seam exists so a test can count returns: one cancelled step must return one buffer.
    /// </param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public LoginFlow(
        MudWorld world,
        ILoginAuthenticator authenticator,
        ICharacterRegistrar registrar,
        IPasswordHasher hasher,
        TimeProvider clock,
        PromptWriter writer,
        LoginOptions options,
        SessionRegistry sessions,
        ICommandExecutor executor,
        ICommandSink sink,
        BanStore bans,
        IServerControl control,
        ArrayPool<char>? passwordPool = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(authenticator);
        ArgumentNullException.ThrowIfNull(registrar);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(bans);
        ArgumentNullException.ThrowIfNull(control);

        _world = world;
        _authenticator = authenticator;
        _registrar = registrar;
        _hasher = hasher;
        _clock = clock;
        _writer = writer;
        _options = options;
        _sessions = sessions;
        _executor = executor;
        _sink = sink;
        _bans = bans;
        _control = control;
        _passwordPool = passwordPool ?? ArrayPool<char>.Shared;
    }

    /// <summary>Greets a freshly accepted connection. Pulse thread only.</summary>
    /// <param name="session">New session.</param>
    public void Begin(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);

        _writer.WriteControl(session, static staging => ControlMessageWriter.WriteHello(staging));
        _writer.WriteLine(session, _options.Banner);

        session.TrySetState(ConnectionState.GetName);
        SendState(session);

        _writer.WriteText(session, NamePrompt);
    }

    /// <summary>Handles one canonicalized line. Pulse thread only.</summary>
    /// <param name="session">Session that sent the line.</param>
    /// <param name="line">Command text.</param>
    public void Handle(DescriptorData session, ReadOnlySpan<char> line)
    {
        ArgumentNullException.ThrowIfNull(session);

        switch (session.State)
        {
            case ConnectionState.GetName:
                HandleName(session, line);
                break;

            case ConnectionState.GetOldPassword:
                HandlePassword(session, line);
                break;

            case ConnectionState.ConfirmNewName:
                HandleConfirmNewName(session, line);
                break;

            case ConnectionState.GetNewPassword:
                HandleNewPassword(session, line);
                break;

            case ConnectionState.ConfirmNewPassword:
                HandleConfirmNewPassword(session, line);
                break;

            case ConnectionState.GetNewRace:
                HandleRace(session, line);
                break;

            case ConnectionState.GetNewSex:
                HandleSex(session, line);
                break;

            case ConnectionState.GetNewClass:
                HandleClass(session, line);
                break;

            case ConnectionState.GetAlignment:
                HandleAlignment(session, line);
                break;

            case ConnectionState.DefaultChoice:
                HandleDefaultChoice(session, line);
                break;

            case ConnectionState.GenGroups:
                HandleGenGroups(session, line);
                break;

            case ConnectionState.PickWeapon:
                HandlePickWeapon(session, line);
                break;

            case ConnectionState.ReadMotd:
                HandleReadMotd(session, line);
                break;

            case ConnectionState.BreakConnect:
                HandleBreakConnect(session, line);
                break;

            default:
                break;
        }
    }

    private void HandleName(DescriptorData session, ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> trimmed = line.Trim();

        if (trimmed.IsEmpty)
        {
            // read_from_buffer guarantees a blank line becomes a single space, so an
            // empty name means the player pressed Enter at the name prompt. matching
            // nanny, that closes the connection.
            session.RequestClose(WebSocketCloseCode.Normal);
            return;
        }

        // nanny upper-cases the first letter before it validates, and one rule reads the capitals,
        // so the name the rules see is the name the character would carry (comm.c:2000).
        string candidate = Capitalize(trimmed);

        if (IsReservedName(candidate))
        {
            // The development account answers to this name, so no player may hold it. Refusing
            // here covers both halves: a new character cannot take it, and a stored character
            // that somehow has it cannot log in to sit on top of the account. The check runs
            // before the source rules so a shouted ADMIN is told which name it hit rather than
            // being turned away for its capitals.
            _writer.WriteLine(session, ReservedNameMessage);
            _writer.WriteText(session, NamePrompt);
            return;
        }

        if (NameRules.Check(candidate, _world.MatchesMobileKeyword) != NameVerdict.Accepted)
        {
            // check_parse_name refuses the name and nanny prints its five lines and asks again
            // rather than truncating it, which would quietly log the player in under a new name.
            RefuseName(session);
            return;
        }

        ProbeName(session, candidate);
    }

    private void ProbeName(DescriptorData session, string candidate)
    {
        ValueTask<bool> pending;

        try
        {
            pending = _authenticator.CharacterExistsAsync(candidate, session.Lifetime);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception)
        {
            ApplyNameProbe(session, candidate, exists: false);
            return;
        }

        if (pending.IsCompletedSuccessfully)
        {
            ApplyNameProbe(session, candidate, pending.Result);
            return;
        }

        _ = CompleteNameProbeAsync(session, candidate, pending);
    }

    private async Task CompleteNameProbeAsync(DescriptorData session, string candidate, ValueTask<bool> pending)
    {
        bool exists;

        try
        {
            exists = await pending.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception)
        {
            exists = false;
        }

        _world.EnqueueAction(() => ApplyNameProbe(session, candidate, exists));
    }

    private void ApplyNameProbe(DescriptorData session, string candidate, bool exists)
    {
        if (session.IsClosed || session.State != ConnectionState.GetName)
        {
            return;
        }

        session.PendingName = candidate;

        if (exists)
        {
            session.TrySetState(ConnectionState.GetOldPassword);
            SendState(session);
            WriteMasking(session, true);
            _writer.WriteText(session, PasswordPrompt);
            return;
        }

        // nanny tests the two locks and the newbie ban before it confirms a new name.
        if (_control.WizardLock)
        {
            RefuseAndClose(session, "The game is wizlocked.");
            return;
        }

        if (_control.NewPlayerLock)
        {
            RefuseAndClose(session, "The game is newlocked.");
            return;
        }

        if (_bans.Current.Matches(session.RemoteAddress, BanFlags.Newbies))
        {
            RefuseAndClose(session, "New players are not allowed from your site.");
            return;
        }

        session.TrySetState(ConnectionState.ConfirmNewName);
        SendState(session);
        WriteMasking(session, false);
        _writer.WriteText(session, "Did I get that right, " + candidate + " (Y/N)? ");
    }

    private void HandleConfirmNewName(DescriptorData session, ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> trimmed = line.Trim();

        if (trimmed.IsEmpty)
        {
            _writer.WriteText(session, "Please type Yes or No? ");
            return;
        }

        switch (char.ToLowerInvariant(trimmed[0]))
        {
            case 'y':
                BeginCreation(session, session.PendingName);
                break;

            case 'n':
                _writer.WriteText(session, "Ok, what IS it, then? ");
                session.TrySetState(ConnectionState.GetName);
                SendState(session);
                break;

            default:
                _writer.WriteText(session, "Please type Yes or No? ");
                break;
        }
    }

    private void HandlePassword(DescriptorData session, ReadOnlySpan<char> line)
    {
        int length = line.Length;
        char[] buffer = _passwordPool.Rent(length < 1 ? 1 : length);
        line.CopyTo(buffer);

        LoginRequest request = new(session.PendingName, buffer.AsMemory(0, length));
        ValueTask<LoginResult> pending;

        try
        {
            pending = _authenticator.AuthenticateAsync(request, session.Lifetime);
        }
        catch (OperationCanceledException)
        {
            // The connection went away mid-attempt; there is nobody to answer.
            ClearAndReturn(buffer, length);
            return;
        }
        catch (Exception)
        {
            ClearAndReturn(buffer, length);
            Apply(session, LoginResult.Rejected());
            return;
        }

        if (pending.IsCompletedSuccessfully)
        {
            LoginResult result = pending.Result;
            ClearAndReturn(buffer, length);
            Apply(session, result);
            return;
        }

        _ = CompleteAsync(session, buffer, length, pending);
    }

    private static string Capitalize(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            return "";
        }

        if (!char.IsAsciiLetterLower(name[0]))
        {
            return name.ToString();
        }

        char[] characters = name.ToArray();
        characters[0] = char.ToUpperInvariant(characters[0]);
        return new string(characters);
    }

    private async Task CompleteAsync(DescriptorData session, char[] buffer, int length, ValueTask<LoginResult> pending)
    {
        LoginResult result;

        try
        {
            result = await pending.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = LoginResult.Rejected();
        }
        catch (Exception)
        {
            result = LoginResult.Rejected();
        }
        finally
        {
            ClearAndReturn(buffer, length);
        }

        _world.EnqueueAction(() => Apply(session, result));
    }

    private void Apply(DescriptorData session, LoginResult result)
    {
        if (session.IsClosed)
        {
            // The connection ended while the check was running. Nothing has been
            // attached yet, so there is nothing to undo.
            return;
        }

        if (result.Outcome == LoginOutcome.NewCharacter)
        {
            // nanny tests wizlock first, then newlock, then the site list.
            if (_control.WizardLock)
            {
                RefuseAndClose(session, "The game is wizlocked.");
                return;
            }

            if (_control.NewPlayerLock)
            {
                RefuseAndClose(session, "The game is newlocked.");
                return;
            }

            if (_bans.Current.Matches(session.RemoteAddress, BanFlags.Newbies))
            {
                RefuseAndClose(session, "New players are not allowed from your site.");
                return;
            }

            BeginCreation(session, result.Name);
            return;
        }

        if (result.Outcome == LoginOutcome.Incompatible)
        {
            // The password was right and the body is not readable, so this is not the generic
            // failure line: the player is told why, and the socket closes with the row intact.
            RefuseAndClose(session, IncompatibleCharacterMessage);
            return;
        }

        if (result.Outcome != LoginOutcome.Success || result.Save is not CharacterSaveData save)
        {
            ReturnToNamePrompt(session, _options.FailureMessage);
            return;
        }

        // The lock the source checks before the password, then the deny flag, then the
        // permit ban, which is the order nanny runs them in.
        if (_control.WizardLock && save.Level < Levels.Immortal)
        {
            RefuseAndClose(session, "The game is wizlocked.");
            return;
        }

        if (((PlayerFlags)save.Act & PlayerFlags.Deny) != 0)
        {
            RefuseAndClose(session, "You are denied access.");
            return;
        }

        if ((save.Act & (ulong)PlayerFlags.Permit) == 0
            && _bans.Current.Matches(session.RemoteAddress, BanFlags.Permit))
        {
            RefuseAndClose(session, "Your site has been banned from this mud.");
            return;
        }

        // The default password is a bootstrap credential, so the session carries the fact into
        // play and is told to replace it before the first prompt.
        session.MustChangePassword = result.UsedDefaultPassword;

        if (session.TrySetMasking(false))
        {
            _writer.WriteControl(session, static staging => ControlMessageWriter.WriteEcho(staging, false));
        }

        if (IsAlreadyPlaying(session, save.Name))
        {
            // check_playing: the same character is attached elsewhere, so hold the
            // loaded document on the session and ask before disconnecting anybody.
            AskToTakeOver(session, save);
            return;
        }

        EnterWorldOrReroll(session, save);
    }

    /// <summary>
    /// Writes the source's five-line refusal and asks for a name again.
    /// </summary>
    /// <param name="session">Connection answering the prompt.</param>
    private void RefuseName(DescriptorData session)
    {
        foreach (string line in IllegalNameLines)
        {
            _writer.WriteLine(session, line);
        }

        // The block ends with a blank line before the prompt, which is how nanny writes it.
        _writer.WriteLine(session, "");
        _writer.WriteText(session, NamePrompt);
        session.PromptPending = false;
    }

    /// <summary>
    /// Drops whatever the session was building and returns it to the name prompt.
    /// </summary>
    /// <param name="session">Session to reset.</param>
    /// <param name="notice">
    /// Line to print before the prompt, or null to prompt straight away. The rejected
    /// password and the abandoned takeover print a notice; the <c>N</c> answer to the
    /// takeover question does not, matching <c>nanny</c>.
    /// </param>
    private void ReturnToNamePrompt(DescriptorData session, string? notice = null)
    {
        session.PendingSave = null;
        session.PendingPasswordHash = "";
        session.IsNewCharacter = false;
        WriteMasking(session, false);
        session.TrySetState(ConnectionState.GetName);
        SendState(session);

        if (notice is not null)
        {
            _writer.WriteLine(session, notice);
        }

        _writer.WriteText(session, NamePrompt);
        session.PromptPending = false;
    }

    /// <summary>
    /// Writes a refusal and closes the connection, the tail of every access check in
    /// <c>nanny</c>.
    /// </summary>
    /// <param name="session">Session being refused.</param>
    /// <param name="message">Line the player is told before the socket closes.</param>
    private void RefuseAndClose(DescriptorData session, string message)
    {
        _writer.WriteLine(session, message);
        _writer.Commit(session);
        session.RequestClose(WebSocketCloseCode.PolicyViolation);
    }

    private void SendState(DescriptorData session)
    {
        ConnectionState state = session.State;
        _writer.WriteControl(session, staging => ControlMessageWriter.WriteState(staging, state));
    }

    /// <summary>Clears a rented password line and hands it back to the pool.</summary>
    /// <param name="buffer">Rented buffer.</param>
    /// <param name="length">Characters actually copied into it.</param>
    /// <remarks>
    /// Each rent is returned exactly once, and the <c>finally</c> block is the owner. A catch clause
    /// that also returned the buffer handed the same array to the pool twice, which lets a second
    /// renter take it while the first path still believes it holds it.
    /// </remarks>
    private void ClearAndReturn(char[] buffer, int length)
    {
        buffer.AsSpan(0, length).Clear();
        _passwordPool.Return(buffer);
    }
}
