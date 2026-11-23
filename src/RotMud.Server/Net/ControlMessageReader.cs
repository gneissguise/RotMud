using System.Text.Json;

namespace RotMud.Server.Net;

/// <summary>
/// Parses binary control frames, which are UTF-8 JSON objects with a mandatory
/// <c>type</c> string (<c>docs/protocol/websocket.md</c> section 4).
/// </summary>
/// <remarks>
/// The parser is deliberately strict: exactly one object, no trailing data, no
/// comments, no trailing commas, and no repeated fields. Unknown types and
/// unknown fields are ignored, because the protocol treats them as forward
/// compatible.
/// </remarks>
public static class ControlMessageReader
{
    private enum Field
    {
        Unknown = 0,
        Type = 1,
        Protocol = 2,
        Client = 3,
        Columns = 4,
        Rows = 5,
        Nonce = 6,
    }

    /// <summary>Parses one control frame.</summary>
    /// <param name="utf8Json">Raw frame payload.</param>
    /// <param name="message">Parsed message, or the default value on failure.</param>
    /// <returns>What happened to the frame.</returns>
    public static ControlReadResult TryRead(ReadOnlySpan<byte> utf8Json, out ClientControlMessage message)
    {
        message = default;

        if (utf8Json.IsEmpty)
        {
            return ControlReadResult.Malformed;
        }

        if (utf8Json.Length > WebConstants.MaxControlBytes)
        {
            return ControlReadResult.TooLarge;
        }

        // GetString transcodes the token, and a truncated sequence at the end of a string value
        // makes it throw InvalidOperationException rather than JsonException. Reject the whole
        // frame first so every malformed byte sequence is one Malformed answer.
        if (!System.Text.Unicode.Utf8.IsValid(utf8Json))
        {
            return ControlReadResult.Malformed;
        }

        try
        {
            JsonReaderOptions options = new()
            {
                CommentHandling = JsonCommentHandling.Disallow,
                AllowTrailingCommas = false,
                // Unknown fields are skipped, so the depth limit only has to be
                // generous enough not to reject a legitimate ignored field.
                MaxDepth = 16,
            };

            Utf8JsonReader reader = new(utf8Json, options);

            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                return ControlReadResult.Malformed;
            }

            ClientControlKind kind = ClientControlKind.Unknown;
            string? clientName = null;
            int protocol = 0;
            int columns = 0;
            int rows = 0;
            long nonce = 0;
            byte seen = 0;

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    if (reader.Read())
                    {
                        return ControlReadResult.Malformed;
                    }

                    if ((seen & (1 << (int)Field.Type)) == 0)
                    {
                        return ControlReadResult.Malformed;
                    }

                    message = new ClientControlMessage(kind, protocol, clientName, columns, rows, nonce);
                    return ControlReadResult.Ok;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    return ControlReadResult.Malformed;
                }

                Field field = Classify(ref reader);

                if (field != Field.Unknown)
                {
                    if ((seen & (1 << (int)field)) != 0)
                    {
                        return ControlReadResult.Malformed;
                    }

                    seen |= (byte)(1 << (int)field);
                }

                if (!reader.Read())
                {
                    return ControlReadResult.Malformed;
                }

                switch (field)
                {
                    case Field.Type:
                        if (reader.TokenType != JsonTokenType.String)
                        {
                            return ControlReadResult.Malformed;
                        }

                        kind = ParseKind(ref reader);
                        break;

                    case Field.Protocol:
                        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out protocol))
                        {
                            return ControlReadResult.Malformed;
                        }

                        break;

                    case Field.Client:
                        if (reader.TokenType != JsonTokenType.String)
                        {
                            return ControlReadResult.Malformed;
                        }

                        clientName = reader.GetString();
                        break;

                    case Field.Columns:
                        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out columns))
                        {
                            return ControlReadResult.Malformed;
                        }

                        break;

                    case Field.Rows:
                        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out rows))
                        {
                            return ControlReadResult.Malformed;
                        }

                        break;

                    case Field.Nonce:
                        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt64(out nonce))
                        {
                            return ControlReadResult.Malformed;
                        }

                        break;

                    default:
                        reader.Skip();
                        break;
                }
            }

            return ControlReadResult.Malformed;
        }
        catch (JsonException)
        {
            return ControlReadResult.Malformed;
        }
    }

    private static Field Classify(ref Utf8JsonReader reader)
    {
        if (reader.ValueTextEquals("type"u8))
        {
            return Field.Type;
        }

        if (reader.ValueTextEquals("protocol"u8))
        {
            return Field.Protocol;
        }

        if (reader.ValueTextEquals("client"u8))
        {
            return Field.Client;
        }

        if (reader.ValueTextEquals("cols"u8))
        {
            return Field.Columns;
        }

        if (reader.ValueTextEquals("rows"u8))
        {
            return Field.Rows;
        }

        if (reader.ValueTextEquals("nonce"u8))
        {
            return Field.Nonce;
        }

        return Field.Unknown;
    }

    private static ClientControlKind ParseKind(ref Utf8JsonReader reader)
    {
        if (reader.ValueTextEquals("client.hello"u8))
        {
            return ClientControlKind.Hello;
        }

        if (reader.ValueTextEquals("client.resize"u8))
        {
            return ClientControlKind.Resize;
        }

        if (reader.ValueTextEquals("client.pong"u8))
        {
            return ClientControlKind.Pong;
        }

        return ClientControlKind.Unknown;
    }
}
