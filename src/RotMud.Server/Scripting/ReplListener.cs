using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Configuration;

namespace RotMud.Server.Scripting;

/// <summary>
/// The loopback admin REPL: a token-authenticated TCP listener that evaluates against the live
/// world on the pulse loop.
/// </summary>
/// <remarks>
/// <para>
/// The listener binds <c>127.0.0.1</c> only and refuses a connection until the shared token is
/// presented. It is off unless <see cref="ServerReplOptions.Enabled"/> is set, and it does not
/// start when the token is empty.
/// </para>
/// <para>
/// A session is an <see cref="AotScriptHost"/> over the live world. Every submission is queued
/// through <see cref="MudWorld.EnqueueAction"/>, so it runs where the game loop owns the objects.
/// The name in the <c>EVAL</c> frame selects the operator, which must be an immortal in play; a
/// missing or mortal name is refused before the interpreter runs.
/// </para>
/// </remarks>
public sealed class ReplListener : IAsyncDisposable
{
    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly ServerReplOptions _options;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stopping = new();
    private readonly ConcurrentDictionary<long, Task> _sessions = new();
    private long _nextSession;
    private Task? _accept;
    private int _port;
    private bool _disposed;

    /// <summary>Creates the listener. Nothing is bound until <see cref="Start"/>.</summary>
    /// <param name="world">Live world every session evaluates against.</param>
    /// <param name="sink">Text sink the staff channel is written through.</param>
    /// <param name="options">Port, token, timeout, and request limit.</param>
    public ReplListener(
        MudWorld world,
        ICommandSink sink,
        ServerReplOptions options)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(options);

