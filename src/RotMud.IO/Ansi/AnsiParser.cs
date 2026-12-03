using RotMud.Core.Ansi;

using System.Buffers;
using System.Text;

namespace RotMud.IO.Ansi;

/// <summary>
/// One-pass transform of ROT brace tokens into ANSI SGR sequences, following
/// <c>colour</c> and <c>colour_channel</c> in <c>rot14-src/src/comm.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// The source span is walked once and encoded straight to UTF-8. `{{` emits one
/// literal brace, an unknown token emits the reset plus the recipient's default
/// foreground and consumes both characters, and a colour-disabled recipient gets
/// the source unchanged with braces intact.
/// </para>
/// <para>
/// No intermediate strings are produced: sequences are static byte patterns and
/// text is encoded directly into the destination. Do not wrap this in
/// <c>string.Replace</c>, a regular expression, or a <see cref="StringBuilder"/>.
/// </para>
/// </remarks>
public static class AnsiParser
{
    private const int ResetWithDefaultBytes = AnsiPalette.MaxSequenceBytes + 4;

    private enum TokenKind : byte
    {
        Literal = 0,
        Reset = 1,
        Blink = 2,
        Color = 3,
        Channel = 4,
        Witness = 5,
        Unknown = 6,
    }

    /// <summary>Transforms <paramref name="source"/> and appends UTF-8 bytes to <paramref name="output"/>.</summary>
    /// <param name="source">ROT text, which may contain brace tokens.</param>
    /// <param name="output">Destination buffer.</param>
    /// <param name="state">Resolved colour state for the recipient.</param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    public static void Write(ReadOnlySpan<char> source, IBufferWriter<byte> output, in AnsiColorState state)
    {
        ArgumentNullException.ThrowIfNull(output);

        if (!state.Enabled)
        {
            WriteUncoloured(source, output);
            return;
        }

        while (!source.IsEmpty)
        {
            int brace = source.IndexOf('{');

            if (brace < 0)
            {
                WriteUtf8(source, output);
                return;
            }

            if (brace > 0)
            {
                WriteUtf8(source[..brace], output);
            }

            source = source[(brace + 1)..];

            if (source.IsEmpty)
            {
                WriteUtf8("{", output);
                return;
            }

            char token = source[0];
            source = source[1..];

            TokenKind kind = Resolve(token, out byte intensity, out byte color, out AnsiChannel channel);

            switch (kind)
            {
                case TokenKind.Literal:
                    WriteUtf8("{", output);
                    break;

                case TokenKind.Reset:
                    EmitReset(output, 0);
                    break;

                case TokenKind.Blink:
                    EmitBlink(output);
                    break;

                case TokenKind.Color:
                    EmitColor(output, intensity, color);
                    break;

                case TokenKind.Channel:
                    EmitChannel(output, state, channel, intensity, color);
                    break;

                case TokenKind.Witness:
                    EmitWitness(output, state);
                    break;

                default:
                    EmitReset(output, state.DefaultForeground);
                    break;
            }
        }
    }

    private static TokenKind Resolve(char token, out byte intensity, out byte color, out AnsiChannel channel)
    {
        channel = AnsiChannel.Auction;

        switch (token)
        {
            case '{':
                intensity = 0;
                color = 0;
                return TokenKind.Literal;

            case 'x' or '0':
                intensity = 0;
                color = 0;
                return TokenKind.Reset;

            case 'z':
                intensity = 0;
                color = 0;
                return TokenKind.Blink;

            case 'r' or '1':
                return Base(31, out intensity, out color);

            case 'g' or '2':
                return Base(32, out intensity, out color);

            case 'y' or '3':
                return Base(33, out intensity, out color);

            case 'b' or '4':
                return Base(34, out intensity, out color);

            case 'm' or '5':
                return Base(35, out intensity, out color);

            case 'c' or '6':
                return Base(36, out intensity, out color);

            case 'w' or '7':
                return Base(37, out intensity, out color);

            case 'R' or '!':
                return Bright(31, out intensity, out color);

            case 'G' or '@':
                return Bright(32, out intensity, out color);

            case 'Y' or '#':
                return Bright(33, out intensity, out color);

            case 'B' or '$':
                return Bright(34, out intensity, out color);

            case 'M' or '%':
                return Bright(35, out intensity, out color);

            case 'C' or '^':
                return Bright(36, out intensity, out color);

            case 'W' or '&':
                return Bright(37, out intensity, out color);

            case 'D' or '8' or '*':
                return Bright(30, out intensity, out color);

            case 'A':
                return Channelled(AnsiChannel.Auction, 1, 32, out intensity, out color, out channel);

            case 'E':
                return Channelled(AnsiChannel.ClanGossip, 1, 31, out intensity, out color, out channel);

            case 'F':
                return Channelled(AnsiChannel.ClanTalk, 1, 35, out intensity, out color, out channel);

            case 'H':
                return Channelled(AnsiChannel.Gossip, 1, 34, out intensity, out color, out channel);

            case 'J':
                return Channelled(AnsiChannel.Grats, 0, 33, out intensity, out color, out channel);

            case 'K':
                return Channelled(AnsiChannel.GroupTell, 0, 36, out intensity, out color, out channel);

            case 'L':
                return Channelled(AnsiChannel.ImmortalTalk, 1, 37, out intensity, out color, out channel);

            case 'N':
                return Channelled(AnsiChannel.Music, 1, 36, out intensity, out color, out channel);

            case 'P':
                return Channelled(AnsiChannel.Question, 1, 33, out intensity, out color, out channel);

            case 'Q':
                return Channelled(AnsiChannel.Quote, 0, 32, out intensity, out color, out channel);

            case 'S':
                return Channelled(AnsiChannel.Say, 0, 35, out intensity, out color, out channel);

            case 'T':
                return Channelled(AnsiChannel.Shout, 0, 31, out intensity, out color, out channel);

            case 'U':
                return Channelled(AnsiChannel.Tell, 0, 36, out intensity, out color, out channel);

            case 'V':
                return Channelled(AnsiChannel.Wiznet, 0, 37, out intensity, out color, out channel);

            case 'a':
                return Channelled(AnsiChannel.MobileTalk, 0, 35, out intensity, out color, out channel);

            case 'e':
                return Channelled(AnsiChannel.RoomTitle, 1, 34, out intensity, out color, out channel);

            case 'f':
                return Channelled(AnsiChannel.OpponentCondition, 1, 31, out intensity, out color, out channel);

            case 'h':
                return Channelled(AnsiChannel.FightActions, 1, 34, out intensity, out color, out channel);

            case 'i':
                return Channelled(AnsiChannel.OpponentFightActions, 0, 36, out intensity, out color, out channel);

            case 'j':
                return Channelled(AnsiChannel.Disarm, 1, 33, out intensity, out color, out channel);

            case 'k':
                intensity = 0;
                color = 0;
                channel = AnsiChannel.Witness;
                return TokenKind.Witness;

            case 'l':
                return Channelled(AnsiChannel.QuestGossip, 1, 36, out intensity, out color, out channel);

            default:
                intensity = 0;
                color = 0;
                return TokenKind.Unknown;
        }
    }

