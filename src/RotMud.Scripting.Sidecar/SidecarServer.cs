using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using RotMud.Scripting.Client;
using RotMud.Scripting.Repl;

namespace RotMud.Scripting.Sidecar;

/// <summary>
/// The local JIT process that compiles and runs C# for the AOT server.
/// </summary>
/// <remarks>
/// <para>
/// The listener binds loopback and requires the shared token before it creates a session. The
/// sidecar is not a remote shell: it is a process boundary around the one library that cannot be
/// AOT compiled, and every request is a single submission against the sidecar's own world.
/// </para>
/// <para>
/// One world is shared by every connection, so submissions take a global gate. That keeps the
/// sidecar's object graph on one thread at a time, matching the pulse loop's authority rule even
/// though the sidecar has no pulse of its own.
/// </para>
/// </remarks>
public sealed class SidecarServer : IAsyncDisposable
{
    private readonly SidecarWorld _world;
    private readonly ScriptingSidecarOptions _options;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stopping = new();
    private readonly SemaphoreSlim _worldGate = new(1, 1);
    private readonly ConcurrentDictionary<long, Task> _sessions = new();
    private long _nextSession;
    private Task? _accept;
    private int _port;
    private bool _disposed;

    /// <summary>Creates the server. Nothing is bound until <see cref="Start"/>.</summary>
    /// <param name="world">World every session scripts against.</param>
    /// <param name="options">Port, token, and request limit.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public SidecarServer(SidecarWorld world, ScriptingSidecarOptions options)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(options);

        _world = world;
        _options = options;
        _listener = new TcpListener(IPAddress.Loopback, options.Port);
    }

    /// <summary>The port actually bound, which differs from the option when it asked for zero.</summary>
    public int Port => Volatile.Read(ref _port);

    /// <summary>Binds the port and begins accepting.</summary>
    /// <exception cref="SocketException">The port is taken or the address is unavailable.</exception>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_accept is not null)
        {
            return;
        }

        _listener.Start();
        Volatile.Write(ref _port, ((IPEndPoint)_listener.LocalEndpoint).Port);
        _accept = AcceptAsync(_stopping.Token);
    }

    /// <summary>Stops accepting and waits briefly for the sessions to finish.</summary>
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
        _worldGate.Dispose();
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

                using StreamReader reader = new(stream, encoding, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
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

                ScriptHost host = new(_world.World, _world.DefaultCharacter);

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

                    if (!TryReadEval(line, out string name, out string code))
                    {
                        await WriteErrorAsync(writer, "The sidecar request was not understood.", cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    if (code.Length > _options.MaxRequestChars)
                    {
                        await WriteErrorAsync(writer, "The submission is too large for the sidecar.", cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    host.Self = _world.Find(name);

                    ScriptResult? result = null;
                    string? failureMessage = null;
                    await _worldGate.WaitAsync(cancellationToken).ConfigureAwait(false);

                    try
                    {
                        result = host.Submit(code);
                    }
                    catch (Exception failure)
                    {
                        failureMessage = failure.Message;
                    }
                    finally
                    {
                        _worldGate.Release();
                    }

                    if (failureMessage is not null || result is null)
                    {
                        await WriteErrorAsync(
                            writer,
                            failureMessage ?? "The sidecar could not evaluate the submission.",
                            cancellationToken).ConfigureAwait(false);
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
        }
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

    private static string Encode(string line) => Convert.ToBase64String(Encoding.UTF8.GetBytes(line));

    private static string Decode(string line) => Encoding.UTF8.GetString(Convert.FromBase64String(line));

    private static async Task Ignore(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception)
        {
            // A session that failed is already gone.
        }
    }
}