        _world = world;
        _sink = sink;
        _options = options;
        _listener = new TcpListener(IPAddress.Loopback, options.Port);
    }

    /// <summary>The port actually bound, which differs from the option when it asked for zero.</summary>
    public int Port => Volatile.Read(ref _port);

    /// <summary>Binds the port and begins accepting.</summary>
    /// <exception cref="InvalidOperationException">The configured token is empty.</exception>
    /// <exception cref="SocketException">The port is taken or the address is unavailable.</exception>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(_options.Token))
        {
            throw new InvalidOperationException("The admin REPL requires a non-empty token.");
        }

        if (_accept is not null)
        {
            return;
        }

        _listener.Start();
        Volatile.Write(ref _port, ((IPEndPoint)_listener.LocalEndpoint).Port);
        _accept = AcceptAsync(_stopping.Token);
    }

    /// <summary>Stops accepting and waits for the sessions to finish.</summary>
    public async Task StopAsync()
    {
        if (_accept is null)
        {
            return;
        }

        await _stopping.CancelAsync().ConfigureAwait(false);

        try
        {
            _listener.Stop();
        }
        catch (SocketException)
        {
            // Already gone.
        }

        Task accept = _accept;
        _accept = null;
        await Ignore(accept).ConfigureAwait(false);
        await Ignore(Task.WhenAll([.. _sessions.Values])).ConfigureAwait(false);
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
        _stopping.Dispose();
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
            catch (SocketException)
            {
                return;
            }

            long id = Interlocked.Increment(ref _nextSession);
            Task session = Task.Run(() => ServeAsync(client, cancellationToken), CancellationToken.None);
            _sessions[id] = session;
            _ = session.ContinueWith(
                _ =>
                {
                    _sessions.TryRemove(id, out Task? _);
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
            try
            {
                await using NetworkStream stream = client.GetStream();
                UTF8Encoding encoding = new(encoderShouldEmitUTF8Identifier: false);

                using StreamReader reader = new(stream, encoding, detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: true);
                using StreamWriter writer = new(stream, encoding, bufferSize: 4096, leaveOpen: true)
                {
                    AutoFlush = true,
                    NewLine = "\n",
                };

                string? hello = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (!TryReadHello(hello, out string token) || !TokenMatches(token))
                {
                    await WriteLineAsync(writer, "DENY", cancellationToken).ConfigureAwait(false);
                    return;
                }

                await WriteLineAsync(writer, "OK", cancellationToken).ConfigureAwait(false);

                AotScriptHost host = new(_world)
                {
                    Announce = line => _world.EnqueueAction(() => WiznetBroadcast.Send(
                        _world,
                        _sink,
                        line,
                        source: null,
                        WiznetFlags.None,
                        WiznetFlags.None,
                        Levels.Immortal)),
                };

                while (!cancellationToken.IsCancellationRequested)
                {
                    string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                    if (line is null)
                    {
                        return;
                    }

                    if (string.Equals(line, "PING", StringComparison.Ordinal))
                    {
                        await WriteLineAsync(writer, "PONG", cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    if (string.Equals(line, "QUIT", StringComparison.Ordinal))
                    {
                        return;
                    }

                    if (line.Length > _options.MaxRequestChars)
                    {
                        await WriteErrorAsync(writer, "The submission is too large for the REPL.", cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    if (!TryReadEval(line, out string name, out string code))
                    {
                        await WriteErrorAsync(writer, "The REPL request was not understood.", cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    Character? self = FindOperator(name);

                    if (self is null)
                    {
                        await WriteErrorAsync(
                            writer,
                            $"No immortal character named '{name}' is in play.",
                            cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    host.Self = self;

                    ScriptResult result;

                    try
                    {
                        using CancellationTokenSource timeout =
                            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                        timeout.CancelAfter(_options.Timeout);
                        result = await host.SubmitOnPulseAsync(code, timeout.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        await WriteErrorAsync(writer, "The submission did not finish in time.", cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    await WriteLineAsync(writer, "BEGIN", cancellationToken).ConfigureAwait(false);

                    if (result.Incomplete)
                    {
                        await WriteLineAsync(writer, Encode("The submission is incomplete."), cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        foreach (string output in result.Lines())
                        {
                            await WriteLineAsync(writer, Encode(output), cancellationToken).ConfigureAwait(false);
                        }
                    }

                    await WriteLineAsync(writer, "END", cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // The host is stopping.
            }
            catch (IOException)
            {
                // The client left.
            }
            catch (ObjectDisposedException)
            {
                // The host stopped while this session was writing.
            }
        }
    }

    private Character? FindOperator(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        foreach (Character candidate in _world.Characters)
        {
            if (string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase)
                && !candidate.IsNpc
                && candidate.Level >= Levels.HighImmortal
                && candidate.InRoom is not null)
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool TryReadHello(string? line, out string token)
    {
        token = "";

        if (line is null || !line.StartsWith("HELLO ", StringComparison.Ordinal))
        {
            return false;
        }

        token = line[6..];
        return true;
    }

    private static bool TryReadEval(string line, out string name, out string code)
    {
        name = "";
        code = "";

        if (!line.StartsWith("EVAL ", StringComparison.Ordinal))
        {
            return false;
        }

        ReadOnlySpan<char> rest = line.AsSpan(5);
        int split = rest.IndexOf(' ');
        if (split < 0)
        {
            return false;
        }

        try
        {
            name = Decode(rest[..split].ToString());
            code = Decode(rest[(split + 1)..].ToString());
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private bool TokenMatches(string token)
    {
        byte[] expected = Encoding.UTF8.GetBytes(_options.Token);
        byte[] actual = Encoding.UTF8.GetBytes(token);

        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static async Task WriteErrorAsync(StreamWriter writer, string message, CancellationToken cancellationToken)
    {
        await WriteLineAsync(writer, "ERROR", cancellationToken).ConfigureAwait(false);
        await WriteLineAsync(writer, Encode(message), cancellationToken).ConfigureAwait(false);
    }

    private static Task WriteLineAsync(StreamWriter writer, string line, CancellationToken cancellationToken) =>
        writer.WriteLineAsync(line.AsMemory(), cancellationToken);

    private static string Encode(string text) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    private static string Decode(string text) =>
        Encoding.UTF8.GetString(Convert.FromBase64String(text));

    private static async Task Ignore(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is OperationCanceledException or IOException or SocketException or ObjectDisposedException)
        {
            // A stopping listener or a client that left is not a fault.
        }
    }
}
