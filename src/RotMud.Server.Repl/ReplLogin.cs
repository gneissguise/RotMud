using RotMud.Server.Security;
using System.Buffers;
using Microsoft.Extensions.Logging;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Server.Net;

namespace RotMud.Server.Repl;

/// <summary>The character a session was opened for, and whether it exists only for the session.</summary>
/// <param name="Character">The operator's character.</param>
/// <param name="Transient">True for the development account, whose character is built and dropped.</param>
public readonly record struct ReplOperator(Character Character, bool Transient);

/// <summary>
/// The name and password gate in front of a loopback C# session.
/// </summary>
/// <remarks>
/// <para>
/// The listener binds <c>127.0.0.1</c>, and that is not an identity: any process on the machine,
/// under any account, can open the port. A session evaluates C# inside the running world, so the
/// same credentials the game checks are asked for before anything else is written. Only a
/// character at <see cref="Levels.Immortal"/> or above is admitted, because a mortal with a
/// compiler can rewrite the world.
/// </para>
/// <para>
/// The session attaches to a character that is already in play rather than hydrating one, because
/// a submission names <c>Self</c> and the port has no way to attach a character outside the login
/// flow. A name that is not in the world is refused with the same line a wrong password gets, so
/// the prompt cannot be used to learn who is online or who is staff.
/// </para>
/// <para>
/// The password is copied into a pooled buffer for the check and cleared afterwards, so the only
/// unreachable copy is the string the line reader produced. That string cannot be zeroed, which is
/// why the buffer exists at all: <see cref="ILoginAuthenticator"/> documents that the memory it is
/// given lives for the call and no longer.
/// </para>
/// </remarks>
public sealed class ReplLogin
{
    /// <summary>Asked first. Written with no line terminator, like the game's own prompt.</summary>
    public const string NamePrompt = "Name: ";

    /// <summary>Asked second.</summary>
    public const string PasswordPrompt = "Password: ";

    /// <summary>
    /// The only thing a failed attempt is told. A wrong password, an unused name, a document this
    /// build cannot read, and a character below the rank gate all answer with this line.
    /// </summary>
    public const string Refusal = "Login refused.";

    /// <summary>Written when the attempt limit is reached, before the connection is closed.</summary>
    public const string TooManyAttempts = "Too many attempts. Session closed.";

    /// <summary>Written when the connection sat at the prompts for too long.</summary>
    public const string TimeoutLine = "The login timed out. Session closed.";

    private readonly ILoginAuthenticator _authenticator;
    private readonly MudWorld _world;
    private readonly SessionRegistry _sessions;
    private readonly DevelopmentAdmin _admin;
    private readonly ReplOptions _options;
    private readonly ILogger<ReplLogin> _logger;

    /// <summary>Creates the gate.</summary>
    /// <param name="authenticator">The same password check the game's login flow uses.</param>
    /// <param name="world">World the staff decision is taken on, through the pulse queue.</param>
    /// <param name="sessions">Where the live character behind a name is found.</param>
    /// <param name="admin">The development account, which is inert unless it was configured.</param>
    /// <param name="options">Attempt limit and timeout.</param>
    /// <param name="logger">Where attempts and refusals are recorded.</param>
    public ReplLogin(
        ILoginAuthenticator authenticator,
        MudWorld world,
        SessionRegistry sessions,
        DevelopmentAdmin admin,
        ReplOptions options,
        ILogger<ReplLogin> logger)
    {
        ArgumentNullException.ThrowIfNull(authenticator);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(admin);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _authenticator = authenticator;
        _world = world;
        _sessions = sessions;
        _admin = admin;
        _options = options;
        _logger = logger;
    }

    /// <summary>Asks for a name and password until one is accepted or the attempts run out.</summary>
    /// <param name="reader">The client's input.</param>
    /// <param name="writer">The client's output.</param>
    /// <param name="peer">The client's address, for the log only.</param>
    /// <param name="cancellationToken">Stops the wait when the host shuts down.</param>
    /// <returns>The character the session belongs to, or null when it must not open.</returns>
    public async ValueTask<ReplOperator?> RunAsync(
        TextReader reader,
        TextWriter writer,
        string peer,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(writer);

        using CancellationTokenSource phase = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        phase.CancelAfter(_options.LoginTimeout);

        try
        {
            for (int attempt = 1; attempt <= _options.MaxLoginAttempts; attempt++)
            {
                string? name = await AskAsync(reader, writer, NamePrompt, phase.Token).ConfigureAwait(false);
                string? password = await AskAsync(reader, writer, PasswordPrompt, phase.Token).ConfigureAwait(false);

                if (name is null || password is null)
                {
                    // The client hung up at a prompt; there is nobody left to refuse.
                    return null;
                }

                string trimmed = name.Trim();

                if (trimmed.Length == 0 || password.Length == 0)
                {
                    await RefuseAsync(writer, peer, trimmed, attempt).ConfigureAwait(false);
                    continue;
                }

                if (await SignInAsync(writer, peer, trimmed, password, attempt, phase.Token).ConfigureAwait(false)
                    is not ReplOperator signedIn)
                {
                    continue;
                }

                return signedIn;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "REPL login from {Peer} timed out after {Seconds} seconds.",
                peer,
                _options.LoginTimeout.TotalSeconds);

            await WriteLineAsync(writer, TimeoutLine).ConfigureAwait(false);

            return null;
        }
        catch (OperationCanceledException)
        {
            // The host is stopping, so the socket is about to go away and there is nobody to tell.
            return null;
        }

        _logger.LogWarning(
            "REPL login from {Peer} was closed after {Attempts} attempts.",
            peer,
            _options.MaxLoginAttempts);

        await WriteLineAsync(writer, TooManyAttempts).ConfigureAwait(false);

        return null;
    }

