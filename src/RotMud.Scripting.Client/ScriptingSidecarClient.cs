using System.Net.Sockets;
using System.Text;

namespace RotMud.Scripting.Client;

/// <summary>
/// A line protocol client for the JIT scripting sidecar.
/// </summary>
/// <remarks>
/// <para>
/// The protocol is deliberately small and allocation-light at the boundary: a hello line carries
/// the shared token, and each evaluation is one request line followed by a <c>BEGIN</c> marker,
/// base64 payload lines, and an <c>END</c> marker. Base64 keeps a submission's newlines and
/// non-ASCII text out of the framing.
/// </para>
/// <para>
/// One connection runs one request at a time. A failed request drops the connection, because a
/// cancelled read leaves the stream at an unknown frame boundary; the next call reconnects.
/// </para>
/// </remarks>
public sealed class ScriptingSidecarClient : IAsyncDisposable
{
    private readonly ScriptingSidecarOptions _options;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private TcpClient? _client;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private bool _disposed;

    /// <summary>Creates a client. Nothing is connected until the first request.</summary>
    /// <param name="options">Sidecar address, token, and timeout.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    public ScriptingSidecarClient(ScriptingSidecarOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    /// <summary>Checks that the sidecar is reachable and accepts the token.</summary>
    /// <param name="cancellationToken">Abandons the check.</param>
    public async ValueTask<bool> PingAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            await WriteLineAsync("PING", cancellationToken).ConfigureAwait(false);
            string? reply = await ReadLineAsync(cancellationToken).ConfigureAwait(false);

            return string.Equals(reply, "PONG", StringComparison.Ordinal);
        }
        catch (Exception failure) when (failure is IOException or SocketException or TimeoutException)
        {
            DisposeConnection();
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Evaluates one submission in the sidecar.</summary>
    /// <param name="code">The submission.</param>
    /// <param name="characterName">The character the sidecar should expose as <c>Self</c>.</param>
    /// <param name="cancellationToken">Abandons the request and drops the connection.</param>
    /// <returns>The lines the submission produced, in order.</returns>
    public async ValueTask<IReadOnlyList<string>> EvaluateAsync(
        string code,
        string? characterName = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(code);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            string name = Convert.ToBase64String(Encoding.UTF8.GetBytes(characterName ?? ""));
            string body = Convert.ToBase64String(Encoding.UTF8.GetBytes(code));

            if (body.Length > _options.MaxRequestChars)
            {
                throw new InvalidOperationException(
                    $"The submission is larger than the sidecar's {_options.MaxRequestChars} byte limit.");
            }

            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            await WriteLineAsync($"EVAL {name} {body}", cancellationToken).ConfigureAwait(false);

            string? marker = await ReadLineAsync(cancellationToken).ConfigureAwait(false);

            if (string.Equals(marker, "ERROR", StringComparison.Ordinal))
            {
                string? error = await ReadLineAsync(cancellationToken).ConfigureAwait(false);
                throw new InvalidOperationException(Decode(error));
            }

            if (!string.Equals(marker, "BEGIN", StringComparison.Ordinal))
            {
                throw new IOException($"The scripting sidecar answered '{marker}' instead of BEGIN.");
            }

            List<string> lines = [];

            while (true)
            {
                string? line = await ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line is null)
                {
                    throw new IOException("The scripting sidecar closed the connection mid-result.");
                }

                if (string.Equals(line, "END", StringComparison.Ordinal))
                {
                    return lines;
                }

                lines.Add(Decode(line));
            }
        }
        catch
        {
            DisposeConnection();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            if (_writer is not null)
            {
                try
                {
                    await WriteLineAsync("QUIT", CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception failure) when (failure is IOException or SocketException)
                {
                    // The sidecar is already gone; there is nothing to flush.
                }
            }

            DisposeConnection();
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }

    private async ValueTask EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (_client is { Connected: true })
        {
            return;
        }

        DisposeConnection();

        TcpClient client = new();
        try
        {
            await client.ConnectAsync(_options.Host, _options.Port, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        NetworkStream stream = client.GetStream();
        UTF8Encoding encoding = new(encoderShouldEmitUTF8Identifier: false);

        _client = client;
        _reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
        _writer = new StreamWriter(stream, encoding, bufferSize: 4096, leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\n",
        };

        await WriteLineAsync($"HELLO {_options.Token}", cancellationToken).ConfigureAwait(false);
        string? reply = await ReadLineAsync(cancellationToken).ConfigureAwait(false);

        if (!string.Equals(reply, "OK", StringComparison.Ordinal))
        {
            DisposeConnection();
            throw new InvalidOperationException("The scripting sidecar refused the shared token.");
        }
    }

    private async ValueTask WriteLineAsync(string line, CancellationToken cancellationToken)
    {
        if (_writer is null)
        {
            throw new IOException("The scripting sidecar connection is not open.");
        }

        using CancellationTokenSource timeout = CreateTimeout(cancellationToken);

        try
        {
            await _writer.WriteLineAsync(line.AsMemory(), timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The scripting sidecar did not accept the request in time.");
        }
    }

    private async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        if (_reader is null)
        {
            throw new IOException("The scripting sidecar connection is not open.");
        }

        using CancellationTokenSource timeout = CreateTimeout(cancellationToken);

        try
        {
            return await _reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The scripting sidecar did not answer in time.");
        }
    }

    private CancellationTokenSource CreateTimeout(CancellationToken cancellationToken)
    {
        CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.Timeout);
        return timeout;
    }

    private static string Decode(string? line) =>
        line is null ? "" : Encoding.UTF8.GetString(Convert.FromBase64String(line));

    private void DisposeConnection()
    {
        _writer?.Dispose();
        _reader?.Dispose();
        _client?.Dispose();
        _writer = null;
        _reader = null;
        _client = null;
    }
}