    private static TokenKind Base(byte colorNumber, out byte intensity, out byte color)
    {
        intensity = 0;
        color = colorNumber;
        return TokenKind.Color;
    }

    private static TokenKind Bright(byte colorNumber, out byte intensity, out byte color)
    {
        intensity = 1;
        color = colorNumber;
        return TokenKind.Color;
    }

    private static TokenKind Channelled(
        AnsiChannel value,
        byte intensityValue,
        byte colorValue,
        out byte intensity,
        out byte color,
        out AnsiChannel channel)
    {
        intensity = intensityValue;
        color = colorValue;
        channel = value;
        return TokenKind.Channel;
    }

    private static void EmitChannel(
        IBufferWriter<byte> output,
        in AnsiColorState state,
        AnsiChannel channel,
        byte intensity,
        byte color)
    {
        byte selection = state.Channels is null ? (byte)0 : state.Channels[channel];

        if (selection == 0)
        {
            EmitColor(output, intensity, color);
            return;
        }

        if (AnsiPalette.TryResolve(selection, out byte overrideIntensity, out byte overrideColor))
        {
            EmitColor(output, overrideIntensity, overrideColor);
            return;
        }

        EmitReset(output, state.DefaultForeground);
    }

    private static void EmitWitness(IBufferWriter<byte> output, in AnsiColorState state)
    {
        byte selection = state.Channels is null ? (byte)0 : state.Channels[AnsiChannel.Witness];

        if (AnsiPalette.TryResolve(selection, out byte intensity, out byte color))
        {
            EmitColor(output, intensity, color);
            return;
        }

        EmitReset(output, state.DefaultForeground);
    }

    private static void EmitColor(IBufferWriter<byte> output, byte intensity, byte color)
    {
        Span<byte> span = output.GetSpan(AnsiPalette.MaxSequenceBytes);
        output.Advance(AnsiPalette.WriteColor(span, intensity, color));
    }

    private static void EmitBlink(IBufferWriter<byte> output)
    {
        Span<byte> span = output.GetSpan(AnsiPalette.MaxSequenceBytes);
        output.Advance(AnsiPalette.WriteBlink(span));
    }

    private static void EmitReset(IBufferWriter<byte> output, byte defaultForeground)
    {
        Span<byte> span = output.GetSpan(ResetWithDefaultBytes);
        int written = AnsiPalette.WriteReset(span);

        if (AnsiPalette.TryResolve(defaultForeground, out byte intensity, out byte color))
        {
            written += AnsiPalette.WriteColor(span[written..], intensity, color);
        }

        output.Advance(written);
    }

    private static void WriteUncoloured(ReadOnlySpan<char> source, IBufferWriter<byte> output)
    {
        while (!source.IsEmpty)
        {
            int brace = source.IndexOf('{');

            if (brace < 0)
            {
                WriteUtf8(source, output);
                return;
            }

            if (brace > 0)
            {
                WriteUtf8(source[..brace], output);
            }

            source = source[(brace + 1)..];

            if (source.IsEmpty)
            {
                // A trailing brace has no token to drop.
                return;
            }

            if (source[0] == '{')
            {
                WriteUtf8("{", output);
            }

            source = source[1..];
        }
    }

    private static void WriteUtf8(ReadOnlySpan<char> text, IBufferWriter<byte> output)
    {
        if (text.IsEmpty)
        {
            return;
        }

        if (Ascii.IsValid(text))
        {
            Span<byte> ascii = output.GetSpan(text.Length);
            for (int index = 0; index < text.Length; index++)
            {
                ascii[index] = (byte)text[index];
            }

            output.Advance(text.Length);
            return;
        }

        Span<byte> buffer = output.GetSpan(Encoding.UTF8.GetMaxByteCount(text.Length));
        int written = Encoding.UTF8.GetBytes(text, buffer);
        output.Advance(written);
    }
}
