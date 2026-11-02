using System.Text;
using RotMud.Scripting.Repl;

namespace RotMud.Server.Repl;

/// <summary>One client's conversation with a <see cref="ScriptHost"/>.</summary>
/// <remarks>
/// <para>
/// The protocol is one line per write in both directions. Input is read a line at a time; output
/// is the session's own lines, then a prompt. The prompt is a line rather than a bare marker
/// because a socket is not a terminal: everything written is terminated, so a client can read the
/// stream without guessing where a write ended.
/// </para>
/// <para>
/// A line that leaves a block, a verbatim string, or a comment open answers with the continuation
/// prompt and is buffered, so a submission may span as many lines as it needs. The buffer is
/// capped: a session that never closes its block cannot grow the process's memory.
/// </para>
/// <para>
/// The host is the operator's, and every finished submission is queued on the pulse loop rather
/// than run on the socket's thread. Reading a line and writing an answer still happen here, because
/// a compile can take a second and the socket must not care.
/// </para>
/// </remarks>
internal sealed class ReplSession
{
    /// <summary>How long a buffered submission may grow before it is discarded.</summary>
    public const int MaxSubmissionChars = 8192;

    private readonly ScriptHost _host;
    private readonly TextReader _reader;
    private readonly TextWriter _writer;
    private readonly StringBuilder _pending = new();

    /// <summary>Creates a session around a host and a connected client.</summary>
    /// <param name="host">The session's state, which the server built from its factory.</param>
    /// <param name="reader">The client's input.</param>
    /// <param name="writer">The client's output.</param>
    public ReplSession(ScriptHost host, TextReader reader, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(writer);

        _host = host;
        _reader = reader;
        _writer = writer;
    }

    /// <summary>Reads, evaluates, and answers until the client leaves or asks to close.</summary>
    /// <param name="cancellationToken">Stops the session, which happens when the host shuts down.</param>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await WriteLineAsync(ReplServer.Banner).ConfigureAwait(false);
        await WriteLineAsync(ReplServer.Prompt).ConfigureAwait(false);

        while (!cancellationToken.IsCancellationRequested)
        {
            string? line = await _reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);

            if (line is null)
            {
                return;
            }

            if (!await HandleAsync(line, cancellationToken).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    /// <summary>Answers one line. Returns false when the session is over.</summary>
    private async Task<bool> HandleAsync(string line, CancellationToken cancellationToken)
    {
        if (_pending.Length == 0 && line.Trim().Length == 0)
        {
            await WriteLineAsync(ReplServer.Prompt).ConfigureAwait(false);
            return true;
        }

        if (_pending.Length > 0)
        {
            _pending.Append('\n');
        }

        _pending.Append(line);

        if (_pending.Length > MaxSubmissionChars)
        {
            _pending.Clear();
            await WriteLineAsync("That submission is too long; it has been discarded.").ConfigureAwait(false);
            await WriteLineAsync(ReplServer.Prompt).ConfigureAwait(false);
            return true;
        }

        // The operator's character is a live reference into the world. Once it has been taken out of
        // it, a submission would be editing a detached body, so the session says so and stops rather
        // than answering with stale state.
        if (_host.Self is { InRoom: null })
        {
            _pending.Clear();
            await WriteLineAsync(ReplServer.OperatorLeft).ConfigureAwait(false);
            return false;
        }

        ScriptResult result = await _host.SubmitOnPulseAsync(_pending.ToString(), cancellationToken).ConfigureAwait(false);

        if (result.Incomplete)
        {
            await WriteLineAsync(ReplServer.Continuation).ConfigureAwait(false);
            return true;
        }

        _pending.Clear();

        foreach (string output in result.Lines())
        {
            await WriteLineAsync(output).ConfigureAwait(false);
        }

        if (result.Exits)
        {
            await WriteLineAsync(ReplServer.Farewell).ConfigureAwait(false);
            return false;
        }

        await WriteLineAsync(ReplServer.Prompt).ConfigureAwait(false);

        return true;
    }

    private async Task WriteLineAsync(string line)
    {
        await _writer.WriteLineAsync(line).ConfigureAwait(false);
        await _writer.FlushAsync().ConfigureAwait(false);
    }

    /// <summary>Builds the reader and writer a session runs over a socket stream.</summary>
    /// <param name="stream">The client's stream, which the caller keeps owning.</param>
    public static (TextReader Reader, TextWriter Writer) Open(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        UTF8Encoding encoding = new(encoderShouldEmitUTF8Identifier: false);

        TextReader reader = new StreamReader(
            stream,
            encoding,
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 1024,
            leaveOpen: true);

        TextWriter writer = new StreamWriter(stream, encoding, bufferSize: 1024, leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\n",
        };

        return (reader, writer);
    }
}
