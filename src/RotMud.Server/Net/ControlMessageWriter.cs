using System.Buffers;
using System.Buffers.Text;
using System.Text;
using System.Text.Json;

namespace RotMud.Server.Net;

/// <summary>
/// Writes <c>server.*</c> control messages as UTF-8 JSON, with no intermediate string allocation.
/// </summary>
/// <remarks>
/// <para>
/// The four fixed-shape frames are assembled directly into UTF-8, so a heartbeat or login
/// transition costs no managed allocation. <c>server.error</c> is the exception: it carries
/// caller-supplied text, so it goes through <see cref="Utf8JsonWriter"/> for correct escaping.
/// </para>
/// <para>
/// The <see cref="IBufferWriter{T}"/> overloads exist for callers that already own a reusable
/// buffer, such as the protocol tests; the <c>Send</c> overloads frame straight into the session.
/// </para>
/// </remarks>
public static class ControlMessageWriter
{
    /// <summary>Upper bound for a fixed-shape frame; the largest is <c>server.hello</c>.</summary>
    private const int MaxFrameBytes = 256;

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = false,
        SkipValidation = false,
    };

    /// <summary>Writes <c>server.hello</c>.</summary>
    /// <param name="output">Destination buffer.</param>
    public static void WriteHello(IBufferWriter<byte> output)
    {
        Span<byte> buffer = output.GetSpan(MaxFrameBytes);
        FrameBuilder frame = new(buffer);
        WriteHello(ref frame);
        output.Advance(frame.WrittenLength);
    }

    /// <summary>Writes <c>server.echo</c>, toggling client-side password masking.</summary>
    /// <param name="output">Destination buffer.</param>
    /// <param name="mask">Whether input should be masked.</param>
    public static void WriteEcho(IBufferWriter<byte> output, bool mask)
    {
        Span<byte> buffer = output.GetSpan(MaxFrameBytes);
        FrameBuilder frame = new(buffer);
        WriteEcho(ref frame, mask);
        output.Advance(frame.WrittenLength);
    }

    /// <summary>Writes <c>server.state</c>, reporting the login state for diagnostics.</summary>
    /// <param name="output">Destination buffer.</param>
    /// <param name="state">Current login state.</param>
    public static void WriteState(IBufferWriter<byte> output, ConnectionState state)
    {
        Span<byte> buffer = output.GetSpan(MaxFrameBytes);
        FrameBuilder frame = new(buffer);
        WriteState(ref frame, state);
        output.Advance(frame.WrittenLength);
    }

    /// <summary>Writes <c>server.ping</c>.</summary>
    /// <param name="output">Destination buffer.</param>
    /// <param name="nonce">Heartbeat nonce the client must echo back.</param>
    public static void WritePing(IBufferWriter<byte> output, long nonce)
    {
        Span<byte> buffer = output.GetSpan(MaxFrameBytes);
        FrameBuilder frame = new(buffer);
        WritePing(ref frame, nonce);
        output.Advance(frame.WrittenLength);
    }

    /// <summary>Writes <c>server.error</c>.</summary>
    /// <param name="output">Destination buffer.</param>
    /// <param name="code">Machine-readable error code, such as <c>line-too-long</c>.</param>
    /// <param name="message">Human-readable description.</param>
    public static void WriteError(IBufferWriter<byte> output, ReadOnlySpan<char> code, ReadOnlySpan<char> message)
    {
        using Utf8JsonWriter writer = new(output, WriterOptions);
        writer.WriteStartObject();
        writer.WriteString("type", "server.error");
        writer.WriteString("code", code);
        writer.WriteString("message", message);
        writer.WriteEndObject();
        writer.Flush();
    }

    /// <summary>Builds and queues <c>server.hello</c> on one session.</summary>
    /// <param name="session">Connection receiving the frame.</param>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public static void SendHello(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);

        Span<byte> buffer = stackalloc byte[MaxFrameBytes];
        FrameBuilder frame = new(buffer);
        WriteHello(ref frame);
        session.Output.TryCommitBinary(frame.Written);
    }

    /// <summary>Builds and queues <c>server.echo</c> on one session.</summary>
    /// <param name="session">Connection receiving the frame.</param>
    /// <param name="mask">Whether input should be masked.</param>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public static void SendEcho(DescriptorData session, bool mask)
    {
        ArgumentNullException.ThrowIfNull(session);

        Span<byte> buffer = stackalloc byte[MaxFrameBytes];
        FrameBuilder frame = new(buffer);
        WriteEcho(ref frame, mask);
        session.Output.TryCommitBinary(frame.Written);
    }

    /// <summary>Builds and queues <c>server.state</c> on one session.</summary>
    /// <param name="session">Connection receiving the frame.</param>
    /// <param name="state">Current login state.</param>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public static void SendState(DescriptorData session, ConnectionState state)
    {
        ArgumentNullException.ThrowIfNull(session);

        Span<byte> buffer = stackalloc byte[MaxFrameBytes];
        FrameBuilder frame = new(buffer);
        WriteState(ref frame, state);
        session.Output.TryCommitBinary(frame.Written);
    }

    /// <summary>Builds and queues <c>server.ping</c> on one session.</summary>
    /// <param name="session">Connection receiving the frame.</param>
    /// <param name="nonce">Heartbeat nonce the client must echo back.</param>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public static void SendPing(DescriptorData session, long nonce)
    {
        ArgumentNullException.ThrowIfNull(session);

        Span<byte> buffer = stackalloc byte[MaxFrameBytes];
        FrameBuilder frame = new(buffer);
        WritePing(ref frame, nonce);
        session.Output.TryCommitBinary(frame.Written);
    }

    /// <summary>Builds and queues <c>server.error</c> on one session.</summary>
    /// <param name="session">Connection receiving the frame.</param>
    /// <param name="code">Machine-readable error code.</param>
    /// <param name="message">Human-readable description.</param>
    /// <exception cref="ArgumentNullException"><paramref name="session"/> is null.</exception>
    public static void SendError(DescriptorData session, ReadOnlySpan<char> code, ReadOnlySpan<char> message)
    {
        ArgumentNullException.ThrowIfNull(session);

        using PooledBufferWriter frame = new();
        WriteError(frame, code, message);
        session.Output.TryCommitBinary(frame.WrittenSpan);
    }

    private static void WriteHello(ref FrameBuilder frame)
    {
        frame.Append("{\"type\":\"server.hello\",\"protocol\":"u8);
        frame.Append(WebConstants.ProtocolVersion);
        frame.Append(",\"encoding\":\"utf-8\",\"ansi\":true,\"maxLine\":"u8);
        frame.Append(CommandInput.MaxInputLength);
        frame.Append((byte)'}');
    }

    private static void WriteEcho(ref FrameBuilder frame, bool mask)
    {
        frame.Append("{\"type\":\"server.echo\",\"mask\":"u8);
        frame.Append(mask ? "true"u8 : "false"u8);
        frame.Append((byte)'}');
    }

    private static void WriteState(ref FrameBuilder frame, ConnectionState state)
    {
        frame.Append("{\"type\":\"server.state\",\"state\":\""u8);
        frame.AppendUtf16(ConnectionStates.ToWireName(state));
        frame.Append("\"}"u8);
    }

    private static void WritePing(ref FrameBuilder frame, long nonce)
    {
        frame.Append("{\"type\":\"server.ping\",\"nonce\":"u8);
        frame.Append(nonce);
        frame.Append((byte)'}');
    }

    /// <summary>A cursor over a caller-owned UTF-8 buffer, sized for the fixed frames.</summary>
    private ref struct FrameBuilder
    {
        private readonly Span<byte> _buffer;
        private int _length;

        public FrameBuilder(Span<byte> buffer)
        {
            _buffer = buffer;
            _length = 0;
        }

        public readonly int WrittenLength => _length;

        public readonly ReadOnlySpan<byte> Written => _buffer[.._length];

        public void Append(ReadOnlySpan<byte> utf8)
        {
            utf8.CopyTo(_buffer[_length..]);
            _length += utf8.Length;
        }

        public void Append(byte value) => _buffer[_length++] = value;

        public void Append(int value)
        {
            Utf8Formatter.TryFormat(value, _buffer[_length..], out int written);
            _length += written;
        }

        public void Append(long value)
        {
            Utf8Formatter.TryFormat(value, _buffer[_length..], out int written);
            _length += written;
        }

        public void AppendUtf16(ReadOnlySpan<char> text) =>
            _length += Encoding.UTF8.GetBytes(text, _buffer[_length..]);
    }
}
