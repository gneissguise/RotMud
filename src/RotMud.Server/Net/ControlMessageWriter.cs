using System.Buffers;
using System.Text.Json;

namespace RotMud.Server.Net;

/// <summary>
/// Writes <c>server.*</c> control messages as UTF-8 JSON into an
/// <see cref="IBufferWriter{T}"/>, with no intermediate string allocation.
/// </summary>
public static class ControlMessageWriter
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = false,
        SkipValidation = false,
    };

    /// <summary>Writes <c>server.hello</c>.</summary>
    /// <param name="output">Destination buffer.</param>
    public static void WriteHello(IBufferWriter<byte> output)
    {
        using Utf8JsonWriter writer = new(output, WriterOptions);
        writer.WriteStartObject();
        writer.WriteString("type", "server.hello");
        writer.WriteNumber("protocol", WebConstants.ProtocolVersion);
        writer.WriteString("encoding", "utf-8");
        writer.WriteBoolean("ansi", true);
        writer.WriteNumber("maxLine", CommandInput.MaxInputLength);
        writer.WriteEndObject();
        writer.Flush();
    }

    /// <summary>Writes <c>server.echo</c>, toggling client-side password masking.</summary>
    /// <param name="output">Destination buffer.</param>
    /// <param name="mask">Whether input should be masked.</param>
    public static void WriteEcho(IBufferWriter<byte> output, bool mask)
    {
        using Utf8JsonWriter writer = new(output, WriterOptions);
        writer.WriteStartObject();
        writer.WriteString("type", "server.echo");
        writer.WriteBoolean("mask", mask);
        writer.WriteEndObject();
        writer.Flush();
    }

    /// <summary>Writes <c>server.state</c>, reporting the login state for diagnostics.</summary>
    /// <param name="output">Destination buffer.</param>
    /// <param name="state">Current login state.</param>
    public static void WriteState(IBufferWriter<byte> output, ConnectionState state)
    {
        using Utf8JsonWriter writer = new(output, WriterOptions);
        writer.WriteStartObject();
        writer.WriteString("type", "server.state");
        writer.WriteString("state", ConnectionStates.ToWireName(state));
        writer.WriteEndObject();
        writer.Flush();
    }

    /// <summary>Writes <c>server.ping</c>.</summary>
    /// <param name="output">Destination buffer.</param>
    /// <param name="nonce">Heartbeat nonce the client must echo back.</param>
    public static void WritePing(IBufferWriter<byte> output, long nonce)
    {
        using Utf8JsonWriter writer = new(output, WriterOptions);
        writer.WriteStartObject();
        writer.WriteString("type", "server.ping");
        writer.WriteNumber("nonce", nonce);
        writer.WriteEndObject();
        writer.Flush();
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
}
