using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using RotMud.Core.Domain;
using RotMud.Scripting.Repl;

namespace RotMud.Server.Repl;

/// <summary>
/// The loopback listener behind the live C# session: a <see cref="TcpListener"/> bound to
/// <c>127.0.0.1</c>, one <see cref="ScriptHost"/> per client, and a line protocol over each
/// connection.
/// </summary>
/// <remarks>
/// <para>
/// ROT 1.4 has no equivalent, so this ports nothing; the contract is
/// <c>docs/scripting/repl-guide.md</c>. It is off unless <see cref="ReplOptions.Enabled"/> is set,
/// and <see cref="ReplService"/> is what turns it on for the host.
/// </para>
/// <para>
/// The bind address is the first boundary and <see cref="ReplLogin"/> is the second: the listener
/// asks for <see cref="IPAddress.Loopback"/> explicitly and every accepted peer is checked again, so
/// a misconfigured bind address still cannot serve a stranger, and then a name and password at
/// <see cref="Levels.Immortal"/> are required before a host exists. Never widen the address: an open
/// REPL is remote code execution against the game.
/// </para>
/// <para>
/// Each session queues its submissions on the pulse loop through
/// <see cref="ScriptHost.SubmitOnPulseAsync"/>, so the C# it runs belongs to the same thread as the
/// commands and cannot race the world it is editing.
/// </para>
/// </remarks>
public sealed class ReplServer : IAsyncDisposable
{
    /// <summary>First line written to a session, before the first prompt.</summary>
    public const string Banner =
        "RotMud C# session over the live world. :help lists the session commands, :quit closes it.";

    /// <summary>Primary prompt, written as a line of its own.</summary>
    public const string Prompt = "> ";

    /// <summary>Continuation prompt, written when the buffered line is unfinished.</summary>
    public const string Continuation = "... ";

    /// <summary>Last line written when the session ends on request.</summary>
    public const string Farewell = "Session closed.";

    /// <summary>
    /// Last line written when the operator's character leaves the world while the session is open.
    /// </summary>
    public const string OperatorLeft = "Your character has left the world, so the session is closed.";

    /// <summary>How long a stop waits for the sessions to notice it.</summary>
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Written to a client that arrives when every session slot is taken.</summary>
    private const string SessionLimitMessage = "The REPL already has as many sessions as it allows.";

    private readonly ReplOptions _options;
    private readonly Func<Character, ScriptHost> _sessionFactory;
    private readonly ReplLogin _login;
    private readonly ILogger<ReplServer> _logger;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stopping = new();
    private readonly ConcurrentDictionary<long, Task> _sessions = new();
    private long _nextSessionId;
    private int _port;
    private int _sessionCount;
    private volatile bool _isListening;
    private Task? _accept;
    private bool _disposed;

    /// <summary>Creates the listener. Nothing is bound until <see cref="Start"/>.</summary>
    /// <param name="sessionFactory">Builds one host per client, over the same world.</param>
    /// <param name="login">The name and password gate in front of every session.</param>
    /// <param name="options">Port, session cap, and the login limits.</param>
    /// <param name="logger">Where the listening line and every refusal are written.</param>
    public ReplServer(
        Func<Character, ScriptHost> sessionFactory,
        ReplLogin login,
        ReplOptions options,
        ILogger<ReplServer> logger)
    {
        ArgumentNullException.ThrowIfNull(sessionFactory);
        ArgumentNullException.ThrowIfNull(login);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _sessionFactory = sessionFactory;
        _login = login;
        _options = options;
        _logger = logger;
        _listener = new TcpListener(IPAddress.Loopback, options.Port);
    }

    /// <summary>The port actually bound, which differs from the option when it asked for zero.</summary>
    public int Port => Volatile.Read(ref _port);

    /// <summary>True between <see cref="Start"/> and <see cref="StopAsync"/>.</summary>
    public bool IsListening => _isListening;

    /// <summary>How many sessions are open right now.</summary>
    public int SessionCount => _sessions.Count;

    /// <summary>Binds the port and begins accepting.</summary>
    /// <exception cref="SocketException">The port is taken or the address is unavailable.</exception>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (IsListening)
        {
            return;
        }

        _listener.Start();
        Volatile.Write(ref _port, ((IPEndPoint)_listener.LocalEndpoint).Port);
        _isListening = true;
        _accept = AcceptAsync(_stopping.Token);