    /// <summary>Releases a session's character, when it was made for the session alone.</summary>
    /// <param name="operatorRef">What <see cref="RunAsync"/> returned.</param>
    public void Release(ReplOperator operatorRef)
    {
        if (operatorRef.Transient)
        {
            _admin.Release(operatorRef.Character);
        }
    }

    /// <summary>Reads one attempt and answers with the operator, or with a refusal.</summary>
    private async ValueTask<ReplOperator?> SignInAsync(
        TextWriter writer,
        string peer,
        string name,
        string password,
        int attempt,
        CancellationToken cancellationToken)
    {
        if (_admin.IsEnabled && name.Equals(DevelopmentAdmin.Name, StringComparison.OrdinalIgnoreCase))
        {
            return await SignInAsDevelopmentAdminAsync(writer, peer, name, password, attempt, cancellationToken)
                .ConfigureAwait(false);
        }

        if (!await VerifyAsync(name, password, cancellationToken).ConfigureAwait(false))
        {
            await RefuseAsync(writer, peer, name, attempt).ConfigureAwait(false);
            return null;
        }

        (Character? character, int trust) = await ResolveAsync(name, cancellationToken).ConfigureAwait(false);

        if (character is null)
        {
            await RefuseAsync(writer, peer, name, attempt).ConfigureAwait(false);
            return null;
        }

        _logger.LogInformation(
            "REPL session opened for {Name} at trust {Trust} from {Peer}.",
            character.Name,
            trust,
            peer);

        return new ReplOperator(character, Transient: false);
    }

    /// <summary>Reads one attempt against the development account.</summary>
    private async ValueTask<ReplOperator?> SignInAsDevelopmentAdminAsync(
        TextWriter writer,
        string peer,
        string name,
        string password,
        int attempt,
        CancellationToken cancellationToken)
    {
        if (!_admin.Matches(name, password))
        {
            await RefuseAsync(writer, peer, name, attempt).ConfigureAwait(false);
            return null;
        }

        // A staff character of that name is never shadowed: the development account is refused
        // rather than the player being made invisible to it.
        if (_sessions.TryGetPlayingByCharacterName(name, out _)
            || await _admin.OpenAsync(cancellationToken).ConfigureAwait(false) is not Character character)
        {
            await RefuseAsync(writer, peer, name, attempt).ConfigureAwait(false);
            return null;
        }

        _logger.LogWarning(
            "REPL session opened for the development account {Name} at trust {Trust} from {Peer}; its character is never saved.",
            character.Name,
            TrustResolver.Resolve(character),
            peer);

        return new ReplOperator(character, Transient: true);
    }

    /// <summary>Finds the live character behind a name, when it is staff.</summary>
    /// <param name="name">Name that was just authenticated.</param>
    /// <param name="cancellationToken">Abandons the wait when the attempt or host ends.</param>
    /// <returns>The character and its rank, or nulls when it is not a staff body in play.</returns>
    /// <remarks>
    /// The registry lookup is thread safe, but the rank is computed from a character the pulse
    /// thread is mutating, so the whole decision is posted to the loop and read nowhere else. This
    /// is the same queue round trip the development account uses.
    /// </remarks>
    private async ValueTask<(Character? Character, int Trust)> ResolveAsync(
        string name,
        CancellationToken cancellationToken)
    {
        TaskCompletionSource<(Character? Character, int Trust)> completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        _world.EnqueueAction(() =>
        {
            if (_sessions.TryGetPlayingByCharacterName(name, out DescriptorData session)
                && session.Character is Character candidate)
            {
                int trust = TrustResolver.Resolve(candidate);

                // A mobile is never an operator, and a puppeted body answers for its puppeteer
                // only inside the game; the session takes the character it is given at trust, so
                // the rank gate is read from the character rather than from the descriptor.
                if (!candidate.IsNpc && trust >= Levels.Immortal)
                {
                    completion.TrySetResult((candidate, trust));
                    return;
                }
            }

            completion.TrySetResult((null, 0));
        });

        try
        {
            return await completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return (null, 0);
        }
    }

    private async ValueTask<bool> VerifyAsync(string name, string password, CancellationToken cancellationToken)
    {
        char[] buffer = ArrayPool<char>.Shared.Rent(password.Length);
        password.AsSpan().CopyTo(buffer);

        try
        {
            LoginResult result = await _authenticator
                .AuthenticateAsync(new LoginRequest(name, buffer.AsMemory(0, password.Length)), cancellationToken)
                .ConfigureAwait(false);

            // NewCharacter means the name is free, Incompatible means this build cannot read the
            // document, and Pending would leave the check running with nobody to answer it: every
            // outcome other than Success is a refusal here.
            return result.Outcome == LoginOutcome.Success;
        }
        finally
        {
            Array.Clear(buffer, 0, password.Length);
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    private async Task RefuseAsync(TextWriter writer, string peer, string name, int attempt)
    {
        _logger.LogWarning(
            "REPL login from {Peer} was refused for '{Name}' (attempt {Attempt} of {Attempts}).",
            peer,
            name,
            attempt,
            _options.MaxLoginAttempts);

        await WriteLineAsync(writer, Refusal).ConfigureAwait(false);
    }

    private static async ValueTask<string?> AskAsync(
        TextReader reader,
        TextWriter writer,
        string prompt,
        CancellationToken cancellationToken)
    {
        await writer.WriteAsync(prompt).ConfigureAwait(false);
        await writer.FlushAsync().ConfigureAwait(false);

        return await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteLineAsync(TextWriter writer, string line)
    {
        await writer.WriteLineAsync(line).ConfigureAwait(false);
        await writer.FlushAsync().ConfigureAwait(false);
    }
}