        _logger.LogInformation(
            "REPL listening on 127.0.0.1:{Port} ({Sessions} sessions allowed).",
            Port,
            _options.MaxSessions);
    }

    /// <summary>Stops accepting, asks every session to finish, and waits briefly for them.</summary>
    public async Task StopAsync()
    {
        if (!IsListening)
        {
            return;
        }

        _isListening = false;
        await _stopping.CancelAsync().ConfigureAwait(false);

        try
        {
            _listener.Stop();
        }
        catch (SocketException)
        {
            // Already gone; there is nothing left to release.
        }

        if (_accept is { } accept)
        {
            _accept = null;
            await Ignore(accept).ConfigureAwait(false);
        }

        // A client accepted just before the cancel can register its session after the snapshot a
        // single wait would take, so the wait repeats until the set stays empty or the budget runs
        // out. Each round is already bounded by Ignore.
        Stopwatch clock = Stopwatch.StartNew();

        while (!_sessions.IsEmpty && clock.Elapsed < StopTimeout)
        {
            await Ignore(Task.WhenAll([.. _sessions.Values])).ConfigureAwait(false);
        }

        _logger.LogInformation("REPL stopped on 127.0.0.1:{Port}.", Port);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        await StopAsync().ConfigureAwait(false);

        _disposed = true;

        // A session that outlived the stop budget still holds this token. Disposing the source
        // would make its next token use throw, and the source has no wait handle to reclaim, so
        // it is left to the process when one is still out there.
        if (_sessions.IsEmpty)
        {
            _stopping.Dispose();
        }
    }

    private async Task AcceptAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;

            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException failure)
            {
                _logger.LogWarning(failure, "The REPL listener stopped accepting connections.");
                return;
            }

            long id = Interlocked.Increment(ref _nextSessionId);

            // The cap is claimed before the session task exists, so two accepts cannot both see
            // room for one. The refusal used to be a check-then-act inside the session.
            if (Interlocked.Increment(ref _sessionCount) > _options.MaxSessions)
            {
                Interlocked.Decrement(ref _sessionCount);

                using (client)
                {
                    await RefuseAsync(client, SessionLimitMessage).ConfigureAwait(false);
                }

                continue;
            }

            Task session = Task.Run(() => ServeAsync(client, cancellationToken), CancellationToken.None);

            _sessions[id] = session;
            _ = session.ContinueWith(
                finished =>
                {
                    _sessions.TryRemove(id, out _);
                    Interlocked.Decrement(ref _sessionCount);
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    private async Task ServeAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            if (!IsLoopback(client))
            {
                _logger.LogWarning(
                    "The REPL refused a connection that did not come from this machine, so the bind address has been widened. Restore it to 127.0.0.1.");

                return;
            }

            (TextReader reader, TextWriter writer) = ReplSession.Open(client.GetStream());
            string peer = Describe(client);

            using (reader)
            using (writer)
            {
                ReplOperator? signedIn = await _login
                    .RunAsync(reader, writer, peer, cancellationToken)
                    .ConfigureAwait(false);

                if (signedIn is not ReplOperator operatorRef)
                {
                    return;
                }

                ReplSession session = new(_sessionFactory(operatorRef.Character), reader, writer);

                try
                {
                    await session.RunAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // The host is stopping; the client is told nothing because it asked for this.
                }
                catch (IOException failure)
                {
                    _logger.LogDebug(failure, "A REPL session ended with a socket fault.");
                }
                finally
                {
                    // The development account's character exists for this session alone, so it
                    // leaves the world with it. A real operator's character stays where it is.
                    _login.Release(operatorRef);
                }
            }
        }
    }

    private static async Task RefuseAsync(TcpClient client, string message)
    {
        (TextReader reader, TextWriter writer) = ReplSession.Open(client.GetStream());

        using (reader)
        using (writer)
        {
            await writer.WriteLineAsync(message).ConfigureAwait(false);
            await writer.FlushAsync().ConfigureAwait(false);
        }
    }

    private static string Describe(TcpClient client) =>
        client.Client.RemoteEndPoint?.ToString() ?? "an unknown address";

    private static bool IsLoopback(TcpClient client)
    {
        if (client.Client.RemoteEndPoint is not IPEndPoint remote)
        {
            return false;
        }

        IPAddress address = remote.Address.IsIPv4MappedToIPv6
            ? remote.Address.MapToIPv4()
            : remote.Address;

        return IPAddress.IsLoopback(address);
    }

    private static async Task Ignore(Task task)
    {
        try
        {
            await Task.WhenAny(task, Task.Delay(StopTimeout)).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // A session that died while the host was stopping is not a shutdown fault.
        }
    }
}
